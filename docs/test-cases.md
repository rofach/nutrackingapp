# Тест-кейси та аналіз граничних значень (NutritionTrackingApp)

## Огляд охоплених історій Jira

| Ключ | Назва історії | Стек / Шар | Особливість у лабі |
| :--- | :--- | :--- | :--- |
| **NTA-56** | `[API] Розрахунок добової норми калорій та БЖВ за формулою Міффліна-Сан Жеора` *(+ фікс `NTA-76`)* | Backend (`Application`, `Api`) | **Реалізовано** (`NutritionGoalService`, `CalculateNutritionGoalDtoValidator`), параметризовані тести (`[Theory]` / `[InlineData]`) |
| **NTA-57** | `[API] Каталог продуктів: валідація, пошук та отримання за ID` | Backend (`Application`, `Infrastructure`, `Api`) | **Реалізовано** (`ProductService`, `CreateProductDtoValidator`), unit-тести з моками (`Moq`) |
| **NTA-58** | `[API] Логування прийомів їжі у щоденник харчування` | Backend (`Application`, `Infrastructure`, `Api`) | **Реалізовано** (`FoodDiaryService`, `CreateFoodDiaryEntryDtoValidator`), масштабування БЖВ, перевірка викликів репозиторію (`Moq`) |
| **NTA-59** | `[API] Контроль перевищення добового ліміту калорій (TDD)` | Backend (`Application`, `Api`) | **Реалізовано за TDD** (`CalorieLimitMonitor`, `EvaluateCalorieLimitDtoValidator`, 2 цикли Red → Green → Refactor) |
| **NTA-60** | `[Front] Відображення каталогу продуктів із живим пошуком` | Frontend (`Angular`) | Стани UI (пошук, порожній стан, помилка API) |
| **NTA-78** | `[Test] Інтеграційні тести репозиторіїв та наскрізний сценарій БД` | Backend (`Application`, `Infrastructure`) | **Реалізовано** (`RepositoryIntegrationTests`, `FoodDiaryEndToEndIntegrationTests`, ізольована InMemory БД) |

---

## 1. Класи еквівалентності та граничні значення

### 1.1. Параметр `Age` (Вік користувача, `NTA-56`)

| Клас еквівалентності | Діапазон | Статус | Граничні значення для тестування | Очікувана поведінка |
| :--- | :--- | :--- | :--- | :--- |
| Від'ємний / нульовий / замалий вік | `<= 9` | Невалідний | `-1`, `0`, `9` | `400 Bad Request` (`Error.Validation`, `InvalidAge`) |
| Допустимий вік користувача | `10..120` | Валідний | `10`, `25`, `120` | `200 OK`, коректний розрахунок BMR/TDEE/БЖВ |
| Надто великий вік | `>= 121` | Невалідний | `121`, `150` | `400 Bad Request` (`Error.Validation`, `InvalidAge`) |

### 1.2. Параметр `WeightGrams` (Маса порції в грамах, `NTA-58`)

| Клас еквівалентності | Діапазон | Статус | Граничні значення для тестування | Очікувана поведінка |
| :--- | :--- | :--- | :--- | :--- |
| Нульова або від'ємна порція | `<= 0` | Невалідний | `-10`, `0` | `400 Bad Request` (`Error.Validation`, `WeightGrams`) |
| Валідна порція | `(0..10000]` | Валідний | `0.1`, `100`, `200`, `10000.0` | `201 Created`, пропорційне масштабування калорій і БЖВ |
| Надмірно велика порція | `> 10000.0` | Невалідний | `10000.1`, `15000` | `400 Bad Request` (`Error.Validation`, `WeightGrams`) |

### 1.3. Параметри `ConsumedCalories` і `DailyLimitCalories` (`NTA-59` — TDD)
Логіка статусів (при `limit > 0` та `consumed >= 0`):
- **`Normal`**: `0 <= consumed < 0.8 * limit` (строго менше `80%` ліміту)
- **`Warning`**: `0.8 * limit <= consumed <= limit` (від `80%` до `100%` включно)
- **`Exceeded`**: `consumed > limit` (понад `100%` ліміту)

*(Для прикладу граничних значень взято `DailyLimitCalories = 2000`, де `80% = 1600`, `100% = 2000`)*

