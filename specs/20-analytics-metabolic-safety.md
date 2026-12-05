# Feature Spec: Analytics, Weight Dynamics & Metabolic Safety

## 1. Overview & User Story

- **Feature ID**: `FEAT-20`
- **Jira Ticket**: `NTA-68`
- **Module**: Analytics (`Analytics/`)
- **Target Audience**: Authenticated users tracking nutrition, hydration, and body weight progress
- **User Story**:
  > As an authenticated user, I want to log and review my body weight history over time, view daily and periodic analytics reports (calorie and macronutrient plan completion, calorie distribution by meal type, water balance statistics, and optional micronutrient coverage), and receive deterministic metabolic safety evaluations, so that I can monitor my progress safely and be warned whenever my intake falls into a critical caloric deficit.

---

## 2. Architecture & Layering

Follows the repository's Clean / Onion Architecture without CQRS or MediatR:

- **Domain (`src/NutritionTrackingApp.Domain/Analytics/`)**:
  - `WeightEntry` entity inheriting `BaseEntity` (`Id`, `CreatedAt`, `UpdatedAt`) with `UserId`, `Date`, `WeightKg`, `Note`.
  - `MetabolicStatus` enum (`WithinNorm`, `CriticalDeficit`, `CalorieSurplus`, `MicronutrientDeficit`), serialized as strings via `JsonStringEnumConverter`.
  - `IWeightRepository` repository interface.
- **Application (`src/NutritionTrackingApp.Application/Analytics/`)**:
  - `IWeightTrackingService` / `WeightTrackingService` — weight entry logging, deletion, and time-series dynamics aggregation.
  - `IMetabolicSafetyEvaluator` / `MetabolicSafetyEvaluator` — deterministic metabolic safety classification (**strictly zero dependencies on any AI/LLM services**).
  - `IAnalyticsService` / `AnalyticsService` — daily and periodic report aggregation combining `IFoodDiaryRepository`, `IWaterIntakeRepository`, `IProductRepository`, `IUserRepository`, `INutritionGoalService`, and `IMetabolicSafetyEvaluator`.
  - Positional `record` DTOs and FluentValidation validators (`AbstractValidator<TDto>`).
- **Infrastructure (`src/NutritionTrackingApp.Infrastructure/`)**:
  - `Analytics/WeightRepository.cs` implementing `IWeightRepository`.
  - `Data/Configurations/WeightEntryConfiguration.cs` (`IEntityTypeConfiguration<WeightEntry>`).
  - `NutritionDbContext.WeightEntries` (`DbSet<WeightEntry>`) + EF Core migration `AddWeightEntriesTable`.
  - `WaterTracking/WaterIntakeRepository.cs` extended with `GetByDateRangeAsync(DateOnly from, DateOnly to, Guid userId, CancellationToken)` (and added to `IWaterIntakeRepository`).
  - `Repositories/UserRepository.cs`: `DeleteAccountDataAsync` removes all `WeightEntries` owned by `userId`.
- **API (`src/NutritionTrackingApp.Api/Controllers/AnalyticsController.cs`)**:
  - Thin `[ApiController]`, `[Authorize]`, `[Route("api/v1/analytics")]` controller delegating directly to `IWeightTrackingService` and `IAnalyticsService` and mapping `Result` / `Result<T>` via `ResultExtensions`.

---

## 3. Business Rules & Logic

### 3.1 Weight Tracking & Dynamics

1. **Weight Bounds**: `WeightKg` must be within `AnthropometryConstants.MinWeightKg` (`20`) and `AnthropometryConstants.MaxWeightKg` (`400`) inclusive.
2. **Defaults**:
   - `Date` (`DateOnly`): defaults to `DateOnly.FromDateTime(DateTime.UtcNow)` when omitted.
   - `Note` (`string?`): optional, trimmed when provided, max length `500` characters; whitespace-only values are normalized to `null`.
3. **Multiple Entries per Day**: A user may log multiple weigh-ins on the same date; entries are ordered chronologically by `Date` ascending, then `CreatedAt` ascending, then `Id` ascending.
4. **Ownership & Deletion**:
   - Entries are strictly scoped to `ICurrentUserService.UserId`.
   - `DELETE /api/v1/analytics/weight/{id}` returns `404 Not Found` (`WeightEntryNotFound`) if the entry does not exist or belongs to another user; otherwise deletes it and returns `204 No Content`.
