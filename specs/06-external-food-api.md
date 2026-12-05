# Feature: External Food API & Recipe Search by Ingredients (Spoonacular / OpenFoodFacts)

## 1. Overview & User Story
- **Feature ID**: `NTA-67`, `NTA-91`, `NTA-98`, `NTA-100`, `NTA-101`
- **Module**: Products & Recipes (External Integrations)
- **Target Audience**: All authenticated users searching food items and recipes by available ingredients.
- **User Story**:
  > As a user, I want to search products across both the local catalog and external nutrition APIs (with automatic fallback and 100 g normalization) and find recipes by ingredients, so that I always have rich, reliable nutrition data even when an external provider reaches its quota or fails.

---

## 2. Business Rules & Logic

1. **Sequential Aggregated Product Search**:
   - The system first queries the local `Products` database (case-insensitive substring match).
   - Next, it queries the configured external food API adapter (`IFoodExternalAdapter`) and normalizes all macro and micronutrient values to **`100 g`**.
   - Results are merged without duplicates (deduplicated by `ExternalId` and case-insensitive `Name`, preferring local entries).
   - If neither local nor external sources return matches, return `200 OK` with an empty array `[]`.

2. **Configurable External Provider Modes (`ExternalFoodApis:ProviderMode`)**:
   - `OpenFoodFactsOnly` *(active default)*: Queries only **OpenFoodFacts** (multi-language, free, no API key required).
   - `OpenFoodFactsWithFallback`: Queries **OpenFoodFacts** first for products; falls back to **Spoonacular** on failure, timeout, or empty result. Uses **Spoonacular** for recipe search by ingredients.
   - `SpoonacularWithFallback`: Queries **Spoonacular** first. On quota exhaustion (`402` / `429`), missing API key, timeout, or transient error, automatically falls back to **OpenFoodFacts**.
   - `SpoonacularOnly`: Queries only **Spoonacular**.

3. **Configurable Local Caching (`ExternalFoodApis:EnableLocalCaching`)**:
   - Default: `true`.
   - When `true`, newly discovered external products returned by `GET /api/v1/products/search` are automatically persisted into the local `Products` table with deduplication by `ExternalId` so subsequent searches resolve locally.
   - When `false`, `GET /api/v1/products/search` returns external products directly to the caller without writing to the local database (`id = 00000000-0000-0000-0000-000000000000`). Unpersisted search items cannot be logged directly to the food diary (`POST /api/v1/food-diary/entries` rejects `Guid.Empty`); clients must explicitly import them first via `POST /api/v1/products/import`.
   - Explicit product import (`POST /api/v1/products/import`) checks `GetByExternalIdAsync` first and returns `200 OK` with the existing local product without creating duplicates. If no local record exists, it always persists the product into the local `Products` table (regardless of `EnableLocalCaching`) and returns `201 Created` with the generated `id`. Both responses evaluate the current user's dietary restrictions.

4. **Optional Vitamins / Micronutrients**:
   - `Product` and `ProductDto` include an optional `micronutrients` object (`vitaminAMcg`, `vitaminCMg`, `vitaminDMcg`, `vitaminB12Mcg`, `calciumMg`, `ironMg`, `potassiumMg`, `sodiumMg` — all `double?` per `100 g`).
   - Providers that supply vitamin/mineral data (e.g., Spoonacular) populate available fields; providers without vitamin data (e.g., OpenFoodFacts or local manual entries) leave `micronutrients` as `null` (or individual fields as `null`).

5. **Timeouts & Resilience**:
   - External HTTP requests enforce a timeout of **`2–3 seconds`** (configurable via `ExternalFoodApis:TimeoutSeconds`, default `3`).
   - On external timeout or error during product search:
     - If local products were found, return `200 OK` with the local products (graceful degradation).
     - If no local products were found, return a controlled `Result.Failure` (`ExternalApiUnavailable`).
   - No unhandled exceptions may propagate from external HTTP calls.

