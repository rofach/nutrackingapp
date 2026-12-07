# Feature Spec: Frontend — AI Nutrition Chat Assistant (NTA-105)

## 1. Overview & User Story

- **Feature ID**: `NTA-105`
- **Module**: Frontend — AI Assistant (`frontend/src/app/ai-assistant/`)
- **Backend Spec Reference**: [`specs/23-ai-recommendations-azure-openai.md`](./23-ai-recommendations-azure-openai.md) (`NTA-69`, `NTA-71`)
- **User Story**:
  > Як авторизований користувач, я хочу спілкуватися з ШІ-асистентом у зручному чаті, бачити який мій контекст (калорії, метаболічний статус, дієтичні обмеження, вага) враховується у відповідях, обирати швидкі підказки та отримувати персоналізовані рекомендації з харчування.

---

## 2. Business Rules & UX Requirements

1. **Navigation & Routing**:
   - Lazy-loaded маршрут `/assistant` захищений `authGuard`, `title: 'NutriFlow — ШІ-асистент'`.
   - Пункт навігації «ШІ-асистент» (`icon: 'smart_toy'`) додано у десктопний сайдбар та мобільне меню (`app.ts`, `app.scss`).
2. **User Context Strip**:
   - При відкритті сторінки завантажується `GET /api/v1/ai/context?contextDays=7`.
   - Відображається компактна панель контексту: бейдж провайдера (`Azure OpenAI` або `Локальний демо-режим`), статус метаболічної безпеки, денна ціль калорій, середнє споживання, остання вага, чіпси дієтичних обмежень та перемикач `includeUserContext` (за замовчуванням увімкнений).
   - Якщо `metabolicStatus === 'CriticalDeficit'`, у верхній частині чату показується попередження про блокування порад на схуднення.
3. **Chat Interaction**:
   - Порожній стан чату показує 4 швидкі підказки-запити для миттєвого старту.
   - Повідомлення користувача відправляється через `POST /api/v1/ai/chat` разом із останніми 10 повідомленнями діалогу (`history`), прапорцем `includeUserContext` та `contextDays: 7`.
   - Підтримка відправлення по `Enter` (`Shift+Enter` — перенесення рядка), лічильник символів (`0 / 1500`), блокування повторного відправлення під час очікування відповіді, анімований індикатор набору, кнопка «Новий чат» (очищення діалогу).
4. **Safety & Error Feedback**:
   - Якщо відповідь має `promptInjectionDetected: true` або `weightLossAdviceBlocked: true`, у бульбашці відповіді відображається відповідний бейдж безпеки та попередження.
   - При помилці мережі або `503 Service Unavailable` показується зрозумілий банер помилки з можливістю повторити запит.
5. **Language**: весь видимий інтерфейс — українською мовою.

---

## 3. API Contract Consumed (`/api/v1/ai`)

| Method & Route | Query / Body | Response |
|---|---|---|
| `GET /api/v1/ai/context` | `?contextDays=7` | `200 OK` → `AiNutritionContextSummaryDto` |
| `POST /api/v1/ai/chat` | `AiChatRequestDto` | `200 OK` → `AiChatResponseDto` |

---

## 4. Frontend Requirements (Angular v22)

- **Service**: `AiAssistantService` (`@Service()`, `inject(HttpClient)`, `inject(API_BASE_URL)`).
- **Component**: `AiAssistantPage` (`selector: 'app-ai-assistant-page'`) із Signals (`signal`, `computed`), `FormsModule`, Angular Material (`MatIconModule`, `MatButtonModule`, `MatProgressSpinnerModule`), `DecimalPipe`, Tailwind CSS utilities та стилями у межах Angular budget (`< 4 kB`).
