# Feature: Products Catalog & Food Search

## 1. Overview & User Story
- **Feature ID**: `FEAT-02`
- **Module**: Products & Ingredients
- **User Story**: 
  > As a user, I want to search an existing food database by name or barcode, and also create my own custom products or recipes, so that I can easily log the food items I eat.

---

## 2. Business Rules & Logic

1. **Standard Serving**:
   - Nutritional values are normalized per `100g` standard base.
2. **Global vs. Custom Items**:
   - Global items (`isCustom = false`, `userId = null`) are shared across all users.
   - Custom items (`isCustom = true`, `userId = "..."`) are visible only to the author who created them.
3. **Search Behavior**:
   - Case-insensitive substring search matching product `name` or exact `barcode`.
4. **Validation Rules**:
   - Product `name` is required (max 200 characters).
   - Calories and macronutrient values cannot be negative.

---

## 3. API Contract

### 3.1 `GET /api/v1/products`
Lists products with optional search query and user filter.

- **Query Parameters**:
  - `searchTerm` (string, optional): Search term matching name or barcode.
  - `userId` (string, optional): Include custom items belonging to this user.

#### Response (`200 OK`)
```json
[
  {
    "id": "e832b8aa-62df-4235-a6e5-4f3b1451b695",
    "name": "Chicken Breast (Cooked, skinless)",
    "description": "Lean grilled chicken breast",
    "barcode": null,
    "category": "Meat & Poultry",
    "servingSizeGrams": 100.0,
    "calories": 165.0,
    "proteinGrams": 31.0,
    "fatGrams": 3.6,
    "carbsGrams": 0.0,
    "fiberGrams": 0.0,
    "isCustom": false,
    "userId": null
  }
]
```

---

### 3.2 `POST /api/v1/products`
Creates a custom food product.

#### Request Body
```json
{
  "name": "Homemade Protein Oatmeal",
  "description": "Oats with whey protein and almond milk",
  "barcode": null,
  "category": "Breakfast",
  "servingSizeGrams": 100.0,
  "calories": 250.0,
  "proteinGrams": 24.0,
  "fatGrams": 4.5,
  "carbsGrams": 28.0,
  "fiberGrams": 5.0,
  "userId": "user-uuid-123"
}
```

#### Response (`201 Created`)
Returns created product with generated `id`.

---

## 4. Frontend Requirements (Angular)

- **Components**:
  - `ProductSearchComponent`: Debounced search input (300ms) with autocomplete suggestions.
  - `ProductCardComponent`: Summary showing calories, protein, fat, and carbs badges.
  - `CreateProductModalComponent`: Form dialog to enter name, calories, macros, and serving size.
- **States**:
  - `LoadingSkeleton` during search.
  - `EmptyState` when no matching products are found with a prompt to "Create Custom Product".

---

## 5. Acceptance Criteria

- **Scenario 1: Search products by substring**
  - **Given** existing products including "Oatmeal" and "Chicken Breast"
  - **When** calling `GET /api/v1/products?searchTerm=oat`
  - **Then** only products containing "oat" (case-insensitive) are returned.

- **Scenario 2: Creating a custom product**
  - **Given** valid custom product data with a user ID
  - **When** calling `POST /api/v1/products`
  - **Then** response status is `201 Created`, `isCustom` is true, and the product is retrievable by ID.

