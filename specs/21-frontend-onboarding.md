# Feature: Frontend — Post-Registration Onboarding Wizard (NTA-102)

## 1. Overview & User Story
- **Feature ID**: `NTA-102`
- **Module**: Frontend — Onboarding (`frontend/`)
- **Design Reference**: Figma `КС_23_team4_Prototype — Onboarding` (`node-id=297-2686`)
- **Dependencies**: `NTA-64`, `NTA-80`, `NTA-99`
- **User Story**:
  > Як новий користувач після реєстрації або першого входу через Google OAuth, я хочу пройти короткий двокроковий онбординг (антропометрія, рівень активності, фітнес-мета та дієтичні обмеження), щоб одразу отримати персональну добову норму калорій і БЖВ та зберегти її у профілі (або пропустити налаштування й користуватися базовою нормою 2000 ккал/день).

---

## 2. Business Rules & Logic

### 2.1 Route & Navigation Flow
- Route `/onboarding` is protected by `authGuard`.
- While on `/onboarding`, the application renders the clean standalone layout without the main navigation sidebar / mobile bottom navigation bar.
- **After Email/Password Registration (`POST /api/v1/auth/register`)**:
  - Newly registered users are redirected directly to `/onboarding` instead of `/products`.
- **After Google OAuth Sign-In (`POST /api/v1/auth/google`)** (on both `/auth/register` and `/auth/login`):
  - If the user has already completed or skipped onboarding locally (tracked per `userId` in `localStorage`) OR their profile from `GET /api/v1/profile` already has onboarding data (`!isDefaultCalorieTarget`, any anthropometry field set, or non-empty `dietaryRestrictions`), mark onboarding as completed locally and redirect straight to the main app (`/products` or `returnUrl`).
  - Otherwise (first-time Google OAuth user with an empty profile), redirect to `/onboarding`.
- **Returning Users (`POST /api/v1/auth/login`)**:
  - Users signing in with email/password go directly to the main application (`/products` or `returnUrl`).

### 2.2 Step 1 — Anthropometry, Activity Level & Fitness Goal (`ОНБОРДИНГ • КРОК 1 З 2`)
- **Fields**:
  - `gender` (required): `'Male' | 'Female'` (`Чоловіча`, `Жіноча`).
  - `weightKg` (required): number `> 0` and `<= 400`.
  - `heightCm` (required): number `>= 50` and `<= 260`.
  - `age` (required): integer `>= 10` and `<= 120`.
  - `activityLevel` (required): `'Sedentary' | 'LightlyActive' | 'ModeratelyActive' | 'VeryActive' | 'ExtraActive'`.
  - `goal` (required): `'WeightLoss' | 'Maintenance' | 'WeightGain'` (`Схуднення`, `Підтримка ваги`, `Набір маси`).
- **Pre-fill**: If `GET /api/v1/profile` returns existing anthropometry or dietary restrictions, pre-fill untouched form fields.
- **Primary Action (`Розрахувати і далі`)**:
  - Validates all Step 1 fields client-side (Ukrainian validation messages).
  - Calls `POST /api/v1/nutrition-goals/calculate`.
  - On success, stores the calculated result (`NutritionGoalResultDto`) and transitions to Step 2.
  - On error, displays an error banner (`code` + `message`).
- **Secondary Action (`Пропустити налаштування`)**:
  - Does not call `PUT /api/v1/profile` (retains backend default 2000 kcal/day).
  - Marks onboarding as completed/skipped locally for the current `userId`.
  - Shows an informational toast (`Використано базову норму 2000 ккал/день. Ви можете розрахувати персональну норму пізніше.`).
  - Redirects to `/diary`.

### 2.3 Step 2 — Calculated Daily Targets & Dietary Restrictions (`ОНБОРДИНГ • КРОК 2 З 2`)
- **Calculated Targets Preview**:
  - Displays `targetCalories` (kcal/day), `bmr`, `tdee`, and macronutrient breakdown (`proteinGrams`, `fatGrams`, `carbsGrams` in grams and `%` of target calories).
