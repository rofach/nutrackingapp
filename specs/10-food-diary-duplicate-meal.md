# Feature Spec: Food Diary — Duplicate Meal (NTA-30)

## 1. Overview & User Story

- **Feature ID**: `NTA-30`
- **Dependency**: `NTA-58` (Food Diary — Meal Logging)
- **Module**: Food Diary
- **Target Audience**: Authenticated users logging daily meals
- **User Story**:
  > As a user, I want to duplicate a meal from a past date to another date (such as today), so that I save time re-entering the same foods.

---

## 2. Business Rules & Logic

### 2.1 Meal Duplication Rules

1. **Authentication & Ownership**: When `ICurrentUserService` is present, the user must be authenticated (`401 Unauthorized` otherwise). Source entries are queried scoped to the current user's `UserId` when authenticated.
2. **Validation**: The request payload (`DuplicateMealDto`) is validated via **FluentValidation** (`DuplicateMealDtoValidator`). Validation failures return `400 Bad Request` (`Error.Validation`) before querying the repository.
3. **Source Lookup**: Query all `FoodDiaryEntry` records matching `SourceDate` and `SourceMealType` (and `UserId` when authenticated).
4. **Empty Source Meal**: If no entries exist for `SourceDate` + `SourceMealType`, return `Result.Failure` with `Error.NotFound("FoodDiaryMealNotFound", ...)` (`404 Not Found`) without writing to the repository.
5. **Target Meal Type Defaulting**:
   - Effective `TargetMealType = dto.TargetMealType ?? dto.SourceMealType`.
   - When `TargetMealType` is omitted (`null`), duplicated entries keep the same `MealType` as the source meal.
6. **Immutable Copy Semantics**:
   - For each source entry, create a **brand-new** `FoodDiaryEntry` with:
     - New unique `Id` (`Guid.NewGuid()`) — never reusing the source entry's `Id`.
     - `Date = dto.TargetDate`.
     - `MealType = dto.TargetMealType ?? dto.SourceMealType`.
     - Exact copies of `ProductId`, `ProductName`, `WeightGrams`, `Calories`, `ProteinGrams`, `FatGrams`, and `CarbsGrams` (no recalculation, no rounding drift).
     - `UserId = currentUserId ?? sourceEntry.UserId`.
   - Original source entries remain completely unmodified.
7. **Atomic Persistence**: All newly constructed entries are persisted together in a single batch operation via `IFoodDiaryRepository.AddRangeAsync`.

---

## 3. Validation Rules

Implemented via **FluentValidation** (`DuplicateMealDtoValidator : AbstractValidator<DuplicateMealDto>`), located alongside `FoodDiaryDtos.cs` and auto-registered by `AddValidatorsFromAssembly`.

| Field / Rule | Condition | Error Property / Code | Error Message |
|---|---|---|---|
| Request body | `dto is null` | `Body` | `"Request body cannot be null."` |
| `SourceDate` | Must not be `default(DateOnly)` | `SourceDate` | `"Source date is required."` |
| `TargetDate` | Must not be `default(DateOnly)` | `TargetDate` | `"Target date is required."` |
| `SourceMealType` | Must be a defined `MealType` enum value (`Breakfast`, `Lunch`, `Dinner`, `Snack`) | `SourceMealType` | `"Source meal type must be Breakfast, Lunch, Dinner or Snack."` |
| `TargetMealType` | When non-null, must be a defined `MealType` enum value | `TargetMealType` | `"Target meal type must be Breakfast, Lunch, Dinner or Snack."` |
| Same-slot guard | Reject when `SourceDate == TargetDate` AND `(TargetMealType ?? SourceMealType) == SourceMealType` | `TargetDate` | `"Target date and meal type must differ from source date and meal type."` |

> **Allowed same-date duplication**: `SourceDate == TargetDate` with a **different** `TargetMealType` (e.g., duplicating today's `Breakfast` to today's `Lunch`) is **valid**.

### Error Contracts

| Scenario | Error | HTTP Status |
|---|---|---|
| Validation failure | `Error.Validation(propertyName, message)` | `400 Bad Request` |
| No entries found for `SourceDate` + `SourceMealType` | `Error.NotFound("FoodDiaryMealNotFound", "No food diary entries were found for {date} ({mealType}).")` | `404 Not Found` |
| Unauthenticated user | `Error.Unauthorized("Auth.Unauthorized", "Authentication is required.")` | `401 Unauthorized` |

---

## 4. API Contract

### 4.1 `POST /api/v1/food-diary/meals/duplicate`

Duplicates all food diary entries from a source date and meal type to a target date and (optional) target meal type.

#### Request DTO (positional record)

```csharp
public record DuplicateMealDto(
    DateOnly SourceDate,
    MealType SourceMealType,
    DateOnly TargetDate,
    MealType? TargetMealType = null
);
```

#### Request Body Example (Defaulting `TargetMealType`)

```json
{
  "sourceDate": "2026-11-29",
  "sourceMealType": "Lunch",
  "targetDate": "2026-11-30"
}
```

#### Request Body Example (Explicit `TargetMealType`)

