# Feature Spec: Water Balance Tracker

## 1. Overview & User Story

- **Feature ID**: `FEAT-11`
- **Module**: Water Tracking (`WaterTracking/`)
- **Target Audience**: Authenticated users tracking daily hydration
- **User Story**:
  > As a user, I want to log my water intake throughout the day (using quick presets like +250 ml / +500 ml or a custom ml amount), delete mistaken entries, and view my daily hydration progress against my daily goal, so that I can maintain proper hydration habits.

---

## 2. Business Rules & Logic

### 2.1 Water Intake Logging & Presets

1. **Volume Bounds**: Every water intake entry stores `AmountMl` as an integer strictly within **`1..5000` ml** (`AmountMl <= 0` or `AmountMl > 5000` is rejected with `400 Bad Request`).
2. **Quick Presets (`+250 ml` / `+500 ml`)**:
   - Supported via convenient integer values (`amountMl: 250` or `amountMl: 500`) **or** an optional `WaterPreset` enum field (`Glass250Ml = 250`, `Bottle500Ml = 500`, serialized as strings via `JsonStringEnumConverter`).
   - Resolution order:
     - When `AmountMl` is provided, it is validated against `1..5000` (and if `Preset` is also provided, `AmountMl` must match `(int)Preset`).
     - When `AmountMl` is omitted (`null`) and `Preset` is provided, effective `AmountMl = (int)Preset.Value` (`250` or `500`).
     - When both `AmountMl` and `Preset` are omitted, validation fails on `AmountMl` with `400 Bad Request`.
3. **Date & Timestamp Defaults**:
   - `ConsumedAt` (`DateTime`, UTC): defaults to `DateTime.UtcNow` when omitted; normalized to UTC when provided.
   - `Date` (`DateOnly`): defaults to `DateOnly.FromDateTime(effectiveConsumedAtUtc)` when omitted, ensuring consistent daily grouping.

### 2.2 Entry Deletion

- `DELETE /api/v1/water-tracking/entries/{id}` looks up the entry by `Id`:
  - Returns `404 Not Found` (`WaterIntakeEntryNotFound`) if no entry exists with that `Id`.
  - Returns `403 Forbidden` (`WaterTracking.Forbidden`) if `ICurrentUserService` is active and the entry belongs to another user.
  - Otherwise removes the entry via `IWaterIntakeRepository.DeleteAsync` and returns `204 No Content`.

### 2.3 Daily Hydration Progress Calculation

For a target `Date` (defaults to `DateOnly.FromDateTime(DateTime.UtcNow)` when query param `date` is omitted) and `DailyGoalMl` (defaults to **`2000` ml** when query param `dailyGoalMl` is omitted):

1. Query all `WaterIntakeEntry` records for `Date` (scoped to `ICurrentUserService.UserId` when authenticated), ordered chronologically by `ConsumedAt` ascending, then `Id` ascending.
2. Compute daily aggregates immediately from current persisted entries:
   - `TotalAmountMl = entries.Sum(e => e.AmountMl)` (`0` when no entries exist for the day).
   - `DailyGoalMl` = requested `dailyGoalMl` or default `2000` ml.
   - `ProgressPercent = Math.Round((double)TotalAmountMl / DailyGoalMl * 100.0, 1)` (e.g., `500 / 2000 * 100 = 25.0`; may exceed `100.0` when intake surpasses the goal).
   - `RemainingMl = Math.Max(0, DailyGoalMl - TotalAmountMl)` (clamped to `0` once `TotalAmountMl >= DailyGoalMl`).

Because totals are aggregated dynamically from persisted entries on read, adding or deleting an entry immediately updates `TotalAmountMl`, `ProgressPercent`, and `RemainingMl` on subsequent progress queries.

### 2.4 Authentication & Data Ownership

- `WaterTrackingController` requires authentication (`[Authorize]`, returning `401 Unauthorized` without a valid Bearer JWT).
- Consistent with `FoodDiaryService`, `WaterTrackingService` accepts an optional `ICurrentUserService?`:
  - When `ICurrentUserService` is present, unauthenticated calls return `Error.Unauthorized("Auth.Unauthorized", "Authentication is required.")`, created entries are bound to `UserId = currentUserService.UserId.Value`, daily queries filter by `UserId`, and cross-user deletions return `Error.Forbidden("WaterTracking.Forbidden", ...)`.
  - When `ICurrentUserService` is `null` (isolated service unit tests), `UserId` defaults to `Guid.Empty`.

