# Feature Spec: Frontend — Quick Add Product to Food Diary from Catalog (NTA-94)

## 1. Overview & User Story

- **Feature ID**: `NTA-94`
- **Module**: Frontend — Products Catalog & Food Diary (`frontend/src/app/products/`, `frontend/src/app/food-diary/`)
- **Target Audience**: Authenticated users logging meals directly from product search results
- **User Story**:
  > Як користувач, я хочу швидко додати знайдений у каталозі продукт безпосередньо в щоденник харчування, щоб не переходити в інший розділ і не шукати його повторно.

---

## 2. Business Rules & Logic

1. **Quick Add Entry Points**:
   - Every `ProductCard` in the Products Catalog renders a compact `"В щоденник"` action button (`add_circle` icon) calling `event.stopPropagation()` so clicking it opens the diary modal without toggling card selection.
   - When a product is selected in `ProductsCatalog`, the selected product summary panel also exposes a `"Додати в щоденник"` action button.
2. **Pre-populated `DiaryEntryModal`**:
   - Opens `DiaryEntryModal` in `'create'` mode via `MatDialog` with:
     - `preselectedProduct`: the chosen `Product`
     - `date`: local `YYYY-MM-DD` for today
     - `mealType`: sensible time-of-day default (`< 11:00` → `Breakfast`, `11:00–15:59` → `Lunch`, `16:00–20:59` → `Dinner`, `>= 21:00` → `Snack`)
   - The user only needs to adjust portion weight (`г`), meal type, or date, review the live calorie/БЖВ preview, and confirm.
3. **Uncached External Product Handling**:
   - If the preselected external product has `id === 00000000-0000-0000-0000-000000000000` and a non-empty `externalId`, submitting `DiaryEntryModal` first imports it via `POST /api/v1/products/import` and uses the persisted `Guid` for `POST /api/v1/food-diary/entries`.
4. **Post-Save Behavior**:
   - `FoodDiaryService.createEntry` persists the entry via `POST /api/v1/food-diary/entries` and updates the reactive diary store so the entry immediately appears on `/diary`.
   - Displays success toast `'Страву додано до щоденника'`.

---

## 3. API Contract Consumed

- `POST /api/v1/products/import` (if `product.id === Guid.Empty`)
- `POST /api/v1/food-diary/entries` → `201 Created` (`FoodDiaryEntryResponseDto`)

---

## 4. Acceptance Criteria (Given-When-Then)

1. **AC-1 (Quick Add from Search Result)**:
   - **Given** the user finds a product in `/products`
   - **When** the user clicks `"В щоденник"` on the product card (or `"Додати в щоденник"` in the selected summary)
   - **Then** `DiaryEntryModal` opens with that product preselected, today's local date, and live macro calculation ready.
2. **AC-2 (Persist to Diary)**:
   - **Given** the user enters `150` g in the quick-add modal and submits
   - **When** `POST /api/v1/food-diary/entries` returns `201 Created`
   - **Then** the modal closes, toast `'Страву додано до щоденника'` is shown, and the entry is stored in `FoodDiaryService`.