6. **OpenFoodFacts Search-a-licious, Aggressor-Country & Russian-Language Filtering, and UA/EU Prioritization (`NTA-98`)**:
   - Product search against OpenFoodFacts uses the **Search-a-licious** API (`https://search.openfoodfacts.org/search`, configurable via `ExternalFoodApis:OpenFoodFacts:SearchBaseUrl`) with `langs=uk&langs=en` and over-fetching (`FetchPageSize = 30`, returning up to `MaxResults = 10` items after filtering).
   - User search input is sanitized/escaped before building the Lucene `q` parameter so special Lucene characters and boolean operators cannot cause `400 Bad Request` or query injection.
   - **Server-side filtering & boosting**:
     - Excludes aggressor-country GS1 barcode prefixes (`-code:46*` for Russia `460–469`, `-code:481*` for Belarus `481`).
     - Excludes aggressor-country tags and origins (`-countries:"en:russia" -countries:"en:belarus" -origins:"en:russia" -origins:"en:belarus"`).
     - Excludes Russian-primary and Russian-only products (`-lang:ru -(languages:"en:russian" AND -languages:"en:ukrainian")`) while preserving authentic Ukrainian products that carry multilingual tags.
     - Applies soft Lucene boosts prioritizing Ukraine (`countries:"en:ukraine"^10`) and European countries (`^4`) with fallback to other allowed countries.
   - **Client-side post-filtering & re-ranking**:
     - Re-validates excluded barcode prefixes, excluded countries/origins, and Russian language metadata (`lang == "ru"`, `lc == "ru"`, or `en:russian` without `en:ukrainian`).
     - Applies a Cyrillic heuristic to reject Russian-language names containing Russian-only letters (`ы`, `ъ`, `э`, `ё`) or Cyrillic names lacking Ukrainian context (`product_name_uk`, `lang == "uk"`, `en:ukraine`, or `482*` barcode).
     - Re-ranks surviving candidates deterministically: **Tier 1 (Ukraine: `en:ukraine` / `482*` / `lang == "uk"` / `product_name_uk`) → Tier 2 (EU / Europe countries or European GS1 prefixes) → Tier 3 (other allowed countries)**, preferring products with populated calorie/macro values within each tier.
     - Resolves display name in order: `product_name_uk` → non-Russian `product_name_en` → `product_name`.
   - **Local cache hygiene**: Startup seeding/cleanup removes unreferenced cached `OpenFoodFacts` products whose `ExternalId` starts with excluded barcode prefixes (`openfoodfacts:46`, `openfoodfacts:481`).

7. **OpenFoodFacts Allergen & Dietary Tag Mapping and Ukrainian Evaluator Fallback (`NTA-100`)**:
   - `OpenFoodFactsQueryBuilder` includes `allergens,traces,labels,ingredients_analysis` in `fields` when querying Search-a-licious.
   - `OpenFoodFactsDietaryMapper` maps structured OpenFoodFacts tags into `ExternalProductDto.RestrictedFor` (`DietaryRestriction[]`), persisted to `Product.RestrictedFor` on cache/import:
     - `en:gluten` (in `allergens` or `traces`) → `GlutenFree` (unless `labels` contains `en:no-gluten` or `en:gluten-free`).
     - `en:milk` (in `allergens` or `traces`) → `LactoseFree` (unless `labels` contains `en:no-lactose` or `en:lactose-free`).
     - `en:nuts`, `en:peanuts` → `NutAllergy`.
     - `en:eggs` → `EggAllergy`.
     - `en:soybeans` → `SoyAllergy`.
     - `en:fish`, `en:crustaceans`, `en:molluscs` → `SeafoodAllergy`.
     - `en:non-vegan` / `en:non-vegetarian` in `ingredients_analysis` or primary animal `allergens` (`en:milk`, `en:eggs`, `en:fish`, `en:crustaceans`, `en:molluscs`) → `Vegan`.
     - `en:non-vegetarian` in `ingredients_analysis` or primary fish/seafood `allergens` (`en:fish`, `en:crustaceans`, `en:molluscs`) → `Vegetarian`.
   - `DietaryRestrictionEvaluator` supplements English keywords with Ukrainian stems across all 8 `DietaryRestriction` values as a fallback when `allergens` metadata is missing, while suppressing `LactoseFree`/`GlutenFree` keyword false positives on explicitly lactose-free (`безлактозн`, `без лактози`, `lactose-free`, `no-lactose`) or gluten-free (`безглютен`, `без глютену`, `gluten-free`, `no-gluten`) product names.