---

## 3. Validation Rules

Implemented via **FluentValidation** (`CreateWaterIntakeEntryDtoValidator` and `GetDailyWaterProgressQueryDtoValidator`), located alongside the DTOs in `Application/WaterTracking/` and auto-registered by `AddValidatorsFromAssembly`.

### 3.1 `CreateWaterIntakeEntryDtoValidator`

| Field / Rule | Condition | Error Property / Code | Error Message |
|---|---|---|---|
| Request body | `dto is null` | `Body` | `"Request body cannot be null."` |
| Missing volume | `AmountMl is null && Preset is null` | `AmountMl` | `"Water amount is required."` |
| `AmountMl` lower bound | `AmountMl.HasValue && AmountMl.Value <= 0` | `AmountMl` | `"Water amount must be greater than 0 ml."` |
| `AmountMl` upper bound | `AmountMl.HasValue && AmountMl.Value > 5000` | `AmountMl` | `"Water amount cannot exceed 5000 ml."` |
| `Preset` enum validity | `Preset.HasValue` and not a defined `WaterPreset` | `Preset` | `"Preset must be Glass250Ml or Bottle500Ml."` |
| `AmountMl` vs `Preset` consistency | Both `AmountMl` and valid `Preset` provided, and `AmountMl.Value != (int)Preset.Value` | `AmountMl` | `"Water amount must match the selected preset."` |
| `Date` validity | `Date.HasValue && Date.Value == default(DateOnly)` | `Date` | `"Date cannot be empty."` |
| `ConsumedAt` validity | `ConsumedAt.HasValue && ConsumedAt.Value == default(DateTime)` | `ConsumedAt` | `"ConsumedAt timestamp cannot be empty."` |

### 3.2 `GetDailyWaterProgressQueryDtoValidator`

| Field / Rule | Condition | Error Property / Code | Error Message |
|---|---|---|---|
| `Date` | `Date == default(DateOnly)` | `Date` | `"Date is required."` |
| `DailyGoalMl` | `DailyGoalMl <= 0` or `DailyGoalMl > 20000` | `DailyGoalMl` | `"Daily water goal must be between 1 and 20000 ml."` |

### 3.3 Error Contracts

| Scenario | Error | HTTP Status |
|---|---|---|
| Validation failure (`AmountMl <= 0`, `AmountMl > 5000`, invalid `DailyGoalMl`, etc.) | `Error.Validation(propertyName, message)` | `400 Bad Request` |
| Unauthenticated user | `Error.Unauthorized("Auth.Unauthorized", "Authentication is required.")` | `401 Unauthorized` |
| Deleting another user's entry | `Error.Forbidden("WaterTracking.Forbidden", "You do not have permission to access this water intake entry.")` | `403 Forbidden` |
| Water intake entry with `id` does not exist | `Error.NotFound("WaterIntakeEntryNotFound", "Water intake entry with ID '{id}' was not found.")` | `404 Not Found` |

---

## 4. Domain Model (`Domain/WaterTracking/`)

```csharp
public enum WaterPreset
{
    Glass250Ml = 250,
    Bottle500Ml = 500
}

public class WaterIntakeEntry : BaseEntity
{
    public Guid UserId { get; set; }
    public int AmountMl { get; set; }
    public DateOnly Date { get; set; }
    public DateTime ConsumedAt { get; set; }
}
```

`Id`, `CreatedAt`, and `UpdatedAt` are inherited from `BaseEntity`.

Repository contract:

```csharp
public interface IWaterIntakeRepository
{
    Task<WaterIntakeEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WaterIntakeEntry>> GetByDateAsync(DateOnly date, Guid? userId = null, CancellationToken cancellationToken = default);
    Task<WaterIntakeEntry> AddAsync(WaterIntakeEntry entry, CancellationToken cancellationToken = default);
    Task DeleteAsync(WaterIntakeEntry entry, CancellationToken cancellationToken = default);
}
```

---

## 5. API Contract (`/api/v1/water-tracking`)