```json
{
  "sourceDate": "2026-11-29",
  "sourceMealType": "Lunch",
  "targetDate": "2026-11-30",
  "targetMealType": "Dinner"
}
```

#### Response (`201 Created`)

Returns `IReadOnlyList<FoodDiaryEntryResponseDto>`:

```json
[
  {
    "id": "a1b2c3d4-e5f6-4a7b-8c9d-0e1f2a3b4c5d",
    "productId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "productName": "Chicken Breast",
    "date": "2026-11-30",
    "mealType": "Lunch",
    "weightGrams": 200,
    "calories": 330.0,
    "proteinGrams": 62.0,
    "fatGrams": 7.2,
    "carbsGrams": 0.0
  }
]
```

#### Response (`404 Not Found`)

```json
{
  "code": "FoodDiaryMealNotFound",
  "message": "No food diary entries were found for 2026-11-29 (Lunch)."
}
```

#### Response (`400 Bad Request`)

```json
{
  "code": "TargetDate",
  "message": "Target date and meal type must differ from source date and meal type."
}
```

---

## 5. Layer Responsibilities

| Layer | Artifact | Responsibility |
|---|---|---|
| **Domain** | `IFoodDiaryRepository` | Add `GetByDateAndMealTypeAsync` and `AddRangeAsync` contracts |
| **Application** | `DuplicateMealDto`, `DuplicateMealDtoValidator` | Immutable positional record DTO and FluentValidation rules |
| **Application** | `IFoodDiaryService` / `FoodDiaryService` | Add `DuplicateMealAsync` using Result Pattern |
| **Infrastructure** | `FoodDiaryRepository` | Implement `GetByDateAndMealTypeAsync` (AsNoTracking, ordered) and atomic `AddRangeAsync` |
| **Api** | `FoodDiaryController` | Add thin `POST /api/v1/food-diary/meals/duplicate` endpoint returning `result.ToCreatedResult()` |
| **Tests** | `DuplicateMealDtoValidatorTests`, `FoodDiaryServiceTests`, `FoodDiaryControllerTests` | xUnit + Moq unit tests |

---

## 6. Acceptance Criteria (Given-When-Then)

1. **AC-1 (Yesterday to Today)**: Given a user has logged entries for yesterday's meal, When they call `POST /api/v1/food-diary/meals/duplicate` targeting today, Then all products from that meal are duplicated into today's date as new entries.
2. **AC-2 (Immutability & Macro Preservation)**: Given entries exist for `SourceDate` and `SourceMealType`, When duplicating to `TargetDate` (with explicit or omitted `TargetMealType`), Then new entries with unique IDs and exact preserved macros/weight are persisted, `201 Created` is returned with `IReadOnlyList<FoodDiaryEntryResponseDto>`, and original source entries remain untouched.
3. **AC-3 (Empty Source Meal)**: Given no entries exist for `SourceDate` and `SourceMealType`, When calling the duplicate endpoint, Then `404 Not Found` with error code `FoodDiaryMealNotFound` is returned and no entries are persisted.
4. **AC-4 (Validation)**: Given invalid input (`SourceDate == default`, `TargetDate == default`, undefined `SourceMealType` or `TargetMealType`, or duplicating into the exact same date and effective meal type), When calling the duplicate endpoint, Then `400 Bad Request` is returned via FluentValidation.
5. **AC-5 (Unit Test Coverage)**: Validator, service, and controller behavior are thoroughly covered by xUnit + Moq unit tests.

---

## 7. Unit Test Scenarios

| Area | Scenario | Expected Result |
|---|---|---|
| Validator | Valid DTO with explicit `TargetMealType` | Valid |
| Validator | Valid DTO with `TargetMealType = null` (different dates) | Valid |
| Validator | Same date with **different** `TargetMealType` | Valid |
| Validator | `SourceDate == default` | Invalid (`SourceDate`) |
| Validator | `TargetDate == default` | Invalid (`TargetDate`) |
| Validator | Undefined `SourceMealType` (`0`, `99`) | Invalid (`SourceMealType`) |
| Validator | Undefined `TargetMealType` (`0`, `99`) | Invalid (`TargetMealType`) |
| Validator | Same date + same explicit `TargetMealType` | Invalid (`TargetDate`) |
| Validator | Same date + `TargetMealType = null` | Invalid (`TargetDate`) |
| Service | Source has multiple entries, `TargetMealType = null` | Copies created with new IDs, `TargetDate`, `SourceMealType`, exact macros; `AddRangeAsync` called `Times.Once`; source entries unchanged |
| Service | Source has entries, explicit `TargetMealType` | Copies created with explicit `TargetMealType` |
| Service | Source meal has no entries | `Result.Failure` with `ErrorType.NotFound` / `FoodDiaryMealNotFound`; `AddRangeAsync` called `Times.Never` |
| Service | Invalid DTO or `null` DTO | `Result.Failure` with `ErrorType.Validation`; repository never called |
| Controller | Service returns `Result.Success` | `201 Created` with list of `FoodDiaryEntryResponseDto` |
| Controller | Service returns `FoodDiaryMealNotFound` | `404 Not Found` |
| Controller | Service returns `Error.Validation` | `400 Bad Request` |
