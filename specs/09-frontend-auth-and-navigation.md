# Feature: Frontend Authentication, Navigation Shell & Global Error Handling

## 1. Overview & User Story
- **Feature ID**: FEAT-09 (`NTA-64`)
- **Target Audience**: All application users (`User`, `Moderator`)
- **User Story**: As a user, I want to register, sign in, sign out, navigate between core application sections, and see clear loading indicators and error messages whenever a server error occurs, so that my nutrition data is securely accessed and the UI never crashes.

---

## 2. Business Rules & Logic

### 2.1 Authentication & Session Lifecycle
- **JWT Storage**:
  - Upon successful login (`POST /api/v1/auth/login`), registration (`POST /api/v1/auth/register`), or Google OAuth sign-in (`POST /api/v1/auth/google`), persist `accessToken`, `expiresAtUtc`, and `user` (`id`, `email`, `displayName`, `role`) in `localStorage`.
  - On app initialization, hydrate auth state from `localStorage`. If the token is missing, malformed, or expired (`expiresAtUtc <= now`), clear storage and treat the user as unauthenticated.
- **Google Identity Services (GIS) OAuth**:
  - Login and Register pages render an official Google Sign-In button initialized with `GOOGLE_CLIENT_ID`.
  - Receiving a Google `IdToken` credential calls `POST /api/v1/auth/google` with `{ "idToken": string }`, stores the returned JWT, and redirects first-time users (no profile onboarding data and not yet completed/skipped locally) to `/onboarding`, or returning users to the target route (`/products` or `returnUrl`).
- **Logout**:
  - Clears stored token and user session immediately and navigates to `/auth/login`.
- **Automatic Bearer Header (`authInterceptor`)**:
  - Attaches `Authorization: Bearer <accessToken>` to outgoing API requests when a valid token is present (excluding anonymous auth endpoints `/api/v1/auth/login`, `/api/v1/auth/register`, `/api/v1/auth/google`).
- **Route Protection (`authGuard` & `guestGuard`)**:
  - `authGuard` protects all private routes (`/onboarding`, `/products`, `/diary`, `/calculator`, `/water`, `/profile`). Unauthenticated users are redirected to `/auth/login?returnUrl=<requestedUrl>`.
  - `guestGuard` protects `/auth/login` and `/auth/register`. Already authenticated users are redirected to `/products`.

### 2.2 Centralized Error Handling & Loading State
- **Loading State (`loadingInterceptor` + `LoadingService`)**:
  - Tracks the count of active in-flight HTTP requests via a reactive signal (`isLoading`).
  - Displays a non-blocking top progress bar in the application shell while requests are pending.
- **Global Error Handling (`errorInterceptor` + `NotificationService`)**:
  - Parses backend `ResultExtensions` error payloads `{ code: string, message: string }` as well as network/unexpected HTTP errors.
  - Handles HTTP status codes gracefully without crashing the UI:
    - `400 Bad Request`: displays server validation message (`message` or fallback).
    - `401 Unauthorized`: for protected requests, clears expired/invalid session, notifies the user, and redirects to `/auth/login`; for `/api/v1/auth/login`, surfaces the error message directly on the login form without redirect loop.
    - `403 Forbidden`: displays access denied notification.
    - `404 Not Found`: displays resource not found notification (`message` or fallback).
    - `409 Conflict`: displays conflict message (e.g., email already registered).
    - `500+` / Network (`0`): displays a friendly server/connection error notification.
  - Exposes a dismissible global error banner / toast notification queue accessible via `role="alert"` / `aria-live="assertive"`.

### 2.3 Navigation Shell & Sections
- Authenticated layout displays a responsive sidebar (desktop) and topbar + bottom navigation (mobile) with links to the four core sections:
  - **Каталог** (`/products`) — active implemented feature (`ProductsCatalog`).
  - **Щоденник** (`/diary`) — routed section placeholder ready for `NTA-84`.
  - **Калькулятор** (`/calculator`) — routed section placeholder ready for `NTA-80`.
  - **Вода** (`/water`) — routed section (`WaterTracker`).
  - **Профіль** (`/profile`) — routed section (`ProfilePage`, `NTA-99`).
