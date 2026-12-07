# Feature Spec: Admin Dashboard, AI Usage Monitoring & User Management

## 1. Overview & User Story

- **Feature ID**: `FEAT-25`
- **Module**: Admin (`Admin/`) + AI Usage Telemetry (`AiRecommendations/`)
- **Target Audience**: Application administrators (`UserRole.Admin`)
- **User Story**:
  > Як адміністратор застосунку NutriFlow, я хочу мати захищену сторінку адміністрування (`/admin`) зі зведеною статистикою користувачів, активності та використання ШІ (запити, токени, заблоковані prompt-injection спроби), а також можливість переглядати список користувачів, змінювати їхні ролі та видаляти тестові/небажані акаунти, щоб контролювати стан сервісу та витрати на Azure OpenAI.

---

## 2. Architecture & Layering

Follows Clean / Onion Architecture without CQRS or MediatR:

- **Domain (`src/NutritionTrackingApp.Domain/`)**:
  - `Enums/UserRole.cs` — extend enum with `Admin = 2` (`User = 0`, `Moderator = 1`, `Admin = 2`).
  - `Admin/AiUsageLog.cs` — entity inheriting from `BaseEntity` recording each AI chat attempt:
    - `Guid UserId`
    - `string Provider` (`"AzureOpenAI"` | `"Mock"` | `"Blocked"`)
    - `int PromptTokens`
    - `int CompletionTokens`
    - `int TotalTokens`
    - `bool PromptInjectionDetected`
    - `bool WeightLossAdviceBlocked`
    - `bool IsSuccess`
    - `DateTime CreatedAtUtc`
  - `Admin/IAdminRepository.cs` — read/aggregation queries for overview metrics, paged user summaries, and `AddAiUsageLogAsync`.
- **Application (`src/NutritionTrackingApp.Application/`)**:
  - `Options/AuthOptions.cs` — add `AdminEmails` (`string[]` or comma-separated `string`, bound from `Auth__AdminEmails`).
  - `Auth/AuthService.cs` — on register and login (both Local and Google OAuth), if the user's normalized email is in `Auth:AdminEmails`, ensure `user.Role = UserRole.Admin`. Public registration DTO never accepts `Role` from the client.
  - `AiRecommendations/AiChatDtos.cs` — extend `AiCompletionResult` with optional token usage (`int PromptTokens = 0`, `int CompletionTokens = 0`, `int TotalTokens = 0`).
  - `AiRecommendations/AiRecommendationService.cs` — persist an `AiUsageLog` record after every chat attempt (including prompt-injection blocks, critical-deficit blocks, successful completions, and provider failures).
  - `Admin/AdminDtos.cs` — positional `record` DTOs (`AdminOverviewDto`, `AdminUsersQueryDto`, `AdminUserSummaryDto`, `PagedAdminUsersDto`, `UpdateUserRoleDto`).
  - `Admin/AdminValidators.cs` — FluentValidation (`AdminUsersQueryDtoValidator`, `UpdateUserRoleDtoValidator`).
  - `Admin/AdminService.cs` (`IAdminService` / `AdminService`) — business logic returning `Result<T>` / `Result`.
- **Infrastructure (`src/NutritionTrackingApp.Infrastructure/`)**:
  - `Data/Configurations/AiUsageLogConfiguration.cs` (`IEntityTypeConfiguration<AiUsageLog>`) with index on `(CreatedAtUtc)` and `(UserId, CreatedAtUtc)`, FK to `Users` with `DeleteBehavior.Cascade`.
  - `Ai/AzureOpenAiClient.cs` — parse `usage.prompt_tokens`, `usage.completion_tokens`, `usage.total_tokens` from Azure OpenAI chat completion response.
  - `Admin/AdminRepository.cs` — EF Core queries for overview metrics, paged users, role updates, and user deletion.
  - EF Core migration: `AddAiUsageLogsTable`.
- **API (`src/NutritionTrackingApp.Api/`)**:
  - `Controllers/AdminController.cs` — thin `[ApiController]`, `[Authorize(Roles = "Admin")]`, `[Route("api/v1/admin")]` controller delegating directly to `IAdminService` and returning `result.ToActionResult()`.
