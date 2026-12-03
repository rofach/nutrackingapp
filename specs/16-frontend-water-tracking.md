# Feature Spec: Frontend — Water Balance Tracker (NTA-83)

## 1. Overview & User Story

- **Feature ID**: `NTA-83`
- **Module**: Frontend — Water Tracking (`frontend/src/app/water-tracking/`)
- **Backend Spec Reference**: [`specs/11-water-tracking.md`](./11-water-tracking.md)
- **Design Reference**: Figma `Dashboard` (`Контроль водного балансу`) & NutriFlow Design System
- **User Story**:
  > Як користувач, я хочу фіксувати спожиту воду через швидкі пресети (`+250 мл`, `+500 мл`) або довільний об'єм (`1..5000 мл`), налаштовувати денну норму (`1..20000 мл`), переглядати прогрес за обраний день і видаляти помилкові записи, щоб контролювати водний баланс у реальному часі без перезавантаження сторінки.

---

## 2. Business Rules & Logic

1. **Local Date Resolution (`YYYY-MM-DD`)**:
   - Початкова дата визначається за локальним часом користувача (`getFullYear()`, `getMonth() + 1`, `getDate()`), а не через `toISOString().slice(0, 10)`, щоб уникнути зміщення дня в часових поясах `+02:00` / `+03:00`.
   - Перемикач дати підтримує: кнопку попереднього дня (`<`), нативний `<input type="date">`, кнопку `"Сьогодні"` та кнопку наступного дня (`>`).
2. **Daily Goal (`1..20000` ml)**:
   - Значення за замовчуванням — **`2000` мл**.
   - Зберігається в `localStorage` під ключем `'nutriflow.water.dailyGoalMl'`.
   - Валідна зміна цілі (ціле число в межах `1..20000`) одразу зберігається в `localStorage` та запускає оновлення прогресу для поточної дати. Невалідні значення блокуються на клієнті.
3. **Quick Add Presets**:
   - **`+250 мл` (Склянка)** → `POST /api/v1/water-tracking/entries` з `{ preset: 'Glass250Ml', date: selectedDate() }`.
   - **`+500 мл` (Пляшка)** → `POST /api/v1/water-tracking/entries` з `{ preset: 'Bottle500Ml', date: selectedDate() }`.
4. **Custom Volume Form (`1..5000` ml)**:
   - Поле `amountMl` є обов'язковим і приймає лише ціле число від `1` до `5000` включно.
   - Значення `<= 0`, `> 5000`, дробові або порожні блокуються клієнтською валідацією (`"Об'єм води має бути від 1 до 5000 мл"`) без відправлення HTTP-запиту.
   - Після успішного додавання поле очищується.
5. **Progress Visualization & Immediate Refresh**:
   - Відображає `totalAmountMl / dailyGoalMl мл`, точний відсоток `progressPercent%` та залишок `Залишилось: remainingMl мл`.
   - Ширина смуги прогресу обмежується `[0%, 100%]`. Якщо `progressPercent < 100`, використовується базовий смарагдовий акцент (`#10b981`); якщо `progressPercent >= 100`, показується насичений статусний бейдж `"Норму виконано!"`.
   - Після успішного створення або видалення запису стан миттєво синхронізується через `GET /api/v1/water-tracking/progress?date=...&dailyGoalMl=...` (з попереднім оптимістичним оновленням або миттєвим перерахунком) без перезавантаження сторінки.
6. **Entries List & Delete Guard**:
   - Хронологічний список записів із краплею води, об'ємом `+X мл`, локальним часом (`HH:mm`) та кнопкою видалення (`aria-label="Видалити запис"`).
   - Стан `deletingId` блокує повторні кліки по кнопці видалення конкретного запису під час виконання `DELETE`.

---

## 3. API Contract Consumed (`/api/v1/water-tracking`)

| Method & Route | Query / Body | Response | Notes |
|---|---|---|---|
| `GET /api/v1/water-tracking/progress` | `?date=YYYY-MM-DD&dailyGoalMl=2000` | `200 OK` → `DailyWaterProgressDto` | Returns entries & totals |
| `POST /api/v1/water-tracking/entries` | `CreateWaterIntakeEntryDto` | `201 Created` → `WaterIntakeEntryResponseDto` | Supports `preset` or `amountMl` (`1..5000`) |
| `DELETE /api/v1/water-tracking/entries/{id}` | Path `id: string` | `204 No Content` | Removes entry; `404` if missing |