5. **Time-Series Summary (`WeightDynamicsDto`)**:
   - For a requested `[StartDate, EndDate]` range:
     - `Entries`: ordered list of `WeightEntryResponseDto`.
     - When `Entries.Count > 0`:
       - `StartWeightKg` = first entry's `WeightKg`.
       - `LatestWeightKg` = last entry's `WeightKg`.
       - `WeightChangeKg` = `Math.Round(LatestWeightKg - StartWeightKg, 2)`.
       - `MinWeightKg` = minimum `WeightKg` in range.
       - `MaxWeightKg` = maximum `WeightKg` in range.
       - `AverageWeightKg` = `Math.Round(Entries.Average(e => e.WeightKg), 2)`.
     - When `Entries.Count == 0`: all summary weight fields are `null` and `TotalEntries = 0`.

### 3.2 Targets & BMR Resolution

1. Load the authenticated user (including `UserProfile`) via `IUserRepository.GetByIdAsync(userId)`.
2. **Daily Calorie & Macro Targets**:
   - `DailyCalorieTarget` = `profile.DailyCalorieTarget` (defaults to `UserProfile.DefaultDailyCalorieTarget = 2000.0`).
   - `TargetProteinGrams`, `TargetFatGrams`, `TargetCarbsGrams` = values stored on `profile` (or calculated via `INutritionGoalService` when complete anthropometry is present).
3. **BMR Resolution**:
   - If `profile` has complete anthropometry (`Gender`, `Age`, `WeightKg`, `HeightCm`, `ActivityLevel`, `Goal`), invoke `INutritionGoalService.CalculateGoalsAsync(...)` to obtain `Bmr` (Mifflin-St Jeor, rounded to 2 decimals) and ensure consistent daily targets.
   - If anthropometry is incomplete, `BmrCalories` is `null` (so `< 60% BMR` cannot be triggered, while `CalorieSurplus` still evaluates against `DailyCalorieTarget`).

### 3.3 Metabolic Safety Evaluation (`IMetabolicSafetyEvaluator`)

`IMetabolicSafetyEvaluator` is a pure, deterministic application service with **no dependency on AI/LLM services**.

Evaluation precedence (checked strictly in this order):

| Priority | Status | Trigger Condition | `BlockWeightLossAdvice` | `WarningMessage` |
|---|---|---|---|---|
| 1 | `CriticalDeficit` | `bmrCalories.HasValue && bmrCalories.Value > 0 && evaluatedDailyCalories < bmrCalories.Value * 0.60` | `true` | `"Critical caloric deficit detected: daily intake is below 60% of your Basal Metabolic Rate (BMR). Weight-loss recommendations are disabled for your safety."` |
| 2 | `CalorieSurplus` | `dailyCalorieTarget > 0 && evaluatedDailyCalories > dailyCalorieTarget * 1.15` | `false` | `null` |
| 3 | `MicronutrientDeficit` | Micronutrient data is available, `prolongedWindowDays >= 3` (at least 3 logged days with micronutrient data in a periodic report), and at least one tracked micronutrient averages `< 50%` of its Daily Reference Intake (DRI) | `false` | `"Prolonged micronutrient deficit detected in the selected period. Consider diversifying nutrient-dense foods."` |
| 4 | `WithinNorm` | All other cases | `false` | `null` |

Notes on thresholds and rounding:
- `CriticalDeficitThresholdCalories = bmrCalories.HasValue ? Math.Round(bmrCalories.Value * 0.60, 1) : null`
- `CalorieSurplusThresholdCalories = Math.Round(dailyCalorieTarget * 1.15, 1)`
- Comparison for `CriticalDeficit` uses exact `evaluatedDailyCalories < bmrCalories.Value * 0.60` (so exactly `60%` of BMR is **not** a critical deficit).
- Comparison for `CalorieSurplus` uses exact `evaluatedDailyCalories > dailyCalorieTarget * 1.15` (so exactly `+15%` above target is **not** a surplus).
- **Daily report**: `evaluatedDailyCalories` is the total calories consumed on `Date` (`0` if no food entries are logged).
- **Periodic report**:
  - When `LoggedFoodDaysCount > 0`: `evaluatedDailyCalories` is the average daily calories across days that have food entries (`TotalCalories / LoggedFoodDaysCount`), avoiding false `CriticalDeficit` alerts caused by unlogged days in a wide date range.
  - When `LoggedFoodDaysCount == 0`: `evaluatedDailyCalories = 0`.

### 3.4 Daily & Periodic Analytics Reports