- **Azure Deployment (`infra/azure/`)**:
  - Add optional `Auth__AdminEmails` to `.env.example`, `infra/azure/.env.azure.example`, `infra/azure/main.bicep`, `infra/azure/deploy.ps1`, and `infra/azure/deploy.sh`.

---

## 3. Business Rules & Security

### 3.1 Admin Access & Role Bootstrap
1. No separate `/admin/login` form is created; admins sign in via the standard `/login` flow (Local or Google OAuth).
2. `Auth:AdminEmails` accepts a comma- or semicolon-separated list of emails (case-insensitive, trimmed).
3. Whenever a user registers or logs in with an email present in `Auth:AdminEmails`, their role is automatically promoted to `UserRole.Admin` before issuing the JWT.
4. All `/api/v1/admin/*` endpoints require a valid JWT with `role = "Admin"`. Unauthenticated requests return `401 Unauthorized`; authenticated non-admin requests return `403 Forbidden`.

### 3.2 User Management Safeguards
1. **No Self-Demotion**: An admin cannot downgrade their own role (`userId == currentUserId` and new role != `Admin`) -> `400 Bad Request` (`Admin.SelfRoleChangeNotAllowed`).
2. **No Self-Deletion**: An admin cannot delete their own account (`userId == currentUserId`) -> `400 Bad Request` (`Admin.SelfDeleteNotAllowed`).
3. **Last Admin Protection**: Cannot demote or delete the last remaining `Admin` user in the system -> `400 Bad Request` (`Admin.LastAdminProtected`).
4. **Cascade Cleanup on Delete**: Deleting a user removes their profile, food diary entries, water intake entries, weight entries, AI usage logs, and user-owned custom products cleanly within a single database transaction.

### 3.3 Usage & Activity Metrics
1. **Active User (7d / 30d)**: Distinct user with at least one food diary entry, water intake log, weight entry, or AI usage log within the last 7 / 30 UTC days.
2. **AI Usage Telemetry**:
   - Captures `PromptTokens`, `CompletionTokens`, `TotalTokens` from Azure OpenAI responses (`0` for `Mock` or blocked requests).
   - Never stores raw user message text or AI reply text in `AiUsageLogs` (privacy-by-design).
   - Logging failures must not break the user's chat response (catch & log warning).

---

## 4. Validation Rules (FluentValidation)

### `AdminUsersQueryDtoValidator`
| Field | Rule |
| :--- | :--- |
| `Page` | `>= 1` (default `1`) |
| `PageSize` | `1..100` (default `20`) |
| `Search` | Optional, max length `100` |
| `Role` | Optional, valid `UserRole` enum value when provided |

### `UpdateUserRoleDtoValidator`
| Field | Rule |
| :--- | :--- |
| `Role` | Must be a valid `UserRole` enum value (`User`, `Moderator`, `Admin`) |

---

## 5. API Contract

All endpoints require `Authorization: Bearer <token>` with `Admin` role.

### 5.1 Get Platform Overview
- **Route**: `GET /api/v1/admin/overview`
- **Status Codes**: `200 OK`, `401 Unauthorized`, `403 Forbidden`
- **Response (`200 OK`)**:
```json
{
  "generatedAtUtc": "2026-12-07T19:50:00Z",
  "users": {
    "total": 42,
    "newLast7Days": 8,
    "newLast30Days": 25,
    "activeLast7Days": 19,
    "adminsCount": 1
  },
  "activity": {
    "totalFoodDiaryEntries": 640,
    "foodDiaryEntriesLast7Days": 128,
    "totalWaterEntries": 410,
    "totalWeightEntries": 95,
    "totalLocalProducts": 120,
    "totalExternalCachedProducts": 85
  },
  "aiUsage": {
    "totalRequests": 154,
    "requestsLast7Days": 62,
    "azureOpenAiRequests": 148,
    "mockRequests": 2,
    "blockedInjectionRequests": 4,
    "criticalDeficitBlockedRequests": 1,
    "failedRequests": 0,
    "totalPromptTokens": 48200,
    "totalCompletionTokens": 29450,
    "totalTokens": 77650,
    "tokensLast7Days": 31200
  }
}
```

