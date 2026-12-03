# Feature Spec: Frontend — Product Creation Modal & Unified Aggregated Search / Retry (NTA-81, NTA-96, NTA-97)

## 1. Overview & User Story

- **Feature ID**: `NTA-81`, `NTA-96`, `NTA-97` (compatible with `NTA-60` and `NTA-67`)
- **Module**: Frontend — Products Catalog (`frontend/src/app/products/`)
- **Target Audience**: All authenticated users managing products and searching local or external nutrition databases.
- **User Story**:
  > Як користувач, я хочу створювати власні продукти через модальне вікно з миттєвим відображенням у каталозі, шукати продукти єдиним запитом по локальній БД та зовнішніх API (з опцією «Тільки локальна БД», окремим індикатором завантаження зовнішніх сервісів та автоматичним retry при збоях OpenFoodFacts), фільтрувати продукти з дієтичними обмеженнями та імпортувати зовнішні продукти.

---

## 2. Business Rules & Logic

1. **Product Creation Modal (`CreateProductModal`)**:
   - Triggered by the `"+ Додати продукт"` primary button in the catalog header.
   - Fields:
     - `name` (`string`, required): must contain at least one non-whitespace character (`trimmed.length > 0`), max `200` characters.
     - `category` (`string | null`, optional): max `100` characters; blank string is normalized to `null`.
     - `calories` (`number`, required): `>= 0`.
     - `proteinGrams` (`number`, required): `>= 0`.
     - `fatGrams` (`number`, required): `>= 0`.
     - `carbsGrams` (`number`, required): `>= 0`.
     - `restrictedFor` (`DietaryRestriction[]`, optional): toggleable chips mapped with `DIETARY_RESTRICTION_LABELS`.
   - Submits `POST /api/v1/products`.
   - On `201 Created`: closes the modal returning the created `Product`, prepends it to the catalog list immediately without requiring a manual refresh, selects it, and shows toast `'Продукт додано до каталогу'`.
   - On `400 Bad Request` or API failure: keeps the modal open and displays an inline error banner containing `{ code, message }` extracted via `extractApiError(err)`.

2. **Unified Progressive Dual-Source Search (`NTA-96`)**:
   - **Empty Query**: Displays the local catalog via `GET /api/v1/products` without calling external search APIs.
   - **Non-Empty Query (Default Mode — Local + External)**:
     - Immediately triggers `GET /api/v1/products?searchTerm=...` so local matches render right away without waiting for external APIs.
     - Simultaneously triggers `GET /api/v1/products/search?query=...` in the background while displaying an inline status strip (`"Завантаження додаткових результатів із зовнішніх сервісів (OpenFoodFacts / Spoonacular)..."`).
     - Merges local and external results via `mergeUniqueProducts` (deduplicating by non-empty `id`, `externalId`, and case-insensitive trimmed `name`).
   - **`"Тільки локальна БД"` Toggle** *(unchecked by default)*:
     - When enabled, cancels/skips external API calls and searches solely in the local database (`GET /api/v1/products?searchTerm=...`).
   - **Empty State**: `"Продуктів не знайдено"` renders only when both local loading and external loading have completed with 0 results and no local error.

3. **External API Auto-Retry & Manual Retry (`NTA-97`)**:
   - External search calls use `SKIP_GLOBAL_ERROR_TOAST` context (`ProductService.searchProductsExternalWithRetry`) so intermediate failures do not spam global error toasts.
   - On transient failures (HTTP `0`, `429`, `500`, `502`, `503`, `504` or `ExternalApiUnavailable` / `ExternalApiTimeout` / `NetworkError`), the client retries up to `4` total attempts with backoff delays `1500 ms -> 2500 ms -> 4000 ms`, showing `"Зовнішній сервіс тимчасово недоступний — повторна спроба X з 4..."`.
   - Already-loaded local products remain visible throughout retries and if retries fail.
   - If all `4` attempts fail, a non-blocking amber banner informs the user and provides a `"Повторити спробу"` button to re-trigger external search without losing the search query or local results.

3. **Dietary Restriction Filtering & Warnings**:
   - A toggle `"Приховати з обмеженнями"` sets `excludeRestricted` (`true`/`false`) on both local and external search requests.
   - When a returned product has `isRestricted === true`, `ProductCard` displays a subtle amber warning badge listing `matchedRestrictions` using `DIETARY_RESTRICTION_LABELS`.

4. **External Product Source & Explicit Import**:
   - When `product.source` is `'Spoonacular'` or `'OpenFoodFacts'`, `ProductCard` displays a subtle source badge.
   - When an external product has an empty GUID (`00000000-0000-0000-0000-000000000000`), `ProductCard` renders an `"Імпортувати"` button (calling `stopPropagation()` so card selection does not toggle).
   - Clicking `"Імпортувати"` calls `POST /api/v1/products/import` and replaces the item in the list with the returned `Product`.

