# Feature Spec: Food Diary — Meal Logging (NTA-58)

## 1. Overview & User Story

- **Feature ID**: `NTA-58`
- **Module**: Food Diary
- **User Story**:
  > As a user, I want to log the food I eat (product, date, meal type, weight in grams) into my food diary, so that calories and macronutrients are calculated automatically and I can track my daily intake. I also want to delete a mistaken entry.

---

## 2. Business Rules & Logic

### 2.1 Proportional Nutrition Calculation

`Product` stores nutrition values **per 100 g**. For a diary entry the values are scaled to the eaten weight and **stored in the entry** (snapshot), so later changes to the product do not alter history.

```
value = Math.Round(productValuePer100g * weightGrams / 100.0, 1)
```

Applied independently to `Calories`, `ProteinGrams`, `FatGrams`, `CarbsGrams`.

Example: product 165 kcal / 100 g, weight 200 g → `Math.Round(165 * 200 / 100.0, 1) = 330.0` kcal.

### 2.2 Meal Types

```csharp
public enum MealType { Breakfast = 1, Lunch = 2, Dinner = 3, Snack = 4 }
```

Serialized as a **string** in JSON (`JsonStringEnumConverter`).

### 2.3 Processing Order

1. Validate the request DTO (FluentValidation) → `400 Bad Request` on failure.
2. Load product by `ProductId` → `404 Not Found` (`ProductNotFound`) if missing.
3. Calculate nutrition values (§2.1), create `FoodDiaryEntry`, call `IFoodDiaryRepository.AddAsync` exactly once.
4. Return `201 Created` with `FoodDiaryEntryResponseDto`.

Deletion: load entry by id → `404 Not Found` (`FoodDiaryEntryNotFound`) if missing; otherwise `DeleteAsync` and return `204 No Content`.

---

## 3. Validation Rules

Implemented via **FluentValidation** (`AbstractValidator<CreateFoodDiaryEntryDto>`), located next to the DTOs. The service maps the first failure into `Result.Failure(Error.Validation(PropertyName, ErrorMessage))`.

| Field         | Rule                                         | Error Message                                  |
|---------------|----------------------------------------------|------------------------------------------------|
| `ProductId`   | Must not be `Guid.Empty`                     | `"Product ID is required."`                    |
| `Date`        | Must not be `default(DateOnly)`              | `"Date is required."`                          |
| `MealType`    | Must be a defined `MealType` enum value      | `"Meal type must be Breakfast, Lunch, Dinner or Snack."` |
| `WeightGrams` | Must be `> 0` and `<= 10000`                 | `"Weight must be greater than 0."` / `"Weight cannot exceed 10000 grams."` |

| Not-found case                       | Error                                                       | HTTP |
|--------------------------------------|-------------------------------------------------------------|------|
| Product with `ProductId` doesn't exist | `Error.NotFound("ProductNotFound", "Product with ID '{id}' was not found.")` | 404 |
| Diary entry with `id` doesn't exist    | `Error.NotFound("FoodDiaryEntryNotFound", "Food diary entry with ID '{id}' was not found.")` | 404 |

An unparseable JSON body (e.g. unknown `mealType` string, malformed GUID) is rejected by ASP.NET Core model binding with `400 Bad Request`. A `null` body returns `Error.Validation("Body", "Request body cannot be null.")`.

---

## 4. Domain Model

```csharp
public class FoodDiaryEntry : BaseEntity
{
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public MealType MealType { get; set; }
    public double WeightGrams { get; set; }
    public double Calories { get; set; }
    public double ProteinGrams { get; set; }
    public double FatGrams { get; set; }
    public double CarbsGrams { get; set; }
}
```

`Id`, `CreatedAt`, `UpdatedAt` are inherited from `BaseEntity`.

Repository contract (`Domain/Interfaces`):

