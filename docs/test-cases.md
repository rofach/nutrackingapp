# Тест-кейси та аналіз граничних значень (NutritionTrackingApp)

Документ підготовлено в межах проєкту **NutritionTrackingApp** відповідно до архітектури Clean/Onion (`.NET 10`, `FluentValidation`, `Result Pattern`) та вимог лабораторної роботи з автоматизованого тестування (Завдання 1).

## Огляд охоплених історій Jira

| Ключ | Назва історії | Стек / Шар | Особливість у лабі |
| :--- | :--- | :--- | :--- |
| **NUT-1** | `[API] Розрахунок добової норми калорій та БЖВ за формулою Міффліна-Сан Жеора` | Backend (`Application`, `Api`) | Параметризовані тести (`[Theory]` / `[InlineData]`), валідація |
| **NUT-2** | `[API] Каталог продуктів: валідація, пошук та отримання за ID` | Backend (`Application`, `Infrastructure`, `Api`) | **Уже частково реалізовано** (`ProductService`, `CreateProductDtoValidator`), моки + інтеграційні тести |
| **NUT-3** | `[API] Логування прийомів їжі у щоденник харчування` | Backend (`Application`, `Infrastructure`, `Api`) | Масштабування БЖВ, перевірка викликів репозиторію (`Moq`), інтеграційний сценарій БД |
| **NUT-4** | `[API] Контроль перевищення добового ліміту калорій` | Backend (`Application`, `Api`) | **Історія для TDD** (Red → Green → Refactor) |
| **NUT-5** | `[Front] Відображення каталогу продуктів із живим пошуком` | Frontend (`Angular`) | Стани UI (пошук, порожній стан, помилка API) |

---

## 1. Класи еквівалентності та граничні значення

### 1.1. Параметр `Age` (Вік користувача, `NUT-1`)
Допустимий діапазон згідно з бізнес-правилами: **`10..120`** років (ціле число).

| Клас еквівалентності | Діапазон | Статус | Граничні значення для тестування | Очікувана поведінка |
| :--- | :--- | :--- | :--- | :--- |
| Від'ємний / нульовий / замалий вік | `<= 9` | Невалідний | `-1`, `0`, `9` | `400 Bad Request` (`Error.Validation`) |
| Допустимий вік користувача | `10..120` | Валідний | `10`, `25`, `120` | `200 OK`, коректний розрахунок BMR/TDEE/БЖВ |
| Надто великий вік | `>= 121` | Невалідний | `121`, `150` | `400 Bad Request` (`Error.Validation`) |

### 1.2. Параметр `GramsConsumed` (Маса порції в грамах, `NUT-3`)
Допустимий діапазон: **`0.1..5000.0`** грамів (`> 0` та не перевищує розумну верхню межу `5000 г`).

| Клас еквівалентності | Діапазон | Статус | Граничні значення для тестування | Очікувана поведінка |
| :--- | :--- | :--- | :--- | :--- |
| Нульова або від'ємна порція | `<= 0` | Невалідний | `-10`, `0`, `0.05` (якщо мін. крок `0.1`) | `400 Bad Request` (`Error.Validation`) |
| Валідна порція | `0.1..5000.0` | Валідний | `0.1`, `100`, `200`, `5000.0` | `201 Created`, пропорційне масштабування калорій і БЖВ |
| Надмірно велика порція | `> 5000.0` | Невалідний | `5000.1`, `10000` | `400 Bad Request` (`Error.Validation`) |

### 1.3. Параметри `ConsumedCalories` і `DailyLimitCalories` (`NUT-4` — TDD)
Логіка статусів (при `limit > 0` та `consumed >= 0`):
- **`Normal`**: `0 <= consumed < 0.8 * limit` (строго менше `80%` ліміту)
- **`Warning`**: `0.8 * limit <= consumed <= limit` (від `80%` до `100%` включно)
- **`Exceeded`**: `consumed > limit` (понад `100%` ліміту)

*(Для прикладу граничних значень взято `DailyLimitCalories = 2000`, де `80% = 1600`, `100% = 2000`)*

| Клас еквівалентності | Умова / Діапазон | Статус | Граничні значення (`limit = 2000`) | Очікуваний статус / результат |
| :--- | :--- | :--- | :--- | :--- |
| Некоректний ліміт | `limit <= 0` | Невалідний | `limit = 0`, `limit = -500` | `Error.Validation` (`400 Bad Request`) |
| Від'ємні спожиті калорії | `consumed < 0` | Невалідний | `consumed = -1` | `Error.Validation` (`400 Bad Request`) |
| Безпечне споживання | `0 <= consumed < 0.8 * limit` | Валідний (`Normal`) | `0`, `1599`, `1599.9` | Статус `Normal`, сповіщення не надсилається |
| Попереджувальна зона | `0.8 * limit <= consumed <= limit` | Валідний (`Warning`) | `1600`, `1850`, `2000` | Статус `Warning`, тригериться попередження (одноразово) |
| Перевищення ліміту | `consumed > limit` | Валідний (`Exceeded`) | `2000.1`, `2001`, `3200` | Статус `Exceeded` |

