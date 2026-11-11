# Feature: Food Diary & Daily Summary

## 1. Overview & User Story
- **Feature ID**: `FEAT-03`
- **Module**: Food Diary & Tracking
- **User Story**: 
  > As a user, I want to log food items into my daily diary grouped by meals (Breakfast, Lunch, Dinner, Snack) and see my consumed calories and macros compared to my daily targets in real time.

---

## 2. Business Rules & Logic

1. **Meal Categories**:
   - `Breakfast`, `Lunch`, `Dinner`, `Snack`.
2. **Nutritional Scaling**:
   - When a user logs a food product with a given `gramsConsumed`, the nutrients are automatically scaled:
     $$\text{CalculatedCalories} = \text{Product.Calories} \times \frac{\text{GramsConsumed}}{\text{Product.ServingSizeGrams}}$$
     $$\text{CalculatedNutrient} = \text{Product.Nutrient} \times \frac{\text{GramsConsumed}}{\text{Product.ServingSizeGrams}}$$
3. **Daily Aggregation**:
   - Total daily calories = sum of all meal entries for that calendar day.
   - Total macros = sum of protein, fat, and carbs for that calendar day.
   - Totals are returned alongside target values for immediate UI progress bar calculation.

---

## 3. API Contract

### 3.1 `GET /api/v1/food-diary/daily-summary`
Fetches all meals and progress for a specific day.

- **Query Parameters**:
  - `userId` (string, required): User ID.
  - `date` (string `yyyy-MM-dd`, optional): Target date; defaults to today (UTC).

#### Response (`200 OK`)
```json
{
  "date": "2026-11-11",
  "totalCalories": 750.5,
  "totalProteinGrams": 65.2,
  "totalFatGrams": 18.4,
  "totalCarbsGrams": 85.0,
  "targetCalories": 2200,
  "targetProteinGrams": 150.0,
  "targetFatGrams": 60.0,
  "targetCarbsGrams": 260.0,
  "meals": [
    {
      "mealType": "Breakfast",
      "totalCalories": 389.0,
      "totalProteinGrams": 16.9,
      "totalFatGrams": 6.9,
      "totalCarbsGrams": 66.3,
      "items": [
        {
          "id": "c3a105c3-3e11-4775-9c59-ec7f7c8ec1b0",
          "userId": "user-1",
          "date": "2026-11-11",
          "mealType": "Breakfast",
          "productId": "8e3b2e5d-7a6b-4e01-9f20-1a1a720db101",
          "productName": "Oatmeal (Rolled Oats)",
          "gramsConsumed": 100.0,
          "calories": 389.0,
          "proteinGrams": 16.9,
          "fatGrams": 6.9,
          "carbsGrams": 66.3
        }
      ]
    },
    {
      "mealType": "Lunch",
      "totalCalories": 361.5,
      "totalProteinGrams": 48.3,
      "totalFatGrams": 11.5,
      "totalCarbsGrams": 18.7,
      "items": []
    },
    {
      "mealType": "Dinner",
      "totalCalories": 0.0,
      "totalProteinGrams": 0.0,
      "totalFatGrams": 0.0,
      "totalCarbsGrams": 0.0,
      "items": []
    },
    {
      "mealType": "Snack",
      "totalCalories": 0.0,
      "totalProteinGrams": 0.0,
      "totalFatGrams": 0.0,
      "totalCarbsGrams": 0.0,
      "items": []
    }
  ]
}
```

---

### 3.2 `POST /api/v1/food-diary/entries`
Adds a product entry to a meal.

#### Request Body
```json
{
  "userId": "user-1",
  "date": "2026-11-11",
  "mealType": "Breakfast",
  "productId": "8e3b2e5d-7a6b-4e01-9f20-1a1a720db101",
  "gramsConsumed": 150.0
}
```

#### Response (`201 Created`)
Returns the created entry with scaled calculated calories and macros.

---

### 3.3 `DELETE /api/v1/food-diary/entries/{id}`
Deletes a logged entry.
- **Response**: `204 No Content` on success, `404 Not Found` if the entry does not exist.

---

## 4. Frontend Requirements (Angular)

- **Components**:
  - `DiaryViewComponent`: Date picker (previous/next day navigation) + Daily progress bar summary.
  - `MealSectionComponent`: Accordion or card for each meal type (Breakfast, Lunch, Dinner, Snack) with "+ Add Food" action.
  - `FoodLogItemComponent`: Row showing item name, grams, calculated calories, and swipe-to-delete action.
- **State Management**:
  - Optimistic updates or reactive refetch of `daily-summary` after adding or deleting entries.

---

## 5. Acceptance Criteria

- **Scenario 1: Adding a food entry scales macros proportionally**
  - **Given** a product with 100 kcal and 10g protein per 100g
  - **When** adding an entry of 200g
  - **Then** calculated calories should be 200 kcal and protein 20g.

- **Scenario 2: Daily summary aggregates totals across all meal types**
  - **Given** multiple logged items across Breakfast and Lunch
  - **When** querying `GET /api/v1/food-diary/daily-summary`
  - **Then** `totalCalories` equals the sum of calories for all meal items of that day.

