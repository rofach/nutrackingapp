# Feature: Authentication, User Profile, Security & Dietary Restrictions

## 1. Overview & User Story
- **Feature ID**: FEAT-08 (`NTA-65`)
- **Target Audience**: All application users (`User`) and moderators (`Moderator`)
- **User Story**: As a user, I want to register and sign in via email/password or Google OAuth, manage my profile and dietary restrictions, and have my personal nutrition data isolated and protected with JWT authentication.

---

## 2. Business Rules & Logic

### 2.1 Authentication & Account Lifecycle
- **Email/Password Registration**:
  - Email must be valid and unique (case-insensitive normalization).
  - Password must be at least 8 characters and contain at least one uppercase letter, one lowercase letter, and one digit.
  - Password is stored as a salted PBKDF2-SHA256 hash; plaintext passwords are never persisted.
  - On registration, a `User` (`Role = User`) and a default `UserProfile` (`DailyCalorieTarget = 2000`, `IsDefaultCalorieTarget = true`) are created atomically.
- **Email/Password Login**:
  - Validates email format and non-empty password, looks up user by normalized email, verifies password hash.
  - Invalid email or password returns `401 Unauthorized` with a generic message to avoid user enumeration.
- **Google OAuth (`Google IdToken`)**:
  - Client sends Google `IdToken` obtained via Google Identity Services.
  - Server validates signature, expiration, and `Audience == Auth:Google:ClientId` via `IAuthProvider` (`GoogleTokenValidator`).
  - If user exists by `(ExternalProvider = "Google", ExternalSubjectId = sub)` or by normalized email (linking the external identity), signs in.
  - On first sign-in, automatically creates `User` (`Role = User`, `PasswordHash = null`) and default `UserProfile` (`DailyCalorieTarget = 2000`, `IsDefaultCalorieTarget = true`).
- **Stateless JWT & Role-Based Authorization**:
  - Issued JWT contains `sub` (UserId), `email`, `role` (`User` or `Moderator`), `jti`, `iss`, `aud`, `exp`.
  - ASP.NET Core policy `ModeratorOnly` restricts moderation endpoints exclusively to `UserRole.Moderator`.
  - Session/profile data is cached via `IDistributedCache` and invalidated on profile update or account deletion.
- **Change Password**:
  - Authenticated local users provide `CurrentPassword` and `NewPassword`.
  - OAuth-only accounts without a local password receive `400 Bad Request`.
- **GDPR Account Deletion**:
  - Authenticated user deletes their account; all owned `FoodDiaryEntries`, user-created `Products`, `UserProfile`, `User`, and cached session/profile entries are permanently removed.
- **Password Reset**:
  - Deferred to a follow-up iteration per team scope decision.

### 2.2 User Profile & Default Calorie Target
- Profile stores optional anthropometry (`Age`, `Gender`, `HeightCm`, `WeightKg`, `ActivityLevel`, `Goal`) and `DietaryRestrictions`.
- Anthropometry validation bounds are defined in `AnthropometryConstants` (`NutritionTrackingApp.Domain.Common`) and shared with `CalculateNutritionGoalDtoValidator` (`specs/02-nutrition-goals-calculation.md`) so every profile passing validation succeeds in `INutritionGoalService.CalculateGoalsAsync` and any valid calculation can be saved to the profile:
  - `Age`: `10` to `120` (inclusive)
  - `HeightCm`: `50` to `260` cm (inclusive)
  - `WeightKg`: `20` to `400` kg (inclusive)
- If anthropometry is omitted (skipped during onboarding), `DailyCalorieTarget` defaults to **`2000 kcal`** (`IsDefaultCalorieTarget = true`).
- When full anthropometry is provided, `DailyCalorieTarget`, `ProteinGrams`, `FatGrams`, and `CarbsGrams` are calculated via `INutritionGoalService` (`IsDefaultCalorieTarget = false`).

### 2.3 Data Ownership & Protected Access
- All domain endpoints (`Products`, `FoodDiary`, `Profile`, `Recipes`, `NutritionGoals`) require a valid Bearer JWT (`401 Unauthorized` when unauthenticated).
- `HealthController` and public auth endpoints (`register`, `login`, `google`) allow anonymous access.
- `FoodDiaryEntry` records are bound to `ICurrentUserService.UserId`. Accessing or deleting another user's entry returns `403 Forbidden`.
- Custom `Product` records created via `POST /api/v1/products` are bound to `CreatedByUserId = ICurrentUserService.UserId`. Global/seeded/imported products (`CreatedByUserId = null`) are visible to all authenticated users; custom products are visible only to their owner (or `Moderator`).

### 2.4 Dietary Restrictions in Product Search
- Supported `DietaryRestriction` enum values (serialized as strings):
  - `Vegan`, `Vegetarian`, `GlutenFree`, `LactoseFree`, `NutAllergy`, `EggAllergy`, `SoyAllergy`, `SeafoodAllergy`