8. **Recipe Search by Ingredients**:
   - Accepts a comma-separated list of ingredients (`ingredients`, required, non-empty) and optional `limit` (`1..20`, default `10`).
   - Uses Spoonacular (`/recipes/findByIngredients`). In `OpenFoodFactsOnly` mode, returns `200 OK` with an empty array `[]`.

---

## 3. API Contract

### 3.1 `GET /api/v1/products/search`
Performs sequential aggregated product search (local DB first, then external API).

- **Method & Route**: `GET /api/v1/products/search`
- **Query Parameters**:
  - `query` (string, required, max 200 chars): Search term.
- **Responses**:
  - `200 OK`: Merged list of `ProductDto` (normalized per `100 g`, empty array `[]` if nothing found).
    ```json
    [
      {
        "id": "e832b8aa-62df-4235-a6e5-4f3b1451b695",
        "name": "Organic Greek Yogurt",
        "category": "Dairy",
        "calories": 59.0,
        "proteinGrams": 10.0,
        "fatGrams": 0.4,
        "carbsGrams": 3.6,
        "externalId": "spoonacular:12345",
        "source": "Spoonacular",
        "micronutrients": {
          "vitaminAMcg": 4.0,
          "vitaminCMg": 0.0,
          "vitaminDMcg": null,
          "vitaminB12Mcg": 0.75,
          "calciumMg": 110.0,
          "ironMg": 0.07,
          "potassiumMg": 141.0,
          "sodiumMg": 36.0
        }
      }
    ]
    ```
  - `400 Bad Request`: Empty/whitespace or overly long `query`.
  - `503 Service Unavailable` / `500 Internal Server Error`: External API failed/timed out and no local products matched (`code: "ExternalApiUnavailable"`).

---

### 3.2 `POST /api/v1/products/import`
Imports/caches an external product into the local `Products` table with `ExternalId` deduplication.

- **Method & Route**: `POST /api/v1/products/import`
- **Request Body**:
  ```json
  {
    "externalId": "spoonacular:12345",
    "source": "Spoonacular",
    "name": "Organic Greek Yogurt",
    "category": "Dairy",
    "calories": 59.0,
    "proteinGrams": 10.0,
    "fatGrams": 0.4,
    "carbsGrams": 3.6,
    "micronutrients": {
      "vitaminAMcg": 4.0,
      "vitaminCMg": 0.0,
      "vitaminDMcg": null,
      "vitaminB12Mcg": 0.75,
      "calciumMg": 110.0,
      "ironMg": 0.07,
      "potassiumMg": 141.0,
      "sodiumMg": 36.0
    }
  }
  ```
- **Responses**:
  - `201 Created`: Product imported and persisted locally with generated `id` (with `Location` header for `GET /api/v1/products/{id}`).
  - `200 OK`: Product already existed locally (matched by `externalId`).
  - `400 Bad Request`: Validation error.

---

### 3.3 `GET /api/v1/recipes/by-ingredients`
Searches recipes matching the provided ingredients.

- **Method & Route**: `GET /api/v1/recipes/by-ingredients`
- **Query Parameters**:
  - `ingredients` (string, required): Comma-separated ingredient names (e.g. `chicken,rice,tomato`).
  - `limit` (int, optional, default `10`, range `1..20`): Maximum number of recipes to return.