### TypeScript DTO Contracts (`water-tracking.models.ts`)

```ts
export type WaterPreset = 'Glass250Ml' | 'Bottle500Ml';

export interface CreateWaterIntakeEntryDto {
  amountMl?: number | null;
  date?: string | null;
  consumedAt?: string | null;
  preset?: WaterPreset | null;
}

export interface WaterIntakeEntryResponseDto {
  id: string;
  amountMl: number;
  date: string;
  consumedAt: string;
}

export interface DailyWaterProgressDto {
  date: string;
  entries: WaterIntakeEntryResponseDto[];
  totalAmountMl: number;
  dailyGoalMl: number;
  progressPercent: number;
  remainingMl: number;
}
```

---

## 4. Frontend Requirements (Angular v22)

- **Service**: `WaterTrackingService` (`water-tracking.service.ts`) з декоратором `@Service()`, `inject(HttpClient)`, `inject(API_BASE_URL)`.
- **Component**: `WaterTracker` (`selector: 'app-water-tracker'`) з Signals (`signal`, `computed`), `ReactiveFormsModule`, Angular Material (`MatIconModule`, `MatButtonModule`, `MatProgressBarModule`, `MatProgressSpinnerModule`), `DecimalPipe`, та дизайн-токенами NutriFlow (`--nf-*`).
- **UX States**:
  - **Initial Loading**: центрований `mat-spinner` до першого завантаження даних.
  - **Refreshing**: `mat-progress-bar` без приховування поточного прогресу.
  - **Empty State**: `"Записів води за цей день ще немає"` з підказкою про швидкі пресети.
  - **Error State**: банер помилки з `extractApiError(err)` і кнопкою повтору (`"Спробувати ще раз"`), а також локальні повідомлення про помилки мутацій.
- **Language**: весь видимий інтерфейс, підписи, валідація та повідомлення — українською мовою.

---

## 5. Acceptance Criteria (Given-When-Then)

1. **AC-1 (Initial Load & Local Date)**:
   - *Given* авторизований користувач відкриває трекер води, *When* компонент ініціалізується, *Then* він запитує `GET /api/v1/water-tracking/progress` для поточної локальної дати (`YYYY-MM-DD`) та збереженої денної норми (за замовчуванням `2000`).
2. **AC-2 (Quick Presets `+250 мл` / `+500 мл`)**:
   - *Given* користувач натискає `+250 мл` або `+500 мл`, *When* API повертає `201 Created`, *Then* компонент миттєво оновлює денний прогрес (`totalAmountMl`, `progressPercent`, `remainingMl`) і додає запис до списку без перезавантаження сторінки.
3. **AC-3 (Custom Volume Validation `1..5000` ml)**:
   - *Given* користувач вводить `0`, `-10`, `5001` або дробове число `250.5`, *When* намагається надіслати форму, *Then* кнопка/форма блокує запит і відображає `"Об'єм води має бути від 1 до 5000 мл"`. При валідному значенні (`1..5000`) запис створюється, поле очищується, а прогрес оновлюється.
4. **AC-4 (Entry Deletion & Immediate Recalculation)**:
   - *Given* у списку є записи води, *When* користувач натискає кнопку видалення запису, *Then* кнопка блокується на час запиту, виконується `DELETE /api/v1/water-tracking/entries/{id}`, і прогрес миттєво перераховується.
5. **AC-5 (Daily Goal Persistence `1..20000` ml)**:
   - *Given* користувач змінює денну норму на валідне ціле число (наприклад `2500`), *Then* значення зберігається в `localStorage` (`'nutriflow.water.dailyGoalMl'`) і прогрес перезавантажується з новим `dailyGoalMl`.
6. **AC-6 (Empty & Error States)**:
   - *Given* за обрану дату немає записів, *Then* показується `"Записів води за цей день ще немає"`. Якщо API повертає помилку, відображається банер помилки з кнопкою повтору.