### 5.1 `POST /api/v1/water-tracking/entries`

Logs a consumed water entry via direct `amountMl` (`1..5000`, including quick values `250` / `500`) or an optional `preset` (`Glass250Ml` / `Bottle500Ml`).

#### Request DTO

```csharp
public record CreateWaterIntakeEntryDto(
    int? AmountMl = null,
    DateOnly? Date = null,
    DateTime? ConsumedAt = null,
    WaterPreset? Preset = null
);
```

#### Request Body Examples

Custom or preset volume via `amountMl`:

```json
{
  "amountMl": 250,
  "date": "2026-12-03",
  "consumedAt": "2026-12-03T09:30:00Z"
}
```

Quick preset enum (minimal payload, defaults `date` and `consumedAt` to current UTC):

```json
{
  "preset": "Bottle500Ml"
}
```

#### Response DTO

```csharp
public record WaterIntakeEntryResponseDto(
    Guid Id,
    int AmountMl,
    DateOnly Date,
    DateTime ConsumedAt
);
```

#### Response (`201 Created`)

```json
{
  "id": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "amountMl": 250,
  "date": "2026-12-03",
  "consumedAt": "2026-12-03T09:30:00Z"
}
```

#### HTTP Status Codes

| Code | When |
|---|---|
| `201 Created` | Entry validated and persisted (`result.ToCreatedResult()`) |
| `400 Bad Request` | `AmountMl <= 0`, `AmountMl > 5000`, missing volume, or invalid field (`{ "code": "AmountMl", "message": "..." }`) |
| `401 Unauthorized` | Missing or invalid Bearer token |

---

### 5.2 `DELETE /api/v1/water-tracking/entries/{id}`

Deletes an existing water intake entry by `id` (`Guid`).

| Code | When |
|---|---|
| `204 No Content` | Entry deleted (`result.ToActionResult()`) |
| `401 Unauthorized` | Missing or invalid Bearer token |
| `403 Forbidden` | Entry belongs to a different user |
| `404 Not Found` | Entry with `id` does not exist (`code = "WaterIntakeEntryNotFound"`) |

---

### 5.3 `GET /api/v1/water-tracking/progress`

Returns daily water intake entries and calculated goal progress for a given date.

#### Query Parameters

| Parameter | Type | Default | Description |
|---|---|---|---|
| `date` | `DateOnly?` (`YYYY-MM-DD`) | Today (UTC) | Target calendar date |
| `dailyGoalMl` | `int` | `2000` | Daily hydration target in milliliters (`1..20000`) |

#### Query & Response DTOs

```csharp
public record GetDailyWaterProgressQueryDto(
    DateOnly Date,
    int DailyGoalMl = 2000
);

public record DailyWaterProgressDto(
    DateOnly Date,
    IReadOnlyList<WaterIntakeEntryResponseDto> Entries,
    int TotalAmountMl,
    int DailyGoalMl,
    double ProgressPercent,
    int RemainingMl
);
```

#### Response (`200 OK`)

`GET /api/v1/water-tracking/progress?date=2026-12-03`

```json
{
  "date": "2026-12-03",
  "entries": [
    {
      "id": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
      "amountMl": 250,
      "date": "2026-12-03",
      "consumedAt": "2026-12-03T09:30:00Z"
    },
    {
      "id": "8f14e45f-ceea-467a-9a38-0b1f8c2d9e10",
      "amountMl": 500,
      "date": "2026-12-03",
      "consumedAt": "2026-12-03T12:15:00Z"
    }
  ],
  "totalAmountMl": 750,
  "dailyGoalMl": 2000,
  "progressPercent": 37.5,
  "remainingMl": 1250
}
```

#### HTTP Status Codes

| Code | When |
|---|---|
| `200 OK` | Daily progress returned (`entries` is `[]` and `totalAmountMl = 0` when nothing was logged) |
| `400 Bad Request` | Malformed `date` or invalid `dailyGoalMl` (`<= 0` or `> 20000`) |
| `401 Unauthorized` | Missing or invalid Bearer token |

---

## 6. Layer Responsibilities (Vertical Slice `WaterTracking/`)