---

## 3. API Contract Consumed

### 3.1 `GET /api/v1/products`
- **Query Params**:
  - `searchTerm` (`string`, optional)
  - `excludeRestricted` (`boolean`, optional, default `false`)
- **Response (`200 OK`)**: `Product[]`

### 3.2 `GET /api/v1/products/search`
- **Query Params**:
  - `query` (`string`, required, non-empty, max `200` chars)
  - `excludeRestricted` (`boolean`, optional, default `false`)
- **Responses**:
  - `200 OK`: `Product[]`
  - `400 Bad Request`: `{ code, message }`
  - `503 Service Unavailable`: `{ code: "ExternalApiUnavailable", message }`

### 3.3 `POST /api/v1/products`
- **Request Body (`CreateProductRequest`)**:
  ```json
  {
    "name": "Куряче філе",
    "category": "М'ясо",
    "calories": 165,
    "proteinGrams": 31,
    "fatGrams": 3.6,
    "carbsGrams": 0,
    "restrictedFor": ["Vegan", "Vegetarian"]
  }
  ```
- **Responses**:
  - `201 Created`: `Product`
  - `400 Bad Request`: `{ code, message }`

### 3.4 `POST /api/v1/products/import`
- **Request Body (`ImportExternalProductRequest`)**:
  ```json
  {
    "externalId": "spoonacular:12345",
    "source": "Spoonacular",
    "name": "Organic Greek Yogurt",
    "category": "Dairy",
    "calories": 59,
    "proteinGrams": 10,
    "fatGrams": 0.4,
    "carbsGrams": 3.6,
    "micronutrients": null
  }
  ```
- **Responses**:
  - `200 OK` / `201 Created`: `Product`
  - `400 Bad Request`: `{ code, message }`

---

## 4. Frontend Requirements (Angular v22)

- **Models (`product.model.ts`)**: `Product`, `ProductSource`, `ProductMicronutrients`, `CreateProductRequest`, `ImportExternalProductRequest`.
- **Service (`ProductService`, `@Service()`)**: `getProducts`, `searchProductsAggregated`, `createProduct`, `importExternalProduct`.
- **Modal (`CreateProductModal`)**: `MatDialogRef<CreateProductModal>`, `ReactiveFormsModule` (`nonNullable`), inline field validation messages in Ukrainian, server error banner (`{ code, message }`), spinner on `"Створити продукт"`.
- **Catalog (`ProductsCatalog`) & Card (`ProductCard`)**: Mode toggle, restriction filter toggle, `"+ Додати продукт"` header action, source & restriction badges, `"Імпортувати"` button for unpersisted external products.

---

## 5. Acceptance Criteria (Given-When-Then)

1. **AC-1 (Create product happy path)**:
   - **Given** the user opens `"Додати продукт"` and enters valid product name, calories, protein, fat, carbs (and optional category/restrictions)
   - **When** the user submits `"Створити продукт"` and `POST /api/v1/products` returns `201 Created`
   - **Then** the modal closes, the new product immediately appears in the catalog list, and toast `'Продукт додано до каталогу'` is shown.
2. **AC-2 (Client-side validation)**:
   - **Given** the user submits whitespace-only `name`, `name > 200` chars, `category > 100` chars, or negative nutrient values
   - **When** attempting to submit the modal
   - **Then** no HTTP request is sent and inline Ukrainian validation errors appear next to invalid fields.
3. **AC-3 (Server validation error)**:
   - **Given** `POST /api/v1/products` returns `400 Bad Request`
   - **When** submitting the modal
   - **Then** the modal stays open and shows an error banner with `{ code, message }`.
4. **AC-4 (Unified dual-source search & Local-Only toggle — `NTA-96`)**:
   - **Given** `"Тільки локальна БД"` is unchecked and the user types a non-empty query
   - **When** debounce completes
   - **Then** local products render immediately while `"Завантаження додаткових результатів із зовнішніх сервісів..."` is shown until `/api/v1/products/search` merges unique items; when `"Тільки локальна БД"` is checked, `/api/v1/products/search` is not called.
5. **AC-5 (External import & auto-retry / manual retry — `NTA-97`)**:
   - **Given** external search returns a product with `id = 00000000-0000-0000-0000-000000000000`
   - **When** the user clicks `"Імпортувати"`
   - **Then** `POST /api/v1/products/import` is called and the card updates with the returned product; if external search fails transiently (`503 ExternalApiUnavailable` / timeout), the client retries up to `4` attempts (`1.5s -> 2.5s -> 4s`) while keeping local results visible, and after exhaustion renders a banner with `"Повторити спробу"`.
