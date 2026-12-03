# Feature Spec: Frontend — Food Diary, Entry Editing, Meal Duplication & Calorie Limit Indicator (NTA-84, NTA-82)

## 1. Overview & User Story

- **Feature IDs**: `NTA-84` (Diary Dashboard & Calorie Limit), `NTA-82` (Edit Entry & Duplicate Meal)
- **Module**: Frontend — Food Diary (`frontend/src/app/food-diary/`)
- **Related Specs**:
  - [`04-food-diary-logging.md`](./04-food-diary-logging.md) (`NTA-58`)
  - [`05-calorie-limit-monitoring.md`](./05-calorie-limit-monitoring.md) (`NTA-59`)
  - [`10-food-diary-duplicate-meal.md`](./10-food-diary-duplicate-meal.md) (`NTA-30`)
  - [`12-food-diary-update-entry.md`](./12-food-diary-update-entry.md) (`NTA-12`)
- **Design Reference**: Figma `NutriFlow` (`Dashboard`, `Modal_AddMeal`)
- **User Story**:
  > Як користувач, я хочу бачити свій щоденник харчування за обрану дату, додавати, редагувати, дублювати та видаляти страви по прийомах їжі, бачити сумарні калорії та БЖВ, а також індикатор ліміту калорій, щоб контролювати щоденний раціон.

---

## 2. Business Rules & Logic

### 2.1 Client-Side Entry Cache (Missing `GET /entries` Workaround)

`FoodDiaryController` currently exposes `POST /entries`, `PUT /entries/{id}`, `DELETE /entries/{id}`, and `POST /meals/duplicate`, without a `GET /api/v1/food-diary/entries` endpoint.

To preserve logged entries across navigation and page reloads on the client:
1. `FoodDiaryService` maintains a reactive signal store (`entriesSignal`) persisted in `localStorage` under key `nutriflow.food-diary.<userId>` (where `<userId>` is `AuthService.currentUser()?.id ?? 'anon'`).
2. When the authenticated user changes (`syncWithCurrentUser()`), the store reloads entries for the active user key so data from different accounts never leaks across sessions.
3. Successful `POST /entries` adds the returned `FoodDiaryEntryResponseDto` to the store; `PUT /entries/{id}` replaces it; `POST /meals/duplicate` upserts returned entries; `DELETE /entries/{id}` removes it from the store (if the API returns `404 Not Found` for a stale local entry, the client removes the stale local entry cleanly).

### 2.2 Calorie Limit Status Thresholds

Consumed calories for the selected date and the user's daily target (`ProfileService.dailyCalorieTarget()`, defaulting to `2000` kcal) are evaluated statelessly via `POST /api/v1/nutrition-goals/calorie-limit/evaluate`:

| Status | Condition | Progress Bar Color | Ukrainian Pill Label |
|---|---|---|---|
| `Normal` | `< 80%` of daily limit | `#10B981` (Emerald) | `У межах норми` |
| `Warning` | `80% – 100%` of daily limit | `#F59E0B` (Amber) | `Наближення до ліміту` |
| `Exceeded` | `> 100%` of daily limit | `#EF4444` (Red) | `Ліміт перевищено` |

### 2.3 Proportional Nutrition Preview & Validation

In `DiaryEntryModal`:
- Product weight (`weightGrams`) must satisfy `weightGrams > 0` and `weightGrams <= 10000`.
- Product search (`300 ms` debounce) uses the same unified progressive search as the catalog (`NTA-96` / `NTA-97`): empty query loads local catalog (`GET /api/v1/products`); non-empty query loads local matches immediately and fetches external results (`GET /api/v1/products/search`) with automatic retry (`4` attempts) and `"Повторити спробу"` fallback, unless `"Тільки локальна БД"` is checked.
- If the selected external product has `id = 00000000-0000-0000-0000-000000000000`, `DiaryEntryModal` imports it via `POST /api/v1/products/import` before logging or updating the diary entry.
- Live macro preview scales per-100g product values using `Math.round((per100g * weightGrams) / 100 * 10) / 10`.
- Meal types appear in fixed order: `Breakfast` (`Сніданок`), `Lunch` (`Обід`), `Dinner` (`Вечеря`), `Snack` (`Перекус`).
- Macro balance `%` displays calorie contribution shares (`protein * 4`, `fat * 9`, `carbs * 4`).

### 2.4 Entry Editing (`NTA-82`)

