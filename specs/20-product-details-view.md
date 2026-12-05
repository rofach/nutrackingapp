# Feature: Product Details View (Restrictions, Allergens, Ingredients & Micronutrients)

## 1. Overview & User Story
- **Feature ID**: FEAT-20 (`NTA-101`)
- **Module**: Products Catalog (`src/NutritionTrackingApp.*`, `frontend/src/app/products/`)
- **Target Audience**: All authenticated users (`User`, `Moderator`)
- **User Story**:
  > As a user browsing the product catalog or external search results, I want to open a detailed view of any product showing its full macronutrients, micronutrients, dietary restrictions (with profile conflicts highlighted), ingredients list, allergens, traces, brand, and source, so that I can make informed food choices before logging or importing a product.

---

## 2. Business Rules & Logic

1. **Full Product Restrictions (`restrictedFor`) vs Profile Conflicts (`matchedRestrictions`)**:
   - `ProductDto` exposes `restrictedFor` (`DietaryRestriction[]`), containing the product's full list of dietary restrictions, independently of `matchedRestrictions` (which only lists the intersection with the authenticated user's active profile restrictions).
   - `isRestricted` remains `true` if and only if `matchedRestrictions` is non-empty.
   - When a cached product in local DB lacks metadata that is present on a freshly fetched external result during aggregated search, the returned `ProductDto` merges the missing metadata (`brand`, `ingredientsText`, `allergens`, `traces`, `imageUrl`, `restrictedFor`).

2. **Extended Product Metadata (Persistence & External Mapping)**:
   - `Product` entity, `ProductDto`, `ExternalProductDto`, and `ImportExternalProductDto` support optional metadata fields:
     - `brand` (`string?`, max 200 chars)
     - `ingredientsText` (`string?`, max 4000 chars)
     - `allergens` (`IReadOnlyList<string>?`, raw normalized allergen tags, e.g. `["en:milk", "en:gluten"]`)
     - `traces` (`IReadOnlyList<string>?`, raw normalized trace tags, e.g. `["en:nuts", "en:soybeans"]`)
     - `imageUrl` (`string?`, max 1000 chars, valid `http`/`https` URL when present)
   - `OpenFoodFactsQueryBuilder` includes `ingredients_text,ingredients_text_uk,ingredients_text_en,image_front_url,image_front_small_url,image_url` in the Search-a-licious `fields` parameter (alongside existing `brands,allergens,traces,labels,ingredients_analysis`).
   - `OpenFoodFactsAdapter` populates:
     - `brand`: comma-joined distinct non-empty values from `brands` (or `null`).
     - `ingredientsText`: resolved in priority order `ingredients_text_uk` → `ingredients_text_en` → `ingredients_text` (or `null`).
     - `allergens`: distinct lowercase tokens extracted from `allergens` / `allergens_tags`.
     - `traces`: distinct lowercase tokens extracted from `traces` / `traces_tags`.
     - `imageUrl`: first valid `http`/`https` URL among `image_front_url` → `image_url` → `image_front_small_url` (or `null`).
   - External products persisted via local caching (`EnableLocalCaching = true`) or `POST /api/v1/products/import` store these metadata fields in `Products` so they remain available in `GET /api/v1/products`, `GET /api/v1/products/paged`, and `GET /api/v1/products/{id}`.

---

## 3. API Contract

Applies to all product endpoints returning `ProductDto`:
- `GET /api/v1/products`
- `GET /api/v1/products/paged`
- `GET /api/v1/products/search`
- `GET /api/v1/products/{id}`
- `POST /api/v1/products`
- `POST /api/v1/products/import`