---

## 2. Таблиця тест-кейсів

> Примітка: тест-кейси для **NUT-2** узгоджені з фактичною реалізацією [`CreateProductDtoValidator.cs`](../src/NutritionTrackingApp.Application/DTOs/Products/CreateProductDtoValidator.cs) та [`ProductService.cs`](../src/NutritionTrackingApp.Application/Services/Products/ProductService.cs), де при помилці валідації повертається `Error.Validation(firstError.PropertyName, firstError.ErrorMessage)` (`400 Bad Request`), а при відсутності продукту — `Error.NotFound("ProductNotFound", ...)` (`404 Not Found`).

| ID | Історія Jira | Передумова / Вхідні дані | Дія | Очікуваний результат | Тип |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **TC-01** | NUT-1 | Чоловік, `Age = 25`, `WeightKg = 80`, `HeightCm = 180`, `ActivityLevel = Sedentary` (`1.2`), `Goal = WeightLoss` | Викликати `POST /api/v1/nutrition-goals/calculate` | `200 OK`; `BMR = 1805`, `TDEE = 2166`, `TargetCalories = 1666`, `ProteinGrams = 160` | Позитивний |
| **TC-02** | NUT-1 | Жінка, `Age = 30`, `WeightKg = 60`, `HeightCm = 165`, `ActivityLevel = ModeratelyActive` (`1.55`), `Goal = Maintenance` | Викликати `POST /api/v1/nutrition-goals/calculate` | `200 OK`; `BMR = 1320.25` (`1320`), `TDEE = 2046.39` (`2046`), `TargetCalories ≈ 2046`, `ProteinGrams = 120` | Позитивний |
| **TC-03** | NUT-1 | Параметри користувача, що дають `TDEE = 1400`, `Goal = WeightLoss` (`TDEE - 500 = 900 < 1200`) | Викликати сервіс розрахунку добової норми | Застосовується безпечний мінімум: `TargetCalories = 1200` (а не `900`) | Граничний |
| **TC-04** | NUT-1 | Валідні дані, `Age = 10` (нижня межа) та окремо `Age = 120` (верхня межа) | Викликати `POST /api/v1/nutrition-goals/calculate` для обох меж | `200 OK` для `Age = 10` та `Age = 120`, розрахунок виконується без помилок | Граничний |
| **TC-05** | NUT-1 | Невалідні параметри: `Age = 9` або `Age = 121` або `WeightKg = 0` або `HeightCm = 49` | Викликати `POST /api/v1/nutrition-goals/calculate` | `400 Bad Request`; `Result.IsFailure == true`, тип помилки `ErrorType.Validation` | Негативний |
| **TC-06** | NUT-2 | У БД є продукти `"Куряче філе"` та `"Гречка"` | Викликати `GET /api/v1/products?searchTerm=кур` | `200 OK`; у списку повертається `"Куряче філе"` (регістронезалежний пошук за підрядком) | Позитивний |
| **TC-07** | NUT-2 | Валідний `CreateProductDto`: `Name = "Сир кисломолочний 5%"`, `Calories = 121`, `ProteinGrams = 17`, `FatGrams = 5`, `CarbsGrams = 1.8` | Викликати `POST /api/v1/products` | `201 Created`; продукт збережено з новим `Id`, викликано `AddAsync` один раз | Позитивний |
| **TC-08** | NUT-2 | Гранична назва: `Name` довжиною рівно `200` символів, макроси `>= 0` (наприклад, `0`) | Викликати `POST /api/v1/products` | `201 Created`; валідація проходить успішно для `Length == 200` та `0` значень нутрієнтів | Граничний |
| **TC-09** | NUT-2 | Порожня або надто довга назва: `Name = ""` (або `201` символ) | Викликати `POST /api/v1/products` | `400 Bad Request`; `code = "Name"`, повідомлення `"Product name is required."` або `"Product name cannot exceed 200 characters."` | Негативний |
| **TC-10** | NUT-2 | Від'ємні калорії або нутрієнти: `Calories = -10` (або `ProteinGrams = -1` / `FatGrams = -1` / `CarbsGrams = -1`) | Викликати `POST /api/v1/products` | `400 Bad Request`; `code = "Calories"` (`"Calories cannot be negative."`) або відповідна властивість макросу | Негативний |
| **TC-11** | NUT-2 | У БД відсутній продукт із переданим `Guid` | Викликати `GET /api/v1/products/{unknownId}` | `404 Not Found`; `code = "ProductNotFound"` | Негативний |
| **TC-12** | NUT-3 | Продукт у БД (`165 ккал`, `31 г білка`, `3.6 г жиру`, `0 г вуглеводів` на `100 г`), порція `GramsConsumed = 200` | Викликати `POST /api/v1/food-diary/entries` | `201 Created`; розраховано `Calories = 330`, `Protein = 62`, `Fat = 7.2`, `Carbs = 0`; у моку `AddAsync` викликано `Times.Once` | Позитивний |
| **TC-13** | NUT-3 | Граничні валідні порції: `GramsConsumed = 0.1` та `GramsConsumed = 5000.0` | Викликати `POST /api/v1/food-diary/entries` | `201 Created`; макроси масштабуються пропорційно без переповнення або втрати точності | Граничний |
| **TC-14** | NUT-3 | Невалідна маса порції (`GramsConsumed = 0`, `-50` або `5000.1`) або неіснуючий `ProductId` | Викликати `POST /api/v1/food-diary/entries` | `400 Bad Request` для невалідної маси або `404 Not Found` для відсутнього продукту; запис у БД не створюється | Негативний |
| **TC-15** | NUT-3 | Запис щоденника створено через `POST /api/v1/food-diary/entries` у In-Memory EF Core БД | Перевірити стан через `GET` за дату та видалити через `DELETE /api/v1/food-diary/entries/{id}` | Після `POST` запис присутній у щоденнику з коректною сумою калорій; після `DELETE` повертається `204 No Content` і запис видалено з БД | Позитивний |
| **TC-16** | NUT-4 | `DailyLimitCalories = 2000`, `ConsumedCalories = 1599` (`79.95%` від ліміту — перед самою межею `80%`) | Викликати оцінку статусу денного ліміту | Повертається `Result.Success` зі статусом `Normal`, сповіщення про наближення до ліміту не формується | Граничний |
| **TC-17** | NUT-4 | `DailyLimitCalories = 2000`, `ConsumedCalories = 1600` (`80.0%`) та окремо `ConsumedCalories = 2000` (`100.0%`) | Викликати оцінку статусу денного ліміту | В обох граничних випадках статус `Warning`; тригер попередження спрацьовує (не більше 1 разу за день) | Граничний |
| **TC-18** | NUT-4 | `DailyLimitCalories = 2000`, `ConsumedCalories = 2001` (`100.05%`) | Викликати оцінку статусу денного ліміту | Повертається статус `Exceeded` з величиною перевищення `1` ккал | Граничний |
| **TC-19** | NUT-4 | `DailyLimitCalories = 0` або `-100`, або `ConsumedCalories = -1` | Викликати оцінку статусу денного ліміту | `Result.IsFailure == true`, `Error.Validation` (`400 Bad Request`), бо ліміт має бути `> 0`, а спожите `>= 0` | Негативний |
| **TC-20** | NUT-5 | Відкрита сторінка каталогу продуктів в Angular; користувач вводить `"неіснуючий_продукт"` у поле пошуку | Зачекати `300 ms` debounce після введення запиту | Виконано 1 HTTP-запит `GET /api/v1/products?searchTerm=...`; на UI відображається стан порожнього результату (без крашу компонента) | Негативний / UI |