- Products store `RestrictedFor` tags (and fallback keyword/category matching is applied for external/untagged products).
- In `GET /api/v1/products` and `GET /api/v1/products/search`:
  - Every returned `ProductDto` is evaluated against the authenticated user's active `DietaryRestrictions` and marked with `isRestricted` (`bool`) and `matchedRestrictions` (`DietaryRestriction[]`).
  - Optional query parameter `excludeRestricted=true` filters out restricted products completely (defaults to `false`, returning marked products).

---

## 3. API Contract

### 3.1 Authentication (`/api/v1/auth`)
- `POST /api/v1/auth/register` (`AllowAnonymous`) → `201 Created` | `400 Bad Request` | `409 Conflict`
  - Request: `{ "email": "user@example.com", "password": "Password1", "displayName": "Alex" }`
  - Response: `AuthResponseDto` (`accessToken`, `expiresAtUtc`, `user`: `{ id, email, displayName, role }`)
- `POST /api/v1/auth/login` (`AllowAnonymous`) → `200 OK` | `400 Bad Request` | `401 Unauthorized`
  - Request: `{ "email": "user@example.com", "password": "Password1" }`
  - Response: `AuthResponseDto`
- `POST /api/v1/auth/google` (`AllowAnonymous`) → `200 OK` | `400 Bad Request` | `401 Unauthorized`
  - Request: `{ "idToken": "<google-id-token>" }`
  - Response: `AuthResponseDto`
- `POST /api/v1/auth/change-password` (`Authorize`) → `204 No Content` | `400 Bad Request` | `401 Unauthorized`
  - Request: `{ "currentPassword": "Password1", "newPassword": "NewPassword2" }`
- `DELETE /api/v1/auth/account` (`Authorize`) → `204 No Content` | `401 Unauthorized`
- `GET /api/v1/auth/moderation/status` (`Authorize(Policy = "ModeratorOnly")`) → `200 OK` | `401 Unauthorized` | `403 Forbidden`

### 3.2 User Profile (`/api/v1/profile`)
- `GET /api/v1/profile` (`Authorize`) → `200 OK` | `401 Unauthorized` | `404 Not Found`
- `PUT /api/v1/profile` (`Authorize`) → `200 OK` | `400 Bad Request` | `401 Unauthorized`
  - Request: `{ "displayName", "age", "gender", "heightCm", "weightKg", "activityLevel", "goal", "dietaryRestrictions": ["LactoseFree"] }`
- `PUT /api/v1/profile/dietary-restrictions` (`Authorize`) → `200 OK` | `400 Bad Request` | `401 Unauthorized`
  - Request: `{ "dietaryRestrictions": ["Vegan", "GlutenFree"] }`

---

## 4. Acceptance Criteria (Given-When-Then)
1. **Unauthenticated access rejected**: Given no Bearer token, when calling `GET /api/v1/products`, `POST /api/v1/food-diary/entries`, or `GET /api/v1/profile`, then HTTP `401 Unauthorized` is returned.
2. **Email registration & default goal**: Given valid email/password, when calling `POST /api/v1/auth/register`, then `201 Created` with a valid JWT is returned and `GET /api/v1/profile` returns `dailyCalorieTarget = 2000`.
3. **Google OAuth first-time login**: Given a valid Google `IdToken`, when calling `POST /api/v1/auth/google`, then a new user and default profile are created automatically and a JWT is returned.
4. **Cross-user diary isolation**: Given User A owns a food diary entry, when User B calls `DELETE /api/v1/food-diary/entries/{id}`, then HTTP `403 Forbidden` is returned and the entry remains intact.
5. **Moderator-only policy**: Given a `User` JWT, when calling `GET /api/v1/auth/moderation/status`, then HTTP `403 Forbidden` is returned; given a `Moderator` JWT, HTTP `200 OK` is returned.
6. **Dietary restrictions in product search**: Given a user with `LactoseFree` restriction, when searching for `"Greek Yogurt"`, the product is marked `isRestricted: true` with `matchedRestrictions: ["LactoseFree"]`, and excluded when `excludeRestricted=true`.
7. **GDPR account deletion**: Given an authenticated user with diary entries, when calling `DELETE /api/v1/auth/account`, then HTTP `204 No Content` is returned and the user, profile, and diary entries are removed from the database.
8. **Aligned anthropometry bounds (NTA-90)**: Given boundary values `HeightCm` in `[50, 260]` and `WeightKg` in `[20, 400]`, both `PUT /api/v1/profile` and `POST /api/v1/nutrition-goals/calculate` accept them consistently without `InvalidHeight` or weight-bound mismatches; values outside those ranges (`HeightCm < 50` or `> 260`, `WeightKg < 20` or `> 400`) return `400 Bad Request`.