- Displays the signed-in user's `displayName` (or `email`) and a **Вийти** (Logout) button.
- Public auth routes (`/auth/login`, `/auth/register`) and the post-registration onboarding route (`/onboarding`, `NTA-102`) render without the authenticated sidebar/bottom-nav shell.

---

## 3. API Contract

Consumes the existing backend Authentication API defined in [`specs/08-auth-and-user-profile.md`](./08-auth-and-user-profile.md):

- `POST /api/v1/auth/register`
  - Request: `{ "email": string, "password": string, "displayName"?: string | null }`
  - Response (`201 Created`): `AuthResponseDto`
- `POST /api/v1/auth/login`
  - Request: `{ "email": string, "password": string }`
  - Response (`200 OK`): `AuthResponseDto`
- Error payload (`400`, `401`, `403`, `404`, `409`, `500`):
  - `{ "code": string, "message": string }`

```ts
export type UserRole = 'User' | 'Moderator';

export interface AuthUserDto {
  id: string;
  email: string;
  displayName: string | null;
  role: UserRole;
}

export interface AuthResponseDto {
  accessToken: string;
  expiresAtUtc: string;
  user: AuthUserDto;
}

export interface ApiErrorDto {
  code: string;
  message: string;
}
```

---

## 4. Frontend Requirements (Angular)

### Architecture
- `src/app/core/`
  - `api-config.ts` — `API_BASE_URL` injection token.
  - `models/auth.models.ts` — typed DTOs (`RegisterRequestDto`, `LoginRequestDto`, `AuthUserDto`, `AuthResponseDto`, `ApiErrorDto`).
  - `services/auth.service.ts` — `AuthService` (signals for `currentUser`, `isAuthenticated`, `token`; `login`, `register`, `logout`).
  - `services/loading.service.ts` — `LoadingService` (signal-based in-flight HTTP request tracker).
  - `services/notification.service.ts` — `NotificationService` (signal-based global error/info notifications with dismiss).
  - `interceptors/auth.interceptor.ts` — attaches `Authorization: Bearer <token>`.
  - `interceptors/loading.interceptor.ts` — increments/decrements active request counter.
  - `interceptors/error.interceptor.ts` — normalizes `{ code, message }` and HTTP `400/401/403/404/409/500`, handles 401 session expiry, pushes notifications.
  - `guards/auth.guard.ts` — `authGuard` & `guestGuard`.
- `src/app/auth/`
  - `login/login.ts|html|scss` — Login page with client-side validation (required email, valid format, required password), inline error display, loading state, and link to Register.
  - `register/register.ts|html|scss` — Register page with client-side validation matching backend rules (email format, password ≥ 8 chars with uppercase, lowercase, digit, optional display name ≤ 100 chars), inline error display, loading state, and link to Login.
- `src/app/shared/`
  - `section-placeholder/section-placeholder.ts` — lightweight placeholder view for upcoming sections (`/diary`, `/calculator`, `/water`).
- `src/app/app.ts|html|scss`
  - Responsive authenticated shell with navigation (Каталог, Щоденник, Калькулятор, Вода), user info + Logout action, global loading bar, and global error notification banner.

---

## 5. Acceptance Criteria (Given-When-Then)

1. **User Registration**: Given a guest on `/auth/register`, when submitting valid email, password (≥ 8 chars, upper, lower, digit), and optional display name, then `POST /api/v1/auth/register` succeeds, JWT is saved in `localStorage`, and the user is redirected to `/onboarding` (see `specs/21-frontend-onboarding.md`).
2. **User Login & Bearer Header**: Given a registered user on `/auth/login`, when submitting valid credentials, then JWT is stored and subsequent calls (e.g. `GET /api/v1/products`) automatically include `Authorization: Bearer <token>`.
3. **User Logout**: Given an authenticated user, when clicking "Вийти", then JWT and user session are cleared and the user is redirected to `/auth/login`.
4. **Protected Route Guard**: Given an unauthenticated user navigating to `/products` or `/diary`, then `authGuard` redirects to `/auth/login?returnUrl=...`.
5. **Global Error Handling**: Given any API request returning `400`, `401`, `404`, or `500` (with `{ code, message }` or generic failure), then the error is parsed and displayed cleanly to the user without crashing the UI.