#### Nutrition Plan Completion (`NutritionPlanProgressDto`)
- Aggregates `FoodDiaryEntry` records for the user over the target date (or `[StartDate, EndDate]`).
- For daily reports: compares day totals against daily targets.
- For periodic reports: compares period totals against `dailyTarget * totalDays` and also exposes daily averages (`AverageDailyCalories`, `AverageDailyProteinGrams`, `AverageDailyFatGrams`, `AverageDailyCarbsGrams`).
- Percentage helper: `target > 0 ? Math.Round(consumed / target * 100.0, 1) : null` (for nullable macro targets, percent is `null` when target is `null` or `<= 0`).

#### Meal Type Breakdown (`MealCalorieBreakdownDto`)
- Always returns all 4 `MealType` values (`Breakfast`, `Lunch`, `Dinner`, `Snack`) in enum order.
- For each meal type:
  - `MealType` (string enum)
  - `Calories` (`Math.Round(sum, 1)`)
  - `PercentageOfTotal` (`totalCalories > 0 ? Math.Round(mealCalories / totalCalories * 100.0, 1) : 0.0`)
  - `EntryCount` (number of food diary entries)

#### Water Balance Statistics (`WaterBalanceSummaryDto`)
- Queries `IWaterIntakeRepository.GetByDateRangeAsync(startDate, endDate, userId)` (for daily report, `startDate == endDate == date`).
- Computes:
  - `TotalAmountMl` = sum of `AmountMl` in range.
  - `DailyGoalMl` = requested `dailyWaterGoalMl` (default `2000`).
  - `AverageDailyAmountMl` = `Math.Round((double)TotalAmountMl / totalDays, 1)`.
  - `GoalCompletionPercent` = `Math.Round((double)TotalAmountMl / (DailyGoalMl * totalDays) * 100.0, 1)`.
  - `DaysGoalMet` = count of distinct dates in `[startDate, endDate]` where daily sum `>= DailyGoalMl`.
  - `TotalDays` = `(endDate.DayNumber - startDate.DayNumber) + 1`.

#### Optional Micronutrient Coverage (`MicronutrientCoverageDto?`)
- Uses `Product.Micronutrients` (`ProductMicronutrients`) for distinct `ProductId`s referenced by the user's `FoodDiaryEntry` records in the date range, scaled by `entry.WeightGrams / 100.0`.
- Standard Daily Reference Intakes (DRI) used for percentage calculation:
  - `VitaminAMcg`: `900` mcg
  - `VitaminCMg`: `90` mg
  - `VitaminDMcg`: `15` mcg
  - `VitaminB12Mcg`: `2.4` mcg
  - `CalciumMg`: `1000` mg
  - `IronMg`: `18` mg
  - `PotassiumMg`: `3400` mg
  - `SodiumMg`: `2300` mg
- If no consumed products in the period have any non-null micronutrient values, `Micronutrients` is `null` (omitted/null cleanly without failing the report).
- When at least one micronutrient value is available, returns per-nutrient daily average intake and `%` of DRI (for any nutrient with non-null data; `null` for nutrients without data).

### 3.5 Authentication & Account Cleanup

- All endpoints on `AnalyticsController` require `[Authorize]` (missing/invalid JWT → `401 Unauthorized`).
- All services verify `ICurrentUserService.IsAuthenticated` and `UserId` and return `Error.Unauthorized("Auth.Unauthorized", "Authentication is required.")` if unauthenticated.
- `UserRepository.DeleteAccountDataAsync(Guid userId)` deletes all `WeightEntries` where `e.UserId == userId` in addition to existing diary, water, custom product, profile, and user cleanup.

---

## 4. Validation Rules (FluentValidation)

All validators reside in `src/NutritionTrackingApp.Application/Analytics/` and are auto-registered via `AddValidatorsFromAssembly`.

### 4.1 `CreateWeightEntryDtoValidator`

| Field / Rule | Condition | Error Property / Code | Error Message |
|---|---|---|---|
| Request body | `dto is null` | `Body` | `"Request body cannot be null."` |
| `WeightKg` | `< 20` or `> 400` (`AnthropometryConstants.MinWeightKg..MaxWeightKg`) | `WeightKg` | `"Weight must be between 20 and 400 kg."` |
| `Date` | `Date.HasValue && Date.Value == default(DateOnly)` | `Date` | `"Date cannot be empty."` |
| `Note` | `Note is not null && Note.Trim().Length > 500` | `Note` | `"Note cannot exceed 500 characters."` |