```csharp
public interface IFoodDiaryRepository
{
    Task<FoodDiaryEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FoodDiaryEntry>> GetByDateRangeAsync(DateOnly from, DateOnly to, Guid userId, CancellationToken cancellationToken = default);
    Task<FoodDiaryEntry> AddAsync(FoodDiaryEntry entry, CancellationToken cancellationToken = default);
    Task DeleteAsync(FoodDiaryEntry entry, CancellationToken cancellationToken = default);
}
```

---

## 5. API Contract

### 5.1 `POST /api/v1/food-diary/entries`

#### Request Body

```json
{
  "productId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "date": "2026-11-21",
  "mealType": "Lunch",
  "weightGrams": 200
}
```

#### Request DTO

```csharp
public record CreateFoodDiaryEntryDto(
    Guid ProductId,
    DateOnly Date,
    MealType MealType,
    double WeightGrams
);
```

#### Response DTO

```csharp
public record FoodDiaryEntryResponseDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    DateOnly Date,
    MealType MealType,
    double WeightGrams,
    double Calories,
    double ProteinGrams,
    double FatGrams,
    double CarbsGrams
);
```

#### Response (`201 Created`)

```json
{
  "id": "9b2f6c1e-3a54-4d0e-8f7a-1c2d3e4f5a6b",
  "productId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "productName": "Chicken breast",
  "date": "2026-11-21",
  "mealType": "Lunch",
  "weightGrams": 200,
  "calories": 330.0,
  "proteinGrams": 62.0,
  "fatGrams": 7.2,
  "carbsGrams": 0.0
}
```

#### Status Codes

| Code | When |
|------|------|
| 201 Created | Entry created |
| 400 Bad Request | Validation failure (§3) — body `{ "code": "...", "message": "..." }` |
| 404 Not Found | Product not found |

> The controller returns `201` via a new `ToCreatedResult()` helper in `ResultExtensions` (no `Location` header, because no `GET /entries/{id}` endpoint is in scope).

### 5.2 `DELETE /api/v1/food-diary/entries/{id}`

- **Route param**: `id` (`Guid`).

| Code | When |
|------|------|
| 204 No Content | Entry deleted (`result.ToActionResult()` for non-generic `Result`) |
| 404 Not Found  | Entry doesn't exist |

### 5.3 `GET /api/v1/food-diary/entries` (`NTA-89`)

Returns food diary entries strictly scoped to the authenticated user (`ICurrentUserService.UserId`), ordered by `Date`, `MealType`, `CreatedAt`, and `Id`.

- **Query parameters**:
  - `date` (`DateOnly?`) — single calendar date (`[date, date]`).
  - `from` (`DateOnly?`) — inclusive start date of range.
  - `to` (`DateOnly?`) — inclusive end date of range.
  - When no query parameters are provided, defaults to today's UTC date (`[today, today]`).
  - Rejects `from > to` (and combining `date` with `from`/`to`) via `GetFoodDiaryEntriesQueryDtoValidator` with `400 Bad Request`.

| Code | When |
|------|------|
| 200 OK | Returns `IReadOnlyList<FoodDiaryEntryResponseDto>` for the current user |
| 400 Bad Request | Validation failure (e.g. `from > to`) |
| 401 Unauthorized | User is not authenticated |

---

## 6. Layer Responsibilities

| Layer | Artifact | Responsibility |
|-------|----------|----------------|
| **Domain** | `FoodDiaryEntry` (`Entities/`), `MealType` (`Enums/`), `IFoodDiaryRepository` | Entity, enum, repository contract |
| **Infrastructure** | `NutritionDbContext` (`DbSet<FoodDiaryEntry>`, entity config), `FoodDiaryRepository`, `DependencyInjection` | Persistence; register `IFoodDiaryRepository` |
| **Application** | `DTOs/FoodDiary/FoodDiaryDtos.cs`, `CreateFoodDiaryEntryDtoValidator` | Positional record DTOs, FluentValidation |
| **Application** | `Services/FoodDiary/IFoodDiaryService` / `FoodDiaryService` | Validation, product lookup, calculation, persistence; returns `Result<FoodDiaryEntryResponseDto>` / `Result` |
| **Application** | `DependencyInjection` | Register service (validators are auto-registered) |
| **Api** | `FoodDiaryController` | Thin controller, no business logic |

