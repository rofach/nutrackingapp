# Feature: Frontend — Nutrition Goals & Onboarding Calculator (NTA-80)

## 1. Overview & User Story
- **Feature ID**: `NTA-80`
- **Module**: Frontend — Nutrition Goals (`frontend/`)
- **Design Reference**: Figma `NutriFlow` (`Onboarding`)
- **User Story**:
  > Як користувач, я хочу вказати свою стать, антропометричні показники, рівень фізичної активності та фітнес-мету, щоб розрахувати індивідуальну добову норму калорій і БЖВ та зберегти її в профілі (або пропустити налаштування й користуватися базовою нормою 2000 ккал/день).

---

## 2. Business Rules & Logic

1. **Pre-fill from Existing Profile**:
   - На ініціалізації сторінка завантажує поточний профіль через `GET /api/v1/profile` (`ProfileService.loadProfile()`).
   - Якщо помилка завантаження профілю виникає (наприклад, профіль іще не заповнений), вона ігнорується без блокування форми.
   - Якщо у профілі вже задані `gender`, `age`, `weightKg`, `heightCm`, `activityLevel`, `goal`, форма автоматично заповнюється цими значеннями (якщо користувач ще не редагував форму).

2. **Client-Side Validation Rules** (синхронізовано з `specs/02-nutrition-goals-calculation.md`):
   - `gender`: обов’язкове значення `'Male' | 'Female'`.
   - `weightKg`: обов’язкове число, `> 0` та `<= 400`.
   - `heightCm`: обов’язкове число, `>= 50` та `<= 260`.
   - `age`: обов’язкове ціле число, `>= 10` та `<= 120`.
   - `activityLevel`: обов’язкове значення (`Sedentary | LightlyActive | ModeratelyActive | VeryActive | ExtraActive`).
   - `goal`: обов’язкове значення (`WeightLoss | Maintenance | WeightGain`).

3. **Calculation Flow**:
   - Форма викликає `POST /api/v1/nutrition-goals/calculate` (stateless розрахунок BMR, TDEE, `targetCalories`, `proteinGrams`, `fatGrams`, `carbsGrams`).
   - У картці результатів відображаються добова ціль калорій, BMR, TDEE та розбивка макронутрієнтів (грами та `%` від цільової калорійності: білки 4 ккал/г, жири 9 ккал/г, вуглеводи 4 ккал/г).

4. **Save to Profile Flow**:
   - Натискання `"Зберегти норму в профіль і перейти до щоденника"` викликає `PUT /api/v1/profile` (`ProfileService.updateProfile(...)`) зі збереженням наявних `displayName` та `dietaryRestrictions`.
   - **Edge Case (`weightKg < 20`)**: `CalculateNutritionGoalDtoValidator` допускає `weightKg > 0`, тоді як `UpdateUserProfileDtoValidator` вимагає `weightKg >= 20`. Якщо `weightKg < 20`, клієнт показує інформаційне повідомлення через `NotificationService.showInfo(...)` та переходить на `/diary` без неуспішного `PUT`.

5. **Skip Onboarding Flow**:
   - Кнопка `"Пропустити налаштування"` не надсилає `PUT /api/v1/profile`, показує інформаційне сповіщення `"Використано базову норму 2000 ккал/день. Ви можете розрахувати персональну норму пізніше."` та перенаправляє користувача на `/diary`.

---

## 3. API Contract Consumed

### 3.1 `POST /api/v1/nutrition-goals/calculate` (`Authorize`)
- **Request Body**:
```json
{
  "gender": "Male",
  "age": 25,
  "weightKg": 80,
  "heightCm": 180,
  "activityLevel": "ModeratelyActive",
  "goal": "Maintenance"
}
```
- **Response (`200 OK`)**:
```json
{
  "bmr": 1805.0,
  "tdee": 2797.8,
  "targetCalories": 2797.8,
  "proteinGrams": 160.0,
  "fatGrams": 77.7,
  "carbsGrams": 364.6
}
```
- **Error Responses**: `400 Bad Request` (`{ "code": "...", "message": "..." }`), `401 Unauthorized`.

### 3.2 `GET /api/v1/profile` (`Authorize`)
- **Response (`200 OK`)**: `UserProfileDto` (антропометрія, `displayName`, `dietaryRestrictions`, поточні норми).
- **Error Responses**: `401 Unauthorized`, `404 Not Found`.