- **Responses**:
  - `200 OK`: Array of `RecipeDto` (or `[]` when no matches).
    ```json
    [
      {
        "externalId": "spoonacular:716429",
        "title": "Pasta with Garlic, Scallions, Cauliflower & Breadcrumbs",
        "imageUrl": "https://img.spoonacular.com/recipes/716429-312x231.jpg",
        "usedIngredients": ["garlic", "pasta"],
        "missedIngredients": ["cauliflower", "breadcrumbs"],
        "source": "Spoonacular"
      }
    ]
    ```
  - `400 Bad Request`: Missing/blank `ingredients` or `limit` out of `1..20`.
  - `503 Service Unavailable`: External recipe API failed or timed out (`code: "ExternalApiUnavailable"`).

---

## 4. Acceptance Criteria (Given-When-Then)

### Scenario 1: Sequential aggregated search without duplicates
- **Given** local DB contains `"Oatmeal"` and external API returns `"Oatmeal"` and `"Almond Milk"`
- **When** calling `GET /api/v1/products/search?query=oat`
- **Then** return `200 OK` with local `"Oatmeal"` first, followed by normalized `"Almond Milk"` (no duplicates).

### Scenario 2: Automatic fallback from Spoonacular to OpenFoodFacts
- **Given** `ProviderMode = SpoonacularWithFallback` and Spoonacular returns `402` / `429` or times out
- **When** calling `GET /api/v1/products/search?query=yogurt`
- **Then** adapter automatically queries OpenFoodFacts and returns normalized results with `source = "OpenFoodFacts"`.

### Scenario 3: Configurable local caching (`EnableLocalCaching`)
- **Given** `EnableLocalCaching = true`
- **When** an external product with `externalId = "off:123"` is returned by search
- **Then** it is saved once in `Products`; a subsequent search does not create a duplicate row.
- **Given** `EnableLocalCaching = false`
- **When** external products are returned by search
- **Then** no write to `Products` occurs.

### Scenario 4: Graceful degradation on external failure
- **Given** local DB contains matching products and external API times out after `3 s`
- **When** calling `GET /api/v1/products/search?query=chicken`
- **Then** return `200 OK` with the local products.

### Scenario 5: Empty result across both sources
- **Given** neither local DB nor external API has matches
- **When** calling `GET /api/v1/products/search?query=xyznonexistent`
- **Then** return `200 OK` with `[]`.

### Scenario 6: Aggressor-country and Russian-language filtering with UA/EU prioritization (`NTA-98`)
- **Given** OpenFoodFacts Search-a-licious returns a mix of Ukrainian (`482*`), European (`590*`/`400*`), Russian (`460*` even if mislabeled `en:japan` + `lang=en`), Belarusian (`481*`), and Russian-language (`lang=ru` or `[ыъэё]`) products
- **When** calling `OpenFoodFactsAdapter.SearchProductsAsync`
- **Then** all Russian, Belarusian, and Russian-language items are excluded, authentic Ukrainian products with multilingual tags (`en:ukrainian` + `en:russian`) are retained, and results are ordered Ukraine first, then Europe, then other allowed countries.

### Scenario 7: OpenFoodFacts allergen mapping & Ukrainian evaluator fallback (`NTA-100`)
- **Given** OpenFoodFacts returns a product with `allergens: ["en:milk"]` and `ingredients_analysis: ["en:non-vegan"]`, or an untagged Ukrainian product `"Молоко 2,5%"`
- **When** searching or importing the product for a user with `LactoseFree` or `Vegan` restrictions
- **Then** `RestrictedFor` is populated and persisted, `isRestricted` / `matchedRestrictions` reflect the user's restrictions, and `"Молоко безлактозне"` or `labels: ["en:no-lactose"]` does not trigger a false `LactoseFree` warning.

### Scenario 8: Explicit product import status codes and persistence (`NTA-91`)
- **Given** an external product with `externalId = "off:777"` does not yet exist locally (regardless of whether `EnableLocalCaching` is `true` or `false`)
- **When** calling `POST /api/v1/products/import`
- **Then** the product is persisted with a generated non-empty `id` and the endpoint returns `201 Created` with `Location` pointing to `GET /api/v1/products/{id}` and dietary restrictions evaluated.
- **When** calling `POST /api/v1/products/import` again with the same `externalId = "off:777"`
- **Then** no duplicate row is created and the endpoint returns `200 OK` with the existing local product.