---

## 3. Матриця простежуваності (для звіту до Завдання 7)

| Історія Jira | Тест-кейси | Заплановані тестові файли (`tests/NutritionTrackingApp.Tests/`) | Тип тестів | Статус реалізації |
| :--- | :--- | :--- | :--- | :--- |
| **NUT-1** | `TC-01` – `TC-05` | `NutritionGoals/NutritionGoalServiceTests.cs`, `NutritionGoals/CalculateGoalDtoValidatorTests.cs` | Unit + Parametrized (`[Theory]`) | Заплановано |
| **NUT-2** | `TC-06` – `TC-11` | `Products/ProductServiceTests.cs`, `Products/ProductsControllerIntegrationTests.cs` | Unit (`Moq`) + Integration | Частково (Unit існує) |
| **NUT-3** | `TC-12` – `TC-15` | `FoodDiary/FoodDiaryServiceTests.cs`, `FoodDiary/FoodDiaryIntegrationTests.cs` | Unit (`Moq`) + Integration (InMemory) | Заплановано |
| **NUT-4** | `TC-16` – `TC-19` | `NutritionGoals/CalorieLimitMonitorTests.cs` | TDD (Unit + Boundary) | Заплановано (TDD) |
| **NUT-5** | `TC-20` | `*.spec.ts` (Angular Jasmine/Karma або Jest) | Frontend Component Test | Заплановано |

