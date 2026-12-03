# Feature Spec: Food Diary — Edit Entry (NTA-12)

## 1. Overview & User Story

- **Feature ID**: `NTA-12`
- **Module**: Food Diary
- **Depends on**: `04-food-diary-logging.md` (NTA-58)
- **User Story**:
  > As a user, I want to edit an existing food diary entry (product, date, meal type, weight), so that calories and macronutrients are recalculated automatically and my daily totals stay correct.

---

## 2. Business Rules & Logic

### 2.1 Recalculation

On update, `Calories`, `ProteinGrams`, `FatGrams`, `CarbsGrams` are recalculated from the (possibly replaced) product using the same formula as in spec 04:

```
value = Math.Round(productValuePer100g * weightGrams / 100.0, 1)
```

`ProductName` is refreshed from the product, `UpdatedAt` is set by the repository (`IFoodDiaryRepository.UpdateAsync`).

### 2.2 Processing Order

1. Authentication check → `401 Unauthorized`.
2. Null body → `400` (`Body`).
3. Validate the DTO (FluentValidation) → `400 Bad Request`.
4. Load entry by `id` → `404 Not Found` (`FoodDiaryEntryNotFound`).
5. Entry owned by another user → `403 Forbidden` (`FoodDiary.Forbidden`).
6. Load product by `ProductId` → `404 Not Found` (`ProductNotFound`); custom product of another user → `403` (`Product.Forbidden`).
7. Recalculate values, call `UpdateAsync` exactly once, return `200 OK` with `FoodDiaryEntryResponseDto`.

---

## 3. Validation Rules

`UpdateFoodDiaryEntryDtoValidator` (`AbstractValidator<UpdateFoodDiaryEntryDto>`) uses the same rules and messages as `CreateFoodDiaryEntryDtoValidator`:

| Field         | Rule                                    | Error Message |
|---------------|-----------------------------------------|---------------|
| `ProductId`   | Must not be `Guid.Empty`                | `"Product ID is required."` |
| `Date`        | Must not be `default(DateOnly)`         | `"Date is required."` |
| `MealType`    | Must be a defined `MealType` value      | `"Meal type must be Breakfast, Lunch, Dinner or Snack."` |
| `WeightGrams` | Must be `> 0` and `<= 10000`            | `"Weight must be greater than 0."` / `"Weight cannot exceed 10000 grams."` |

---

## 4. API Contract

### `PUT /api/v1/food-diary/entries/{id}`

- **Route param**: `id` (`Guid`).

#### Request Body

```json
{
  "productId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "date": "2026-11-21",
  "mealType": "Dinner",
  "weightGrams": 150
}
```

#### Request DTO

```csharp
public record UpdateFoodDiaryEntryDto(
    Guid ProductId,
    DateOnly Date,
    MealType MealType,
    double WeightGrams
);
```

#### Response (`200 OK`) — `FoodDiaryEntryResponseDto` (see spec 04)

```json
{
  "id": "9b2f6c1e-3a54-4d0e-8f7a-1c2d3e4f5a6b",
  "productId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "productName": "Chicken breast",
  "date": "2026-11-21",
  "mealType": "Dinner",
  "weightGrams": 150,
  "calories": 247.5,
  "proteinGrams": 46.5,
  "fatGrams": 5.4,
  "carbsGrams": 0.0
}
```

#### Status Codes

| Code | When |
|------|------|
| 200 OK | Entry updated |
| 400 Bad Request | Validation failure (§3) — body `{ "code": "...", "message": "..." }` |
| 401 Unauthorized | Not authenticated |
| 403 Forbidden | Entry (or custom product) belongs to another user |
| 404 Not Found | `FoodDiaryEntryNotFound` / `ProductNotFound` |

---

## 5. Layer Responsibilities

| Layer | Artifact | Responsibility |
|-------|----------|----------------|
| **Application** | `UpdateFoodDiaryEntryDto` (`FoodDiaryDtos.cs`), `UpdateFoodDiaryEntryDtoValidator` | Positional record DTO, FluentValidation |
| **Application** | `IFoodDiaryService.UpdateEntryAsync` / `FoodDiaryService` | Validation, lookups, recalculation, persistence; returns `Result<FoodDiaryEntryResponseDto>` |
| **Api** | `FoodDiaryController.UpdateEntry` | Thin controller, `result.ToActionResult()` |
| **Infrastructure** | `FoodDiaryRepository.UpdateAsync` (already exists) | Sets `UpdatedAt`, persists |

---

## 6. Test Cases

Unit tests (xUnit + Moq) in `tests/NutritionTrackingApp.Tests/FoodDiary/`.

| TC | Scenario | Expected |
|----|----------|----------|
| TC-U1 | Valid update, 165 kcal product, 150 g | Success; `Calories = 247.5`; `UpdateAsync` called once |
| TC-U2 | Product replaced | `ProductId`/`ProductName` and nutrients taken from the new product |
| TC-U3 | `WeightGrams = 0` / `-10` / `10000.1` | 400, property `WeightGrams`; `UpdateAsync` never called |
| TC-U4 | `MealType = (MealType)99` | 400, property `MealType` |
| TC-U5 | `ProductId = Guid.Empty` | 400, property `ProductId` |
| TC-U6 | `Date = default` | 400, property `Date` |
| TC-U7 | Non-existing entry id | 404 `FoodDiaryEntryNotFound`; `UpdateAsync` never called |
| TC-U8 | Product missing | 404 `ProductNotFound`; `UpdateAsync` never called |
| TC-U9 | Entry of another user | 403 `FoodDiary.Forbidden` |
| TC-U10 | Controller `PUT` success | `OkObjectResult`, status 200 |
| TC-U11 | Controller `PUT` validation failure / not found | `BadRequestObjectResult` / `NotFoundObjectResult` |

---

## 7. Acceptance Criteria

- **AC-1**: `PUT /api/v1/food-diary/entries/{id}` with valid data returns `200 OK` with recalculated calories and macros (rounded to one decimal).
- **AC-2**: Invalid fields (`weightGrams <= 0` or `> 10000`, `date == default`, invalid `mealType`) return `400 Bad Request`; nothing is persisted.
- **AC-3**: Non-existing `id` returns `404 Not Found` with `code = "FoodDiaryEntryNotFound"`.
- **AC-4**: On success `IFoodDiaryRepository.UpdateAsync` is invoked exactly once.