| Layer | Artifact | Responsibility |
|---|---|---|
| **Domain** | `WaterTracking/WaterIntakeEntry.cs`, `WaterTracking/WaterPreset.cs`, `WaterTracking/IWaterIntakeRepository.cs` | Entity, preset enum, repository interface |
| **Application** | `WaterTracking/WaterTrackingDtos.cs`, `WaterTracking/CreateWaterIntakeEntryDtoValidator.cs`, `WaterTracking/GetDailyWaterProgressQueryDtoValidator.cs` | Immutable positional record DTOs and FluentValidation rules |
| **Application** | `WaterTracking/WaterTrackingService.cs` (`IWaterTrackingService`, `WaterTrackingService`) + `DependencyInjection.cs` | Business logic, preset resolution, progress aggregation, Result pattern |
| **Infrastructure** | `WaterTracking/WaterIntakeRepository.cs`, `Data/Configurations/WaterIntakeEntryConfiguration.cs`, `Data/NutritionDbContext.cs`, `Migrations/*AddWaterIntakeEntriesTable*`, `DependencyInjection.cs` | EF Core mapping, SQL Server migration, repository implementation, GDPR user cleanup in `UserRepository` |
| **Api** | `WaterTracking/WaterTrackingController.cs` | Thin `[Authorize]` controller delegating to `IWaterTrackingService` |
| **Tests** | `tests/NutritionTrackingApp.Tests/WaterTracking/*` | xUnit + Moq unit tests and In-Memory integration tests |

---

## 7. Frontend Requirements (Angular)

- Quick-add buttons for **`+250 ml`** and **`+500 ml`** alongside a custom amount input (`1..5000` ml).
- Progress bar / ring displaying `totalAmountMl / dailyGoalMl`, `progressPercent`, and `remainingMl`.
- Chronological list of today's water entries with a delete action per entry that immediately refreshes the daily summary.

---

## 8. Acceptance Criteria (Given-When-Then)

1. **AC-1 (Valid Entry & Boundaries `1..5000`)**:
   - *Given* an authenticated user, *When* they send `POST /api/v1/water-tracking/entries` with `amountMl` equal to `1`, `250`, `500`, or `5000` (or `preset` equal to `"Glass250Ml"` / `"Bottle500Ml"`), *Then* the API persists the entry and returns `201 Created` with the created `WaterIntakeEntryResponseDto`.
2. **AC-2 (Validation Failure Out of Bounds)**:
   - *Given* an authenticated user, *When* they send `POST /api/v1/water-tracking/entries` with `amountMl <= 0` (e.g. `0`, `-100`) or `amountMl > 5000` (e.g. `5001`), *Then* the API returns `400 Bad Request` with `code = "AmountMl"` and nothing is persisted.
3. **AC-3 (Immediate Daily Progress Update on Add)**:
   - *Given* a user has `500 ml` logged for `2026-12-03` (`dailyGoalMl = 2000`), *When* they add another `+250 ml` entry for `2026-12-03` and call `GET /api/v1/water-tracking/progress?date=2026-12-03`, *Then* `totalAmountMl` immediately updates to `750`, `progressPercent` is `37.5`, `remainingMl` is `1250`, and `entries` contains both items.
4. **AC-4 (Immediate Daily Progress Update on Delete)**:
   - *Given* a user has `750 ml` (`250 ml` + `500 ml`) logged for `2026-12-03`, *When* they call `DELETE /api/v1/water-tracking/entries/{id}` for the `250 ml` entry, *Then* `204 No Content` is returned, and calling `GET /api/v1/water-tracking/progress?date=2026-12-03` immediately returns `totalAmountMl = 500`, `progressPercent = 25.0`, and `remainingMl = 1500`.
5. **AC-5 (Delete Non-Existent Entry)**:
   - *Given* no water intake entry exists with `id`, *When* calling `DELETE /api/v1/water-tracking/entries/{id}`, *Then* `404 Not Found` (`code = "WaterIntakeEntryNotFound"`) is returned.
6. **AC-6 (Default Date & Goal Exceeded)**:
   - *Given* a user calls `GET /api/v1/water-tracking/progress` without `date` or `dailyGoalMl`, *Then* today's UTC date and `dailyGoalMl = 2000` are used; if `totalAmountMl = 2500`, `progressPercent` is `125.0` and `remainingMl` is `0`.