### Extended `ProductDto` Response Example (`200 OK`)
```json
{
  "id": "e832b8aa-62df-4235-a6e5-4f3b1451b695",
  "name": "Печиво з горіхами",
  "category": "Biscuits",
  "calories": 450.0,
  "proteinGrams": 7.5,
  "fatGrams": 21.0,
  "carbsGrams": 58.0,
  "externalId": "openfoodfacts:4820001112223",
  "source": "OpenFoodFacts",
  "micronutrients": {
    "vitaminAMcg": null,
    "vitaminCMg": null,
    "vitaminDMcg": null,
    "vitaminB12Mcg": null,
    "calciumMg": 42.0,
    "ironMg": 2.1,
    "potassiumMg": 180.0,
    "sodiumMg": 310.0
  },
  "createdByUserId": null,
  "isRestricted": true,
  "matchedRestrictions": ["LactoseFree"],
  "restrictedFor": ["GlutenFree", "LactoseFree", "NutAllergy", "Vegan"],
  "brand": "Світоч",
  "ingredientsText": "Борошно пшеничне, цукор, молоко сухе, фундук смажений.",
  "allergens": ["en:gluten", "en:milk"],
  "traces": ["en:nuts", "en:soybeans"],
  "imageUrl": "https://images.openfoodfacts.org/images/products/482/000/111/2223/front_uk.jpg"
}
```

### Extended `ImportExternalProductDto` Validation (`POST /api/v1/products/import`)
- `brand`: optional, max 200 characters.
- `ingredientsText`: optional, max 4000 characters.
- `imageUrl`: optional, max 1000 characters.
- `allergens` / `traces` / `restrictedFor`: optional lists.

---

## 4. Frontend Requirements (Angular)

- **Product Card (`ProductCard`) & Catalog (`ProductsCatalog`)**:
  - Each `ProductCard` provides a «Детальніше» button that opens the `ProductDetailsModal` dialog (`MatDialog`) for that product.
  - The selected product summary panel in `/products` also provides a «Детальніше» button.
- **Product Details Modal (`ProductDetailsModal`)**:
  - Displays product title, optional thumbnail (`imageUrl`, hidden cleanly on load error), `brand` (if present), `category` (if present), and source badge (`Локальна БД` / `OpenFoodFacts` / `Spoonacular`).
  - **КБЖВ на 100 г**: Calories (`ккал`), Protein (`г`), Fat (`г`), Carbs (`г`).
  - **Дієтичні обмеження**: Shows all `restrictedFor` (plus any `matchedRestrictions` inferred via keyword fallback) with profile-conflicting restrictions (`matchedRestrictions`) clearly highlighted with warning styling and an explicit conflict indicator.
  - **Мікронутрієнти (на 100 г)**: Shows populated vitamins & minerals (`Вітамін A`, `Вітамін C`, `Вітамін D`, `Вітамін B12`, `Кальцій`, `Залізо`, `Калій`, `Натрій`) with units, or an empty-state note when no micronutrient values are present.
  - **Склад, алергени та сліди**: Displays `ingredientsText`, formatted `allergens` badges, and formatted `traces` badges whenever available.
  - **Actions**: Supports closing the modal, importing an uncached external product, and opening «Додати в щоденник» directly for the viewed product.

---

## 5. Acceptance Criteria (Given-When-Then)

1. **Open Product Details from Catalog or Search**:
   - **Given** a user is on `/products` viewing local catalog items or external search results
   - **When** clicking «Детальніше» on any product card
   - **Then** the product details modal opens displaying K/P/F/C, micronutrients, dietary restrictions, source, and (when available) brand, image, ingredients, allergens, and traces.
2. **All Restrictions & Highlighted Profile Conflicts**:
   - **Given** a user with `LactoseFree` in their profile views a product with `restrictedFor = ["GlutenFree", "LactoseFree", "Vegan"]` and `matchedRestrictions = ["LactoseFree"]`
   - **When** opening the product details modal
   - **Then** all three restrictions are visible, and `Без лактози` is distinctly highlighted as conflicting with the user's profile.
3. **OpenFoodFacts Metadata Mapping & Persistence**:
   - **Given** OpenFoodFacts returns a product with `brands`, `ingredients_text_uk`, `allergens`, `traces`, and `image_front_url`
   - **When** searching via `GET /api/v1/products/search` or retrieving via `GET /api/v1/products/{id}`
   - **Then** `brand`, `ingredientsText`, `allergens`, `traces`, `imageUrl`, and `restrictedFor` are mapped, persisted when caching is enabled, and returned in `ProductDto`.