### 5.2 Get Paged Users
- **Route**: `GET /api/v1/admin/users?search=&role=&page=1&pageSize=20`
- **Status Codes**: `200 OK`, `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`
- **Response (`200 OK`)**:
```json
{
  "items": [
    {
      "userId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "email": "user@example.com",
      "displayName": "Olena",
      "role": "User",
      "authProvider": "Google",
      "createdAtUtc": "2026-12-01T10:15:00Z",
      "lastActivityAtUtc": "2026-12-07T18:40:00Z",
      "foodDiaryEntriesCount": 24,
      "waterEntriesCount": 18,
      "weightEntriesCount": 3,
      "aiRequestsCount": 7,
      "aiTotalTokens": 3420
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 42,
  "totalPages": 3
}
```

### 5.3 Update User Role
- **Route**: `PATCH /api/v1/admin/users/{userId}/role`
- **Request Body**:
```json
{
  "role": "Admin"
}
```
- **Status Codes**: `200 OK` (returns updated `AdminUserSummaryDto`), `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`, `404 Not Found`

### 5.4 Delete User
- **Route**: `DELETE /api/v1/admin/users/{userId}`
- **Status Codes**: `204 No Content`, `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`, `404 Not Found`

---

## 6. Frontend Requirements (Angular)

- **Route**: `/admin` (lazy-loaded standalone component `AdminDashboardPage`), protected by `authGuard` + `adminGuard` (checks `role === 'Admin'`, redirects non-admins to `/diary`).
- **Navigation**: Show **Адмінка** link in the app navigation only when the authenticated user has `role === 'Admin'`.
- **Dashboard Layout**:
  1. **KPI Cards Grid**:
     - Users (total, new 7d, active 7d)
     - Diary & Tracking Activity (food diary, water, weight, products)
     - AI Usage (requests total/7d, tokens total/7d, blocked prompt-injection count)
  2. **Users Management Table**:
     - Search input (debounced, by email or display name) + Role filter dropdown (`All`, `User`, `Moderator`, `Admin`).
     - Columns: User (name + email), Role badge, Provider (`Local`/`Google`), Registered date, Last activity, Activity counts (diary / water / AI requests & tokens), Actions.
     - **Actions**:
       - Role selector (`User` / `Moderator` / `Admin`) — disabled for the currently signed-in admin.
       - Delete button with confirmation modal — disabled for the currently signed-in admin.
     - Pagination controls (`Prev` / `Next` + page summary).
- **UX States**: Loading skeletons/spinners, empty search state, inline error banners, success toast/banner on role update or user deletion, manual Refresh button.

---

## 7. Acceptance Criteria (Given-When-Then)

1. **Admin Bootstrap via Environment Variable**:
   - **Given** `Auth__AdminEmails` contains `romanfarri@gmail.com`
   - **When** that user signs in via Google OAuth or email/password
   - **Then** their persisted role is `Admin`, the JWT contains `role = "Admin"`, and `/admin` is accessible.
2. **Non-Admin Access Denied**:
   - **Given** an authenticated user with role `User`
   - **When** they call `GET /api/v1/admin/overview` or navigate to `/admin`
   - **Then** the API returns `403 Forbidden` and the frontend redirects them away from `/admin`.
3. **AI Usage Telemetry Recorded**:
   - **Given** an authenticated user sends a chat message to `POST /api/v1/ai/chat`
   - **When** Azure OpenAI responds with token usage
   - **Then** an `AiUsageLog` row is saved with accurate token counts and reflected in `GET /api/v1/admin/overview` and `GET /api/v1/admin/users`.
4. **Prompt Injection Telemetry**:
   - **Given** a user submits a prompt-injection message blocked by `PromptInjectionGuard`
   - **When** the request finishes
   - **Then** an `AiUsageLog` row is saved with `PromptInjectionDetected = true`, `TotalTokens = 0`, and increments `blockedInjectionRequests`.
5. **Self-Protection on Role Change & Deletion**:
   - **Given** an admin calls `DELETE /api/v1/admin/users/{ownId}` or attempts to demote themselves
   - **Then** the API rejects the request with `400 Bad Request` and leaves the account unchanged.
6. **Delete Test User**:
   - **Given** an admin confirms deletion of a non-admin user (e.g., `smoketest-*@example.com`)
   - **When** `DELETE /api/v1/admin/users/{userId}` succeeds with `204 No Content`
   - **Then** the user and their dependent records are removed from the database and the table refreshes.