### 4.2 `GetWeightDynamicsQueryDtoValidator` & `GetPeriodReportQueryDtoValidator`

| Field / Rule | Condition | Error Property / Code | Error Message |
|---|---|---|---|
| `StartDate` | `StartDate == default(DateOnly)` | `StartDate` | `"StartDate is required."` |
| `EndDate` | `EndDate == default(DateOnly)` | `EndDate` | `"EndDate is required."` |
| Date range order | `StartDate > EndDate` | `StartDate` | `"StartDate must be less than or equal to EndDate."` |
| Max range span | `(EndDate.DayNumber - StartDate.DayNumber) + 1 > 366` | `EndDate` | `"Date range cannot exceed 366 days."` |
| `DailyWaterGoalMl` *(period report only)* | `<= 0` or `> 20000` | `DailyWaterGoalMl` | `"Daily water goal must be between 1 and 20000 ml."` |

### 4.3 `GetDailyReportQueryDtoValidator`

| Field / Rule | Condition | Error Property / Code | Error Message |
|---|---|---|---|
| `Date` | `Date == default(DateOnly)` | `Date` | `"Date is required."` |
| `DailyWaterGoalMl` | `<= 0` or `> 20000` | `DailyWaterGoalMl` | `"Daily water goal must be between 1 and 20000 ml."` |

---

## 5. Domain Model & Database Schema

### 5.1 Domain Types (`src/NutritionTrackingApp.Domain/Analytics/`)

```csharp
public enum MetabolicStatus
{
    WithinNorm,
    CriticalDeficit,
    CalorieSurplus,
    MicronutrientDeficit
}

public class WeightEntry : BaseEntity
{
    public Guid UserId { get; set; }
    public DateOnly Date { get; set; }
    public double WeightKg { get; set; }
    public string? Note { get; set; }
}

public interface IWeightRepository
{
    Task<WeightEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WeightEntry>> GetByDateRangeAsync(
        Guid userId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default);
    Task<WeightEntry?> GetLatestAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<WeightEntry> AddAsync(WeightEntry entry, CancellationToken cancellationToken = default);
    Task DeleteAsync(WeightEntry entry, CancellationToken cancellationToken = default);
}
```

### 5.2 EF Core Configuration & Migration

- Table: `WeightEntries` (`WeightEntryConfiguration : IEntityTypeConfiguration<WeightEntry>`).
- Columns:
  - `Id` (`uniqueidentifier`, PK)
  - `UserId` (`uniqueidentifier`, required)
  - `Date` (`date`, required)
  - `WeightKg` (`float`, required)
  - `Note` (`nvarchar(500)`, nullable)
  - `CreatedAt` (`datetime2`, required)
  - `UpdatedAt` (`datetime2`, nullable)
- Indexes:
  - `IX_WeightEntries_UserId`
  - `IX_WeightEntries_Date`
  - `IX_WeightEntries_UserId_Date` (composite index for time-series queries)
- Migration name: `AddWeightEntriesTable` in `src/NutritionTrackingApp.Infrastructure/Migrations/`.

---

## 6. API Contract (`api/v1/analytics`)

All endpoints require `Authorization: Bearer <token>`. Error responses follow `{ "code": "...", "message": "..." }` via `ResultExtensions`.

### 6.1 Log Weight Entry

- **Method & Route**: `POST /api/v1/analytics/weight`
- **Request Body**:
```json
{
  "weightKg": 74.5,
  "date": "2026-12-05",
  "note": "Morning weigh-in"
}
```
- **Response (`201 Created`)**:
```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "date": "2026-12-05",
  "weightKg": 74.5,
  "note": "Morning weigh-in",
  "createdAt": "2026-12-05T08:15:00Z"
}
```
- **Status Codes**: `201 Created`, `400 Bad Request`, `401 Unauthorized`.

### 6.2 Delete Weight Entry

- **Method & Route**: `DELETE /api/v1/analytics/weight/{id}`
- **Status Codes**: `204 No Content`, `401 Unauthorized`, `404 Not Found`.

### 6.3 Get Weight Dynamics (Time Series)

- **Method & Route**: `GET /api/v1/analytics/weight`
- **Query Parameters**:
  - `startDate` (`DateOnly`, optional — defaults to `endDate.AddDays(-29)`)
  - `endDate` (`DateOnly`, optional — defaults to `DateOnly.FromDateTime(DateTime.UtcNow)`)
