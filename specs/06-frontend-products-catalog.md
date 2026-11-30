# Feature Spec: Frontend — Product Catalog with Live Search (NTA-60)

## 1. Overview & User Story

- **Feature ID**: `NTA-60`
- **Module**: Frontend — Products Catalog (`frontend/`)
- **Design Reference**: Figma `КС_23_team4_Prototype` (`Dashboard`, `Modal_AddMeal`, `DishCart`)
- **User Story**:
  > Як користувач, я хочу відкрити сторінку продуктів, бачити список карток з БЖВ та мати можливість відфільтрувати їх через рядок пошуку.

---

## 2. Functional & UX Requirements

1. **Initial Load**:
   - On page open, sends `GET /api/v1/products` and renders the list of product cards.
2. **Live Search with Debounce**:
   - Typing into the search input filters products via `GET /api/v1/products?searchTerm=<query>` with a **`300 ms`** `debounceTime` and `distinctUntilChanged` (cancelling in-flight requests via `switchMap`).
   - Clearing the input immediately resets the query (after debounce or via the clear `×` button) and reloads all products.
3. **Product Cards with Macronutrients (БЖВ)**:
   - Each card displays: product `name`, `category`, `calories` (`ккал`), and macronutrients (`Білки`, `Жири`, `Вуглеводи` in grams).
   - Follows the Figma `NutriFlow` `DishCart` visual design (`#10B981` active/selected accent, `#FFFFFF` surface, `#BEC1C6` border, `#111827` / `#374151` / `#9CA3AF` typography).
4. **Loading State**:
   - Displays an accessible loading indicator (`mat-progress-bar` / `mat-spinner`) while awaiting the HTTP response.
5. **Empty State**:
   - When the returned list is empty, displays the exact placeholder text: **`"Продуктів не знайдено"`**.
6. **Error State**:
   - Displays a clear error banner with a retry button when the API is unreachable or returns an error.

---

## 3. API Contract Consumed

- `GET /api/v1/products` (optional query param `searchTerm`)
- Proxied in dev via `frontend/src/proxy.conf.json` → `http://localhost:5048`

```ts
export interface Product {
  id: string;
  name: string;
  category: string;
  calories: number;
  proteinGrams: number;
  fatGrams: number;
  carbsGrams: number;
}
```

---

## 4. Angular Architecture (v22)

- **Shell Layout**: `App` (`src/app/app.ts`) adaptive shell — desktop NutriFlow sidebar (`md+`, matching Figma `Dashboard` `297:2592`) and mobile compact top bar + fixed bottom navigation bar (`< md`) with `env(safe-area-inset-*)` support for future Capacitor/APK packaging.
- **API Configuration**: `API_BASE_URL` `InjectionToken` (`src/app/core/api-config.ts`, defaults to `''` for dev proxy, configurable for mobile APK builds).
- **Route**: `/products` (default redirect `"" -> "products"`, lazy-loaded feature route).
- **Service**: `ProductService` (`src/app/products/product.ts`) using `@Service()`, `inject(HttpClient)`, `inject(API_BASE_URL)`, and `HttpParams`.
- **Feature Component**: `ProductsCatalog` (`src/app/products/products-catalog/products-catalog.ts`) using Signals, `FormControl`, RxJS `debounceTime(300)` + `distinctUntilChanged()` + `switchMap()`, Angular Material (`MatIconModule`, `MatProgressBarModule`, `MatProgressSpinnerModule`, `MatButtonModule`), and Tailwind CSS v4.
- **Card Component**: `ProductCard` (`src/app/products/product-card/product-card.ts`) using `input.required<Product>()`, `input<boolean>(false)` for selected state, and `output<Product>()`.

---

## 5. Acceptance Criteria (Given-When-Then)

1. **AC-1**: Page requests `GET /api/v1/products` and renders product cards with calories and БЖВ.
2. **AC-2**: Typing in the search input sends `GET /api/v1/products?searchTerm=...` after a `300 ms` debounce.
3. **AC-3**: When the product list is empty, `"Продуктів не знайдено"` is displayed.
4. **AC-4**: While waiting for the API response, a loading indicator is visible.