### 3.3 `PUT /api/v1/profile` (`Authorize`)
- **Request Body**: `UpdateUserProfileDto` (`displayName`, `age`, `gender`, `heightCm`, `weightKg`, `activityLevel`, `goal`, `dietaryRestrictions`).
- **Response (`200 OK`)**: оновлений `UserProfileDto`.
- **Error Responses**: `400 Bad Request`, `401 Unauthorized`, `404 Not Found`.

---

## 4. Frontend Requirements (Angular)

- **Models** (`frontend/src/app/nutrition-goals/nutrition-goals.models.ts`):
  - `CalculateNutritionGoalDto`, `NutritionGoalResultDto` з повторним використанням `Gender`, `ActivityLevel`, `NutritionGoal` із `core/models/profile.models.ts`.
- **Service** (`frontend/src/app/nutrition-goals/nutrition-goals.service.ts`):
  - Декоратор `@Service()`, `inject(HttpClient)`, `inject(API_BASE_URL)`, метод `calculateGoals(dto)`.
- **Component** (`frontend/src/app/nutrition-goals/nutrition-goals-calculator/nutrition-goals-calculator.ts`):
  - Селектор `app-nutrition-goals-calculator`, Reactively керована форма `ReactiveFormsModule` + `FormBuilder`.
  - Група перемикачів статі (`Чоловіча` / `Жіноча`), антропометричні числові поля (`Вага (кг)`, `Зріст (см)`, `Вік (років)`), вибір рівня активності (5 рівнів із коефіцієнтами), група перемикачів мети (`Схуднення`, `Підтримка ваги`, `Набір маси`).
  - Відображення помилок клієнтської валідації українською мовою під відповідними полями та серверного банера помилок (`code`, `message`) через `extractApiError`.
  - Спінери завантаження (`<mat-spinner diameter="18" />`) на кнопках розрахунку та збереження.
  - Адаптивна верстка: центрована картка до розрахунку, дві картки поруч (форма + результати) на десктопі та вертикальне розміщення на мобільних пристроях.

---

## 5. Acceptance Criteria (Given-When-Then)

1. **AC-1 (Успішний розрахунок)**: Given автентифікований користувач заповнив валідні стать, вагу (`80`), зріст (`180`), вік (`25`), активність (`ModeratelyActive`) та мету (`Maintenance`), when натискає `"Розрахувати норму"`, then надсилається `POST /api/v1/nutrition-goals/calculate` і відображаються картки з `targetCalories`, `BMR`, `TDEE` та БЖВ (у грамах і `%`).
2. **AC-2 (Клієнтська валідація)**: Given користувач ввів невалідний вік (`5` або `25.5`), вагу (`0` або `450`), або зріст (`30`), when поле втрачає фокус або натиснуто розрахунок, then запит не надсилається, а під полем відображається українське повідомлення про помилку.
3. **AC-3 (Збереження в профіль)**: Given розрахунок виконано з `weightKg >= 20`, when користувач натискає `"Зберегти норму в профіль і перейти до щоденника"`, then викликається `PUT /api/v1/profile` зі збереженням `displayName` і `dietaryRestrictions`, з’являється toast-повідомлення про успіх і відбувається перехід на `/diary`.
4. **AC-4 (Граничний випадок `weightKg < 20`)**: Given розрахунок виконано з `weightKg < 20`, when користувач натискає кнопку збереження, then `PUT /api/v1/profile` не падає з 400, показується інформаційне повідомлення та відбувається перехід на `/diary`.
5. **AC-5 (Пропуск налаштувань)**: Given користувач перебуває на сторінці калькулятора, when натискає `"Пропустити налаштування"`, then показується інформаційне повідомлення про базову норму `2000 ккал/день` та відбувається перехід на `/diary`.
6. **AC-6 (Попереднє заповнення профілю)**: Given у профілі користувача вже збережено антропометричні параметри, when відкривається калькулятор, then поля форми автоматично заповнюються даними з `GET /api/v1/profile`.
7. **AC-7 (Серверна помилка)**: Given бекенд повертає помилку `400`/`500` на розрахунок чи збереження, when виконується запит, then у UI відображається банер помилки з `code` і `message`, а кнопка знову стає активною.