- **Response (`200 OK`)**:
```json
{
  "startDate": "2026-11-06",
  "endDate": "2026-12-05",
  "entries": [
    {
      "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "date": "2026-11-10",
      "weightKg": 76.0,
      "note": null,
      "createdAt": "2026-11-10T07:30:00Z"
    },
    {
      "id": "4fa85f64-5717-4562-b3fc-2c963f66afa7",
      "date": "2026-12-05",
      "weightKg": 74.5,
      "note": "Morning weigh-in",
      "createdAt": "2026-12-05T08:15:00Z"
    }
  ],
  "totalEntries": 2,
  "startWeightKg": 76.0,
  "latestWeightKg": 74.5,
  "weightChangeKg": -1.5,
  "minWeightKg": 74.5,
  "maxWeightKg": 76.0,
  "averageWeightKg": 75.25
}
```
- **Status Codes**: `200 OK`, `400 Bad Request` (e.g., `startDate > endDate`), `401 Unauthorized`.

### 6.4 Get Daily Analytics Report

- **Method & Route**: `GET /api/v1/analytics/reports/daily`
- **Query Parameters**:
  - `date` (`DateOnly`, optional — defaults to `DateOnly.FromDateTime(DateTime.UtcNow)`)
  - `dailyWaterGoalMl` (`int`, optional — defaults to `2000`)
- **Response (`200 OK`)**:
```json
{
  "date": "2026-12-05",
  "nutrition": {
    "consumedCalories": 1850.0,
    "targetCalories": 2100.0,
    "calorieCompletionPercent": 88.1,
    "consumedProteinGrams": 140.0,
    "targetProteinGrams": 150.0,
    "proteinCompletionPercent": 93.3,
    "consumedFatGrams": 55.0,
    "targetFatGrams": 58.3,
    "fatCompletionPercent": 94.3,
    "consumedCarbsGrams": 195.0,
    "targetCarbsGrams": 243.8,
    "carbsCompletionPercent": 80.0
  },
  "mealBreakdown": [
    { "mealType": "Breakfast", "calories": 480.0, "percentageOfTotal": 25.9, "entryCount": 2 },
    { "mealType": "Lunch", "calories": 650.0, "percentageOfTotal": 35.1, "entryCount": 3 },
    { "mealType": "Dinner", "calories": 520.0, "percentageOfTotal": 28.1, "entryCount": 2 },
    { "mealType": "Snack", "calories": 200.0, "percentageOfTotal": 10.8, "entryCount": 1 }
  ],
  "water": {
    "totalAmountMl": 1750,
    "dailyGoalMl": 2000,
    "averageDailyAmountMl": 1750.0,
    "goalCompletionPercent": 87.5,
    "daysGoalMet": 0,
    "totalDays": 1
  },
  "micronutrients": null,
  "metabolicSafety": {
    "status": "WithinNorm",
    "evaluatedDailyCalories": 1850.0,
    "bmrCalories": 1750.0,
    "criticalDeficitThresholdCalories": 1050.0,
    "calorieSurplusThresholdCalories": 2415.0,
    "blockWeightLossAdvice": false,
    "warningMessage": null
  }
}
```
- **Status Codes**: `200 OK`, `400 Bad Request`, `401 Unauthorized`, `404 Not Found` (if user does not exist).

### 6.5 Get Periodic Analytics Report

- **Method & Route**: `GET /api/v1/analytics/reports/period`
- **Query Parameters**:
  - `startDate` (`DateOnly`, required or defaults to `endDate.AddDays(-6)`)
  - `endDate` (`DateOnly`, optional — defaults to `DateOnly.FromDateTime(DateTime.UtcNow)`)
  - `dailyWaterGoalMl` (`int`, optional — defaults to `2000`)