---

## 7. Test Cases

Unit tests (xUnit + Moq) in `tests/NutritionTrackingApp.Tests/FoodDiary/`.

### 7.1 Calculation

| TC | Product per 100 g (kcal / P / F / C) | Weight | Expected (kcal / P / F / C) |
|----|--------------------------------------|--------|-----------------------------|
| TC-01 | 165 / 31 / 3.6 / 0 | 200 g | 330.0 / 62.0 / 7.2 / 0.0 |
| TC-02 | 52 / 0.3 / 0.2 / 13.8 | 120 g | 62.4 / 0.4 / 0.2 / 16.6 |
| TC-03 | 165 / 31 / 3.6 / 0 | 30 g | 49.5 / 9.3 / 1.1 / 0.0 |
| TC-04 | 165 / 31 / 3.6 / 0 | 100 g | 165.0 / 31.0 / 3.6 / 0.0 |

### 7.2 Validation

| TC | Input Override | Expected |
|----|----------------|----------|
| TC-05 | `WeightGrams = 0` | 400, property `WeightGrams` |
| TC-06 | `WeightGrams = -10` | 400, property `WeightGrams` |
| TC-06a | `WeightGrams = 10000.1` | 400, property `WeightGrams` |
| TC-07 | `MealType = (MealType)99` | 400, property `MealType` |
| TC-08 | `ProductId = Guid.Empty` | 400, property `ProductId` |
| TC-09 | `Date = default` | 400, property `Date` |
| TC-10 | Valid input, product missing in repository | 404 `ProductNotFound`; `AddAsync` never called |
| TC-11 | Each `MealType` value (Breakfast, Lunch, Dinner, Snack) | Passes validation |

### 7.3 Delete

| TC | Scenario | Expected |
|----|----------|----------|
| TC-12 | Existing entry | Success → 204; `DeleteAsync` called once |
| TC-13 | Non-existing id | 404 `FoodDiaryEntryNotFound`; `DeleteAsync` never called |

### 7.4 Controller

| TC | Scenario | Expected |
|----|----------|----------|
| TC-14 | `POST` success | `CreatedResult`, status 201, body `FoodDiaryEntryResponseDto` |
| TC-15 | `POST` validation failure | `BadRequestObjectResult` |
| TC-16 | `POST` product not found | `NotFoundObjectResult` |
| TC-17 | `DELETE` success | `NoContentResult` |
| TC-18 | `DELETE` not found | `NotFoundObjectResult` |

---

## 8. Acceptance Criteria

- **AC-1**: `POST /api/v1/food-diary/entries` for a product with `calories = 165` per 100 g and `weightGrams = 200` returns `201 Created` with `calories = 330.0`.
- **AC-2**: `POST` with `weightGrams <= 0` returns `400 Bad Request` with `code = "WeightGrams"`; nothing is persisted.
- **AC-3**: `DELETE /api/v1/food-diary/entries/{id}` for an existing entry returns `204 No Content`.
- **AC-4**: On successful `POST`, `IFoodDiaryRepository.AddAsync` is invoked exactly once (`Moq` `Times.Once`) with an entry holding the calculated values.
- **AC-5**: `POST` with an unknown `productId` returns `404 Not Found` with `code = "ProductNotFound"`; `AddAsync` is never called.
- **AC-6**: `DELETE` for a non-existing id returns `404 Not Found` with `code = "FoodDiaryEntryNotFound"`.
- **AC-7**: `POST` with an invalid `mealType` returns `400 Bad Request`; `mealType` is serialized as a string in requests and responses.
- **AC-8**: Calories and macros are stored rounded to one decimal place via `Math.Round(value, 1)`.