1. Clicking `"Редагувати"` on any diary row opens `DiaryEntryModal` in `'edit'` mode with `{ mode: 'edit', date: entry.date, mealType: entry.mealType, entry }`.
2. The form pre-populates `weightGrams`, `mealType`, `date`, search query (`entry.productName`), and `selectedProduct`.
3. Until/unless the full `Product` is matched from search results or replaced by picking another product, a fallback per-100g `Product` is derived from `entry` (`entry.nutrient / entry.weightGrams * 100`) so live nutrition preview and editing weight/meal/date without re-searching remain valid.
4. Submitting calls `PUT /api/v1/food-diary/entries/{id}`. On `200 OK`, `FoodDiaryService.updateEntry` replaces the entry in `entriesSignal` so changes to `weightGrams`, `productId`, `mealType`, or `date` immediately update totals, meal grouping, and calorie limit status without a page reload.
5. `400` / `403` / `404` responses display `{ code, message }` inside the modal without closing it.

### 2.5 Meal Duplication (`NTA-82`)

1. Clicking `"Дублювати"` on a meal group header opens `DuplicateMealModal` (`app-duplicate-meal-modal`) with `{ sourceDate, sourceMealType }`.
2. Form defaults:
   - `sourceDate`: clicked date (editable `YYYY-MM-DD`).
   - `sourceMealType`: clicked `MealType`.
   - `targetDate`: today (local `YYYY-MM-DD`) when `sourceDate !== today`, otherwise tomorrow.
   - `targetMealType`: `'SAME'` (`"Той самий прийом їжі"`, serialized as `null`) or explicit `MealType`.
   - `navigateToTarget`: `true` (`"Перейти до цільової дати після дублювання"`).
3. Client-side cross-field validation mirrors `DuplicateMealDtoValidator`: rejects when `sourceDate === targetDate` AND `(targetMealType === 'SAME' ? sourceMealType : targetMealType) === sourceMealType` with `"Цільова дата та прийом їжі мають відрізнятися від вихідних"`.
4. Submitting calls `POST /api/v1/food-diary/meals/duplicate`. On `201 Created`, `FoodDiaryService.duplicateMeal` upserts the returned entries into the store, `FoodDiaryPage` displays a Ukrainian success toast (`"Скопійовано N записів"` / proper pluralization), optionally switches `selectedDate` to `targetDate`, and calorie limit re-evaluates automatically.
5. `400` and `404` (`FoodDiaryMealNotFound`) errors render inline inside the modal (`{ code, message }`) without closing it.

---

## 3. API Contract Consumed

| Purpose | Method & Route | Request Body / Query | Response |
|---|---|---|---|
| Create diary entry | `POST /api/v1/food-diary/entries` | `CreateFoodDiaryEntryDto` | `201 Created` (`FoodDiaryEntryResponseDto`) |
| Update diary entry (`NTA-82`) | `PUT /api/v1/food-diary/entries/{id}` | `UpdateFoodDiaryEntryDto` | `200 OK` (`FoodDiaryEntryResponseDto`) |
| Delete diary entry | `DELETE /api/v1/food-diary/entries/{id}` | — | `204 No Content` / `404 Not Found` |
| Duplicate meal (`NTA-82`) | `POST /api/v1/food-diary/meals/duplicate` | `DuplicateMealDto` | `201 Created` (`FoodDiaryEntryResponseDto[]`) |
| Evaluate calorie limit | `POST /api/v1/nutrition-goals/calorie-limit/evaluate` | `EvaluateCalorieLimitDto` | `200 OK` (`CalorieLimitStatusDto`) |
| Search products | `GET /api/v1/products` | `?searchTerm=<query>` | `200 OK` (`Product[]`) |
| Load user profile targets | `GET /api/v1/profile` | — | `200 OK` (`UserProfileDto`) |

---

## 4. Frontend Requirements (Angular v22)

1. **Models** (`food-diary.models.ts`):
   - `CreateFoodDiaryEntryDto`, `UpdateFoodDiaryEntryDto`, `DuplicateMealDto`, `FoodDiaryEntryResponseDto`, `EvaluateCalorieLimitDto`, `CalorieLimitStatusDto`.
2. **Service** (`FoodDiaryService` with `@Service()`):
   - Exposes readonly `entries` signal, `entriesForDate(date)`, `syncWithCurrentUser()`, `createEntry()`, `updateEntry()`, `deleteEntry()`, `duplicateMeal()`, `evaluateCalorieLimit()`, `replaceEntryInStore()`, `upsertEntriesInStore()`, `removeEntryLocally()`.
3. **`CalorieLimitCard` (`app-calorie-limit-card`)**:
   - Displays remaining calories or `+X ккал понад норму` when exceeded, dynamic status pill & progress bar, `Спожито: X ккал • Норма: Y ккал • Використано: Z%`, loading state, and inline error state.