| Клас еквівалентності | Умова / Діапазон | Статус | Граничні значення (`limit = 2000`) | Очікуваний статус / результат |
| :--- | :--- | :--- | :--- | :--- |
| Некоректний ліміт | `limit <= 0` | Невалідний | `limit = 0`, `limit = -100`, `limit = -500` | `Error.Validation` (`400 Bad Request`, `InvalidDailyLimit`) |
| Від'ємні спожиті калорії | `consumed < 0` | Невалідний | `consumed = -0.1`, `consumed = -1` | `Error.Validation` (`400 Bad Request`, `InvalidConsumedCalories`) |
| Безпечне споживання | `0 <= consumed < 0.8 * limit` | Валідний (`Normal`) | `0`, `1500`, `1599`, `1599.9` | Статус `Normal`, `ExceededByCalories = 0` |
| Попереджувальна зона | `0.8 * limit <= consumed <= limit` | Валідний (`Warning`) | `1600`, `1850`, `2000` | Статус `Warning`, `ExceededByCalories = 0` |
| Перевищення ліміту | `consumed > limit` | Валідний (`Exceeded`) | `2000.1`, `2001`, `3200` | Статус `Exceeded`, розрахунок `ExceededByCalories` |

---

## 2. Таблиця тест-кейсів

| ID | Історія Jira | Передумова / Вхідні дані | Дія | Очікуваний результат | Тип |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **TC-01** | NTA-56 | Чоловік, `Age = 25`, `WeightKg = 80`, `HeightCm = 180`, `ActivityLevel = Sedentary` (`1.2`), `Goal = WeightLoss` | Викликати `POST /api/v1/nutrition-goals/calculate` | `200 OK`; `Bmr = 1805.0`, `Tdee = 2166.0`, `TargetCalories = 1666.0`, `ProteinGrams = 160.0` | Позитивний |
| **TC-02** | NTA-56 | Жінка, `Age = 30`, `WeightKg = 60`, `HeightCm = 165`, `ActivityLevel = ModeratelyActive` (`1.55`), `Goal = Maintenance` | Викликати `POST /api/v1/nutrition-goals/calculate` | `200 OK`; `Bmr = 1320.25`, `Tdee = 2046.4`, `TargetCalories = 2046.4`, `ProteinGrams = 120.0` | Позитивний |
| **TC-03** | NTA-56 | Параметри користувача, що дають `Tdee < 1700`, `Goal = WeightLoss` (`Tdee - 500 < 1200`) | Викликати `POST /api/v1/nutrition-goals/calculate` | Застосовується безпечний мінімум: `TargetCalories = 1200.0` | Граничний |
| **TC-04** | NTA-56 | Валідні дані, `Age = 10` (нижня межа) та окремо `Age = 120` (верхня межа) | Викликати `POST /api/v1/nutrition-goals/calculate` для обох меж | `200 OK` для `Age = 10` та `Age = 120`, розрахунок виконується без помилок | Граничний |
| **TC-05** | NTA-56 | Невалідні параметри: `Age = 9` або `121`, `WeightKg = 0` або `400.1`, `HeightCm = 49` або `260.1` | Викликати `POST /api/v1/nutrition-goals/calculate` | `400 Bad Request`; `Result.IsFailure == true`, тип помилки `ErrorType.Validation` | Негативний |
| **TC-06** | NTA-57 | У БД є продукти `"Куряче філе"` та `"Гречка"` | Викликати `GET /api/v1/products?searchTerm=кур` | `200 OK`; у списку повертається `"Куряче філе"` (регістронезалежний пошук за підрядком) | Позитивний |
| **TC-07** | NTA-57 | Валідний `CreateProductDto`: `Name = "Сир кисломолочний 5%"`, `Calories = 121`, `ProteinGrams = 17`, `FatGrams = 5`, `CarbsGrams = 1.8` | Викликати `POST /api/v1/products` | `201 Created`; продукт збережено з новим `Id`, викликано `AddAsync` один раз | Позитивний |
| **TC-08** | NTA-57 | Гранична назва: `Name` довжиною рівно `200` символів, макроси `>= 0` (наприклад, `0`) | Викликати `POST /api/v1/products` | `201 Created`; валідація проходить успішно для `Length == 200` та `0` значень нутрієнтів | Граничний |
| **TC-09** | NTA-57 | Порожня або надто довга назва: `Name = ""` (або `201` символ) | Викликати `POST /api/v1/products` | `400 Bad Request`; `code = "Name"`, повідомлення `"Product name is required."` або `"Product name cannot exceed 200 characters."` | Негативний |
| **TC-10** | NTA-57 | Від'ємні калорії або нутрієнти: `Calories = -10` (або `ProteinGrams = -1` / `FatGrams = -1` / `CarbsGrams = -1`) | Викликати `POST /api/v1/products` | `400 Bad Request`; `code = "Calories"` (`"Calories cannot be negative."`) або відповідна властивість макросу | Негативний |
| **TC-11** | NTA-57 | У БД відсутній продукт із переданим `Guid` | Викликати `GET /api/v1/products/{unknownId}` | `404 Not Found`; `code = "ProductNotFound"` | Негативний |
| **TC-12** | NTA-58 | Продукт у БД (`165 ккал`, `31 г білка`, `3.6 г жиру`, `0 г вуглеводів` на `100 г`), порція `WeightGrams = 200` | Викликати `POST /api/v1/food-diary/entries` | `201 Created`; розраховано `Calories = 330.0`, `ProteinGrams = 62.0`, `FatGrams = 7.2`, `CarbsGrams = 0.0`; у моку `AddAsync` викликано `Times.Once` | Позитивний |
| **TC-13** | NTA-58 | Граничні валідні порції: `WeightGrams = 0.1` та `WeightGrams = 10000.0` | Викликати `POST /api/v1/food-diary/entries` | `201 Created`; макроси масштабуються пропорційно та округлюються до 1 знаку (`Math.Round(val, 1)`) | Граничний |
| **TC-14** | NTA-58 | Невалідна маса порції (`WeightGrams = 0`, `-10` або `10000.1`) або неіснуючий `ProductId` | Викликати `POST /api/v1/food-diary/entries` | `400 Bad Request` (`code = "WeightGrams"`) або `404 Not Found` (`code = "ProductNotFound"`); `AddAsync` не викликається | Негативний |
| **TC-15** | NTA-58 | Існуючий запис щоденника `id` та окремо неіснуючий `unknownId` | Викликати `DELETE /api/v1/food-diary/entries/{id}` | Для існуючого запису — `204 No Content` (`DeleteAsync` викликано `Times.Once`); для неіснуючого — `404 Not Found` (`code = "FoodDiaryEntryNotFound"`) | Позитивний / Негативний |
| **TC-16** | NTA-59 | `DailyLimitCalories = 2000`, `ConsumedCalories = 1500` (`75%`) та `1599` / `1599.9` (перед межею `80%`) | Викликати `POST /api/v1/nutrition-goals/calorie-limit/evaluate` | `200 OK`; `Result.Success` зі статусом `Normal`, `ExceededByCalories = 0` | Граничний |
| **TC-17** | NTA-59 | `DailyLimitCalories = 2000`, `ConsumedCalories = 1600` (`80.0%`) та окремо `ConsumedCalories = 2000` (`100.0%`) | Викликати `POST /api/v1/nutrition-goals/calorie-limit/evaluate` | `200 OK`; в обох граничних випадках статус `Warning`, `ExceededByCalories = 0` (`PercentageUsed = 80.0` на межі 80%) | Граничний |
| **TC-18** | NTA-59 | `DailyLimitCalories = 2000`, `ConsumedCalories = 2000.1` (`> 100%`) та `2001` (`100.05%`) | Викликати `POST /api/v1/nutrition-goals/calorie-limit/evaluate` | `200 OK`; статус `Exceeded` з величиною перевищення `0.1` та `1.0` ккал відповідно | Граничний |
| **TC-19** | NTA-59 | `DailyLimitCalories = 0`, `-100`, `-500` (`<= 0`) або `ConsumedCalories = -0.1`, `-1` (`< 0`) | Викликати `POST /api/v1/nutrition-goals/calorie-limit/evaluate` | `400 Bad Request`; `Result.IsFailure == true`, `Error.Validation`; для `limit <= 0` — `InvalidDailyLimit` (`"Ліміт повинен бути більше нуля"`) | Негативний |
| **TC-20** | NTA-60 | Відкрита сторінка каталогу продуктів в Angular; користувач вводить `"неіснуючий_продукт"` у поле пошуку | Зачекати `300 ms` debounce після введення запиту | Виконано 1 HTTP-запит `GET /api/v1/products?searchTerm=...`; на UI відображається стан порожнього результату (без крашу компонента) | Негативний / UI |
| **TC-21** | NTA-78 | Ізольована EF Core In-Memory БД (`Guid.NewGuid().ToString()`); новий `Product` (`"Куряче філе"`, `165 ккал`) | Викликати `ProductRepository.AddAsync` та прочитати з `NutritionDbContext` через `AsNoTracking()` | Запис фізично збережено в БД із усіма полями калорій та БЖВ (`AddAsync_PersistsProductAndCanBeReadFromDatabase`) | Інтеграційний |
| **TC-22** | NTA-78 | У БД збережено продукт `"Сир кисломолочний 5%"` (`121 ккал`, `5 г жиру`) | Змінити поля на `"Сир кисломолочний 9%"` (`157 ккал`, `9 г жиру`) і викликати `ProductRepository.UpdateAsync` | Оновлені дані та мітка часу `UpdatedAt` збережені в БД (`UpdateAsync_ModifiesProductFieldsAndPersistsChangesInDatabase`) | Інтеграційний |
| **TC-23** | NTA-78 | У БД збережено запис щоденника `FoodDiaryEntry` (`"Вівсянка"`, `100 г`) | Викликати `FoodDiaryRepository.DeleteAsync` та перевірити наявність у `NutritionDbContext` | Запис видалено з БД, повторний запит повертає `null` (`DeleteAsync_RemovesEntitySoItIsNoLongerInDatabase`) | Інтеграційний |
| **TC-24** | NTA-78 | У БД є декілька продуктів та записів щоденника за різні дати й прийоми їжі | Викликати `ProductRepository.GetAllAsync("ЯБЛУК")` та `FoodDiaryRepository.GetByDateRangeAsync(from, to)` | Регістронезалежна фільтрація та алфавітне сортування продуктів; вибірка записів за період із сортуванням за `Date` та `MealType` (`GetAllAsync_WithSearchTerm_...`, `GetByDateRangeAsync_...`) | Інтеграційний |
| **TC-25** | NTA-78 | Реальні `ProductService`, `FoodDiaryService`, валідатори `FluentValidation`, репозиторії та In-Memory `NutritionDbContext` (без моків) | Створити продукт (`165 ккал / 100 г`) → залогувати прийом їжі (`200 г`) → перевірити запис у БД → видалити запис через сервіс → перевірити БД | Пропорційно розраховано й збережено в БД `330.0 ккал`, `62.0 г білка`, `7.2 г жиру`, `0.0 г вуглеводів`; після видалення запис відсутній у БД (`FullScenario_CreateProduct_LogMeal_VerifyScaledNutrientsInDb_DeleteEntry_VerifyRemovedFromDb`) | Наскрізний (E2E Integration) |