- **Dietary Restrictions & Allergens**:
  - Interactive multi-select grid covering all 8 options from `DIETARY_RESTRICTION_LABELS`:
    - Diet & intolerances: `Vegan`, `Vegetarian`, `GlutenFree`, `LactoseFree`.
    - Allergens: `NutAllergy`, `EggAllergy`, `SoyAllergy`, `SeafoodAllergy`.
  - Leaving all 8 unselected is valid.
- **Actions**:
  - `Назад`: returns to Step 1 preserving all previously entered form values and selected restrictions.
  - `Пропустити обмеження`: saves calculated anthropometry and goals via `PUT /api/v1/profile` with `dietaryRestrictions: []`, marks onboarding completed locally, notifies the user, and redirects to `/diary`.
  - `Зберегти та перейти`: saves anthropometry, goals, and selected `dietaryRestrictions` via `PUT /api/v1/profile`, marks onboarding completed locally, notifies the user, and redirects to `/diary`.
  - **Edge Case (`weightKg < 20`)**: Because `UpdateUserProfileDtoValidator` requires `weightKg >= 20`, if `weightKg < 20`, inform the user without failing with `400`, persist any selected dietary restrictions via `PUT /api/v1/profile/dietary-restrictions` if needed, mark onboarding completed locally, and redirect to `/diary`.

---

## 3. API Contracts Consumed
- `POST /api/v1/nutrition-goals/calculate` (`Authorize`) — stateless BMR/TDEE/macro calculation (see `specs/02-nutrition-goals-calculation.md`).
- `GET /api/v1/profile` (`Authorize`) — current user profile (see `specs/08-auth-and-user-profile.md`).
- `PUT /api/v1/profile` (`Authorize`) — persist anthropometry, activity level, goal, and `dietaryRestrictions`.
- `PUT /api/v1/profile/dietary-restrictions` (`Authorize`) — fallback when `weightKg < 20` and restrictions were selected.

---

## 4. Frontend Architecture (Angular)
- `frontend/src/app/core/services/onboarding.service.ts` — manages per-user onboarding completion state in `localStorage` and detects whether a `UserProfileDto` already contains onboarding data.
- `frontend/src/app/onboarding/onboarding-wizard/onboarding-wizard.ts|html|scss` — standalone 2-step wizard component (`app-onboarding-wizard`) mounted at `/onboarding`.
- `frontend/src/app/app.routes.ts` — lazy-loaded `/onboarding` route under `authGuard`.
- `frontend/src/app/app.ts|html` — hides the authenticated navigation shell on `/onboarding`.
- `frontend/src/app/auth/register/register.ts` & `frontend/src/app/auth/login/login.ts` — redirects newly registered and first-time Google OAuth users to `/onboarding`.

---

## 5. Acceptance Criteria (Given-When-Then)
1. **AC-1 (Post-Registration Redirect)**: Given a guest registers via `/auth/register`, when `POST /api/v1/auth/register` succeeds, then the user is redirected to `/onboarding` instead of `/products`.
2. **AC-2 (First Google OAuth Redirect)**: Given a brand-new user signs in via Google OAuth on `/auth/register` or `/auth/login`, when `POST /api/v1/auth/google` succeeds and their profile has no onboarding data, then the user is redirected to `/onboarding`; returning users go straight to `/products` (or `returnUrl`).
3. **AC-3 (Step 1 Validation & Calculation)**: Given a user on Step 1 of `/onboarding`, when entering invalid values, client-side validation prevents submission and shows Ukrainian errors; when submitting valid `gender`, `weightKg`, `heightCm`, `age`, `activityLevel`, and `goal`, `POST /api/v1/nutrition-goals/calculate` runs and advances to Step 2.
4. **AC-4 (Step 2 Review, Back & Save)**: Given a user on Step 2, they see `targetCalories`, `BMR`, `TDEE`, and macro breakdown, can toggle any of the 8 dietary restrictions (or none), can click `Назад` without losing Step 1 data, or click `Зберегти та перейти` / `Пропустити обмеження` to persist via `PUT /api/v1/profile` and navigate to `/diary`.
5. **AC-5 (Skip Onboarding)**: Given a user clicks `Пропустити налаштування` on Step 1, then the default 2000 kcal/day target is preserved, onboarding is marked as skipped locally, and the user is redirected to `/diary`.