4. **`DiaryEntryModal` (`app-diary-entry-modal`)**:
   - Opened via `MatDialog` supporting `mode: 'create' | 'edit'`.
   - Debounced (`300 ms`) product search with clear `×` button and emerald (`#10B981`) selected card styling matching Figma `Modal_AddMeal`.
   - Weight (`г`), meal type, date (`YYYY-MM-DD`) controls, live nutrition preview (with fallback per-100g computation in edit mode), inline validation, spinner during submit, and `{ code, message }` API error banner.
5. **`DuplicateMealModal` (`app-duplicate-meal-modal`)**:
   - Opened via `MatDialog` with `DuplicateMealModalData` (`{ sourceDate, sourceMealType }`).
   - Reactive non-nullable form (`sourceDate`, `sourceMealType`, `targetDate`, `targetMealType`, `navigateToTarget`) with cross-field same-slot validator, loading spinner on submit, and `{ code, message }` API error banner.
6. **`FoodDiaryPage` (`app-food-diary-page`)**:
   - Header with title `"Щоденник харчування"`, local `YYYY-MM-DD` date navigation (`<`, date input, `"Сьогодні"`, `>`), daily target badge + link to `/calculator`, and `"+ Додати прийом їжі"` button.
   - Dashboard summary row: `CalorieLimitCard` + 4 macro cards (`Білки`, `Жири`, `Вуглеводи`, `Баланс БЖВ %`).
   - Reactive calorie limit evaluation triggered on total calories or daily limit changes without signal loops.
   - Four meal group cards (`Breakfast`, `Lunch`, `Dinner`, `Snack`) with subtotals, `"Дублювати"` (`content_copy`) and `"+ Додати"` header actions, per-row `"Редагувати"` (`edit`) and delete actions with loading lock, `"Страви ще не додано"` empty meal state, and empty-day callout.

---

## 5. Acceptance Criteria (Given-When-Then)

1. **AC-1 (Initial Load & Profile Target)**: Given an authenticated user opens the Food Diary page, when it initializes, then `GET /api/v1/profile` is requested and the calorie limit card + macro summary render with the user's daily target (or `2000` kcal default).
2. **AC-2 (Add Entry & Live Recalculation)**: Given the user opens `"Додати страву до щоденника"`, searches and selects a product, enters weight `200` g, and submits, when `POST /api/v1/food-diary/entries` succeeds, then the entry appears under its meal group, daily totals update, `POST /api/v1/nutrition-goals/calorie-limit/evaluate` updates the indicator, and the entry persists across page reloads.
3. **AC-3 (Calorie Limit Status States)**: Given evaluated intake is `< 80%`, `80%–100%`, or `> 100%`, when `CalorieLimitCard` renders, then it shows `"У межах норми"` (`#10B981`), `"Наближення до ліміту"` (`#F59E0B`), or `"Ліміт перевищено"` (`#EF4444`) with `+X ккал понад норму`.
4. **AC-4 (Delete Entry)**: Given a logged entry row, when the user clicks Delete and `DELETE /api/v1/food-diary/entries/{id}` returns `204` (or `404` for stale cache), then the entry is removed from the store and calorie limit is re-evaluated.
5. **AC-5 (Validation & Errors)**: Given invalid weight (`<= 0` or `> 10000`) or missing product selection, when submitting the modal, then inline Ukrainian validation messages prevent submission; API errors show `{ code, message }` feedback.
6. **AC-6 (Edit Entry)**: Given an existing diary entry, when the user clicks `"Редагувати"`, changes weight, product, meal type, or date, and `PUT /api/v1/food-diary/entries/{id}` returns `200 OK`, then the entry updates (or moves to the new meal/date), totals and calorie limit recalculate without page reload, and a Ukrainian success toast is shown.
7. **AC-7 (Duplicate Meal)**: Given a user clicks `"Дублювати"` on a meal group, picks a valid target date/meal type, and submits, when `POST /api/v1/food-diary/meals/duplicate` returns `201 Created`, then the duplicated entries are stored, a toast `"Скопійовано N ..."` is shown, and if `navigateToTarget` is checked, `selectedDate` switches to `targetDate` with updated totals and calorie limit status.
8. **AC-8 (Duplicate Validation & 404 Handling)**: Given the user selects the same `targetDate` and effective `targetMealType` as the source, inline validation prevents submission; if the backend returns `404 FoodDiaryMealNotFound` or `400`, the modal stays open and renders `{ code, message }`.
