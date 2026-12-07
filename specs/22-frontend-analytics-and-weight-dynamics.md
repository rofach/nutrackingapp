# Feature Spec: Frontend — Analytics, Weight Dynamics & Metabolic Safety (NTA-104)

## 1. Overview & User Story

- **Feature ID**: `NTA-104`
- **Module**: Frontend — Analytics (`frontend/src/app/analytics/`)
- **Backend Spec Reference**: [`specs/20-analytics-metabolic-safety.md`](./20-analytics-metabolic-safety.md) (`NTA-68`)
- **User Story**:
  > Як авторизований користувач, я хочу переглядати денний та періодичний звіти з харчування (калорії, БЖВ, розподіл за прийомами їжі, водний баланс, опціональні мікронутрієнти), бачити статус метаболічної безпеки з попередженнями при критичному дефіциті, а також вести історію зважувань і відстежувати динаміку ваги на графіку.

---

## 2. Business Rules & Logic

1. **Navigation & Access Control**:
   - Маршрут `/analytics` захищений `authGuard`, lazy-loaded компонент `AnalyticsPage` (`title: 'NutriFlow — Аналітика'`).
   - Пункт «Аналітика» (`icon: 'monitoring'`) додано до десктопного сайдбару та мобільної нижньої навігації (`app.ts`, `app.scss`).
2. **Report Modes & Date Validation**:
   - Підтримуються два режими: **Денний звіт** (`daily`) та **Періодичний звіт** (`period`).
   - Локальна дата формується у форматі `YYYY-MM-DD` за локальним часом користувача.
   - У режимі `period` доступні швидкі пресети (**7 днів**, **30 днів**, **Довільний інтервал**) і поля `startDate` / `endDate`.
   - Клієнтська валідація діапазону дат:
     - `startDate > endDate` → помилка валідації без відправлення запиту.
     - `(endDate - startDate) + 1 > 366` → помилка валідації без відправлення запиту.
   - Денна норма води зчитується з `localStorage` (`nutriflow.water.dailyGoalMl`, за замовчуванням `2000` мл).
3. **Metabolic Safety Indication (`MetabolicStatus`)**:
   - Відображає статус (`WithinNorm`, `CriticalDeficit`, `CalorieSurplus`, `MicronutrientDeficit`), оцінену добову калорійність (`evaluatedDailyCalories`), `bmrCalories` (якщо заповнена антропометрія), поріг критичного дефіциту (`criticalDeficitThresholdCalories`) і поріг профіциту (`calorieSurplusThresholdCalories`).
   - Для `CriticalDeficit` показується акцентний банер попередження з повідомленням `warningMessage` та індикацією блокування порад на схуднення (`blockWeightLossAdvice`).
   - Для `MicronutrientDeficit` показується попередження про тривалий дефіцит мікронутрієнтів.
4. **Nutrition, Meal Breakdown, Water & Micronutrients**:
   - **Калорії та БЖВ**: прогрес-бари спожитого vs цільового (`calorieCompletionPercent`, `proteinCompletionPercent`, `fatCompletionPercent`, `carbsCompletionPercent`); для періодичного звіту додатково виводяться середньодобові показники та кількість днів із записами (`loggedFoodDaysCount / totalDays`).
   - **Розподіл калорій за прийомами їжі**: SVG-діаграма (кільцева) та список для `Breakfast`, `Lunch`, `Dinner`, `Snack` (калорії, частка у %, кількість записів).
   - **Водний баланс**: загальний та середньодобовий об'єм, % виконання норми, кількість днів із досягнутою метою (`daysGoalMet / totalDays`).
   - **Мікронутрієнти**: якщо `micronutrients !== null` і містить елементи, відображається список % добової норми (DRI) із підсвічуванням дефіциту (`< 50%`); якщо `micronutrients === null`, показується інформаційний порожній стан без помилок.
5. **Weight Tracking & Dynamics Chart**:
   - Окремий перемикач періоду для динаміки ваги (**7 днів**, **30 днів**, **90 днів**, або синхронізація з обраним періодом).
   - Зведені метрики: початкова, остання, зміна (`weightChangeKg`), мін/макс, середня вага.
   - Адаптивний лінійний SVG-графік динаміки ваги за датами з інтерактивним вибором/підсвічуванням точок.
   - Форма додавання зважування (`POST /api/v1/analytics/weight`): `weightKg` (`20..400` кг), `date` (`YYYY-MM-DD`, за замовчуванням сьогодні), `note` (до `500` символів).
   - Список записів ваги з можливістю видалення (`DELETE /api/v1/analytics/weight/{id}`) та захистом від подвійного кліку (`deletingWeightId`).

---

## 3. API Contract Consumed (`/api/v1/analytics`)

| Method & Route | Query / Body | Response | Notes |
|---|---|---|---|
| `GET /api/v1/analytics/reports/daily` | `?date=YYYY-MM-DD&dailyWaterGoalMl=2000` | `200 OK` → `DailyAnalyticsReportDto` | Денний звіт |
| `GET /api/v1/analytics/reports/period` | `?startDate=YYYY-MM-DD&endDate=YYYY-MM-DD&dailyWaterGoalMl=2000` | `200 OK` → `PeriodAnalyticsReportDto` | Періодичний звіт |
| `GET /api/v1/analytics/weight` | `?startDate=YYYY-MM-DD&endDate=YYYY-MM-DD` | `200 OK` → `WeightDynamicsDto` | Динаміка ваги |
| `POST /api/v1/analytics/weight` | `CreateWeightEntryDto` | `201 Created` → `WeightEntryResponseDto` | Додавання зважування |
| `DELETE /api/v1/analytics/weight/{id}` | Path `id: string` | `204 No Content` | Видалення зважування |

---

## 4. Frontend Requirements (Angular v22)

- **Service**: `AnalyticsService` (`frontend/src/app/analytics/analytics.service.ts`) з декоратором `@Service()`, `inject(HttpClient)`, `inject(API_BASE_URL)`.
- **Component**: `AnalyticsPage` (`frontend/src/app/analytics/analytics-page/analytics-page.ts`, `selector: 'app-analytics-page'`) із Signals (`signal`, `computed`), `ReactiveFormsModule`, Angular Material (`MatIconModule`, `MatButtonModule`, `MatProgressBarModule`, `MatProgressSpinnerModule`), `DecimalPipe`, та дизайн-токенами NutriFlow (`--nf-*`).
- **UX States**: початковий спіннер завантаження, індикатор оновлення без приховування контенту, порожні стани для відсутності записів їжі/води/ваги/мікронутрієнтів, банер помилок із кнопкою повтору.
- **Language**: весь видимий інтерфейс — українською мовою.
