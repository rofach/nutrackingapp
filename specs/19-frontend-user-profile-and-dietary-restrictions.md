# Feature: Frontend User Profile & Dietary Restrictions Management

## 1. Overview & User Story
- **Feature ID**: FEAT-19 (`NTA-99`)
- **Module**: User Profile (`frontend/src/app/profile/`, `frontend/src/app/core/services/profile.service.ts`)
- **Target Audience**: All authenticated users (`User`, `Moderator`)
- **User Story**:
  > As an authenticated user, I want to open my profile page (`/profile`) to view my personal profile details and manage my dietary restrictions and food allergens, so that the products catalog automatically highlights or hides incompatible foods.

---

## 2. Business Rules & Logic

1. **Profile Loading & Caching (`ProfileService`)**:
   - `ProfileService` loads the current user's profile via `GET /api/v1/profile` and stores it reactively in `profileState` (`profile` readonly signal).
   - Exposes `dietaryRestrictions` computed signal derived from `profileState()?.dietaryRestrictions ?? []`.
   - `updateDietaryRestrictions(dto: UpdateDietaryRestrictionsDto)` calls `PUT /api/v1/profile/dietary-restrictions` and updates `profileState` immediately on success.
2. **Supported Dietary Restrictions (8 values from `DIETARY_RESTRICTION_LABELS`)**:
   - Dietary preferences / intolerances: `Vegan`, `Vegetarian`, `GlutenFree`, `LactoseFree`.
   - Food allergens: `NutAllergy`, `EggAllergy`, `SoyAllergy`, `SeafoodAllergy`.
   - Any combination of `0..8` restrictions can be selected, cleared, reset before saving, or saved via `PUT /api/v1/profile/dietary-restrictions`.
3. **Navigation & Route Protection**:
   - Route `/profile` is protected by `authGuard`.
   - Accessible from desktop sidebar navigation, mobile bottom navigation (`Профіль`), and clickable user card/avatar in the application shell.
4. **Catalog Synchronization**:
   - Updating dietary restrictions updates backend profile & distributed cache via `PUT /api/v1/profile/dietary-restrictions` and refreshes `ProfileService.profile`.
   - Navigating to `/products` displays updated `matchedRestrictions` warning badges and applies `excludeRestricted` filtering based on the saved restrictions.

---

## 3. API Contract

Consumes endpoints defined in [`specs/08-auth-and-user-profile.md`](./08-auth-and-user-profile.md):

- `GET /api/v1/profile` (`Authorize`) → `200 OK` (`UserProfileDto`) | `401 Unauthorized` | `404 Not Found`
- `PUT /api/v1/profile/dietary-restrictions` (`Authorize`) → `200 OK` (`UserProfileDto`) | `400 Bad Request` | `401 Unauthorized`
  - Request Body:
    ```json
    {
      "dietaryRestrictions": ["Vegan", "GlutenFree"]
    }
    ```

---

## 4. Frontend Requirements (Angular)

- `frontend/src/app/core/services/profile.service.ts`:
  - `dietaryRestrictions` computed signal.
  - `updateDietaryRestrictions(dto: UpdateDietaryRestrictionsDto): Observable<UserProfileDto>`.
- `frontend/src/app/profile/profile-page/profile-page.ts|html|scss`:
  - Displays user identity (`displayName`, `email`, `role`), calorie/macro target summary, and anthropometry metrics (with link to `/calculator`).
  - Renders 8 interactive toggle tiles grouped into dietary preferences/intolerances and food allergens using `DIETARY_RESTRICTION_LABELS`.
  - Handles loading state (spinner when no cached profile is available), load error with retry action, saving state (disabled buttons + spinner), inline success/error feedback banners, and `NotificationService` toast on save.
  - Supports `"Очистити все"`, `"Скасувати зміни"`, and `"Зберегти зміни"` (enabled only when selection differs from saved profile).
- `frontend/src/app/app.routes.ts` & `frontend/src/app/app.ts|html|scss`:
  - Lazy-loaded `/profile` route under `authGuard` and `Профіль` navigation item in desktop and mobile navigation.

---

## 5. Acceptance Criteria (Given-When-Then)

1. **Open Profile & View Active Restrictions**: Given an authenticated user with saved `LactoseFree` restriction, when navigating to `/profile`, then profile details are displayed and `Без лактози` is active.
2. **Update & Persist Dietary Restrictions**: Given a user on `/profile`, when toggling any combination of the 8 restrictions and clicking `"Зберегти зміни"`, then `PUT /api/v1/profile/dietary-restrictions` returns `200 OK`, success feedback is shown, and the selected restrictions remain after page reload.
3. **Catalog Warning & Filter Synchronization**: Given a user who saved `LactoseFree` on `/profile`, when opening `/products`, then dairy products show the `Обмеження: Без лактози` warning badge and are hidden when `"Приховати з обмеженнями"` is enabled.
4. **API Error Handling**: Given `PUT /api/v1/profile/dietary-restrictions` fails with `400` or `500`, then an inline error alert is displayed and the user can retry without losing their selection.