---

## 3. Матриця простежуваності (для звіту до Завдання 7)

| Історія Jira | Тест-кейси | Тестові файли (`tests/NutritionTrackingApp.Tests/`) | Тип тестів | Статус реалізації |
| :--- | :--- | :--- | :--- | :--- |
| **NTA-56** *(+ NTA-76)* | `TC-01` – `TC-05` | `NutritionGoalServiceTests.cs`, `CalculateNutritionGoalDtoValidatorTests.cs` | Unit + Parametrized (`[Theory]`) | Реалізовано |
| **NTA-57** | `TC-06` – `TC-11` | `Products/ProductServiceTests.cs`, `Products/ProductsControllerTests.cs` | Unit (`Moq`) | Реалізовано |
| **NTA-58** | `TC-12` – `TC-15` | `FoodDiary/FoodDiaryServiceTests.cs`, `FoodDiary/FoodDiaryControllerTests.cs`, `FoodDiary/CreateFoodDiaryEntryDtoValidatorTests.cs` | Unit (`Moq`) | Реалізовано |
| **NTA-59** | `TC-16` – `TC-19` | `NutritionGoals/CalorieLimitMonitorTests.cs` | TDD (Unit + Boundary) | Реалізовано (TDD — 2 цикли Red → Green → Refactor, 23 тести) |
| **NTA-60** | `TC-20` | `*.spec.ts` (Angular Jasmine/Karma або Jest) | Frontend Component Test | Заплановано |
| **NTA-78** *(NTA-57, NTA-58)* | `TC-21` – `TC-25` | `Integration/RepositoryIntegrationTests.cs` (`AddAsync_PersistsProductAndCanBeReadFromDatabase`, `UpdateAsync_ModifiesProductFieldsAndPersistsChangesInDatabase`, `DeleteAsync_RemovesEntitySoItIsNoLongerInDatabase`, `GetAllAsync_WithSearchTerm_FiltersCaseInsensitivelyAndSortsAlphabetically`, `GetByDateRangeAsync_FiltersEntriesByPeriodAndSortsByDateThenMealType`), `Integration/FoodDiaryEndToEndIntegrationTests.cs` (`FullScenario_CreateProduct_LogMeal_VerifyScaledNutrientsInDb_DeleteEntry_VerifyRemovedFromDb`) | Integration + End-to-End (EF Core InMemory, без моків) | Реалізовано |