- **Response (`200 OK`)**:
```json
{
  "startDate": "2026-11-29",
  "endDate": "2026-12-05",
  "totalDays": 7,
  "loggedFoodDaysCount": 6,
  "nutrition": {
    "consumedCalories": 11400.0,
    "targetCalories": 14700.0,
    "calorieCompletionPercent": 77.6,
    "consumedProteinGrams": 840.0,
    "targetProteinGrams": 1050.0,
    "proteinCompletionPercent": 80.0,
    "consumedFatGrams": 330.0,
    "targetFatGrams": 408.1,
    "fatCompletionPercent": 80.9,
    "consumedCarbsGrams": 1200.0,
    "targetCarbsGrams": 1706.6,
    "carbsCompletionPercent": 70.3
  },
  "averageDailyCalories": 1900.0,
  "averageDailyProteinGrams": 140.0,
  "averageDailyFatGrams": 55.0,
  "averageDailyCarbsGrams": 200.0,
  "mealBreakdown": [
    { "mealType": "Breakfast", "calories": 3000.0, "percentageOfTotal": 26.3, "entryCount": 10 },
    { "mealType": "Lunch", "calories": 4200.0, "percentageOfTotal": 36.8, "entryCount": 14 },
    { "mealType": "Dinner", "calories": 3200.0, "percentageOfTotal": 28.1, "entryCount": 12 },
    { "mealType": "Snack", "calories": 1000.0, "percentageOfTotal": 8.8, "entryCount": 6 }
  ],
  "water": {
    "totalAmountMl": 13500,
    "dailyGoalMl": 2000,
    "averageDailyAmountMl": 1928.6,
    "goalCompletionPercent": 96.4,
    "daysGoalMet": 5,
    "totalDays": 7
  },
  "micronutrients": null,
  "metabolicSafety": {
    "status": "WithinNorm",
    "evaluatedDailyCalories": 1900.0,
    "bmrCalories": 1750.0,
    "criticalDeficitThresholdCalories": 1050.0,
    "calorieSurplusThresholdCalories": 2415.0,
    "blockWeightLossAdvice": false,
    "warningMessage": null
  }
}
```
- **Status Codes**: `200 OK`, `400 Bad Request` (e.g., `startDate > endDate`), `401 Unauthorized`, `404 Not Found`.

---

## 7. Acceptance Criteria (Given-When-Then)

1. **Invalid Date Range Rejected (`StartDate > EndDate`)**:
   - **Given** an authenticated user,
   - **When** the client calls `GET /api/v1/analytics/weight?startDate=2026-12-10&endDate=2026-12-01` or `GET /api/v1/analytics/reports/period?startDate=2026-12-10&endDate=2026-12-01`,
   - **Then** the API returns `400 Bad Request` with validation error on `StartDate`.

2. **Critical Caloric Deficit Detection & Recovery**:
   - **Given** an authenticated user with complete anthropometry (e.g. `BMR = 1700` kcal, `60% BMR = 1020` kcal) and daily food intake totaling `700` kcal (`< 60% BMR`),
   - **When** the client requests `GET /api/v1/analytics/reports/daily?date=2026-12-05`,
   - **Then** the response returns `200 OK` with `metabolicSafety.status = "CriticalDeficit"`, `metabolicSafety.blockWeightLossAdvice = true`, and a non-empty `metabolicSafety.warningMessage`.
   - **When** the user logs additional food entries on `2026-12-05` bringing total calories to `1600` kcal (`>= 60% BMR` and `<= 115%` of daily target) and re-requests the daily report,
   - **Then** `metabolicSafety.status` transitions to `"WithinNorm"`, `metabolicSafety.blockWeightLossAdvice = false`, and `metabolicSafety.warningMessage = null`.

3. **Calorie Surplus Detection**:
   - **Given** an authenticated user with `DailyCalorieTarget = 2000` kcal (`+15%` threshold = `2300` kcal) and daily intake of `2400` kcal,
   - **When** the client requests the daily report,
   - **Then** `metabolicSafety.status = "CalorieSurplus"` and `metabolicSafety.blockWeightLossAdvice = false`.

4. **Prolonged Micronutrient Deficit Detection**:
   - **Given** an authenticated user with calorie intake within norm across `>= 3` logged days in a period whose consumed products contain micronutrient data averaging `< 50%` of DRI for at least one tracked micronutrient,
   - **When** the client requests `GET /api/v1/analytics/reports/period`,
   - **Then** `metabolicSafety.status = "MicronutrientDeficit"` and `micronutrients` contains the computed coverage percentages.

5. **Weight Entry Validation & Lifecycle**:
   - **Given** an authenticated user,
   - **When** posting a weight entry outside `20..400` kg (`AnthropometryConstants`),
   - **Then** the API returns `400 Bad Request`.
   - **When** posting valid weight entries, querying `GET /api/v1/analytics/weight`, and deleting an entry via `DELETE /api/v1/analytics/weight/{id}`,
   - **Then** entries are persisted, returned chronologically with accurate summary metrics, and removed cleanly (`204 No Content`), with cross-user deletion returning `404 Not Found`.

6. **Account Deletion Cleanup**:
   - **Given** a user with persisted `WeightEntry` records,
   - **When** `UserRepository.DeleteAccountDataAsync(userId)` executes,
   - **Then** all `WeightEntries` for that user are deleted from the database.
