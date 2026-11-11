# Feature Spec: Products Catalog (Sample Feature)

## 1. Overview & User Story
- **Feature ID**: `SAMPLE-01`
- **Module**: Products & Catalog
- **User Story**: 
  > As a user, I want to retrieve a list of food items and add new items to the catalog, so that food data is available for nutrition tracking.

---

## 2. Business Rules & Logic

1. **Validation**:
   - Product `name` is required and cannot be blank.
   - Nutrients (`calories`, `proteinGrams`, `fatGrams`, `carbsGrams`) must be non-negative.
2. **Search**:
   - Optional case-insensitive substring search by product name.

---

## 3. API Contract

### 3.1 `GET /api/v1/products`
Lists products with optional search query.

- **Query Parameters**:
  - `searchTerm` (string, optional): Filter by name substring.

#### Response (`200 OK`)
```json
[
  {
    "id": "e832b8aa-62df-4235-a6e5-4f3b1451b695",
    "name": "Oatmeal",
    "category": "Grains",
    "calories": 389.0,
    "proteinGrams": 16.9,
    "fatGrams": 6.9,
    "carbsGrams": 66.3
  }
]
```

---

### 3.2 `POST /api/v1/products`
Creates a new product item.

#### Request Body
```json
{
  "name": "Banana",
  "category": "Fruits",
  "calories": 89.0,
  "proteinGrams": 1.1,
  "fatGrams": 0.3,
  "carbsGrams": 22.8
}
```

#### Response (`201 Created`)
Returns created product with generated `id`.

---

## 4. Acceptance Criteria

- **Scenario 1: Happy path creation**
  - **Given** valid product data
  - **When** calling `POST /api/v1/products`
  - **Then** status is `201 Created` with non-empty `id`.

- **Scenario 2: Validation error on empty name**
  - **Given** product with empty name
  - **When** calling `POST /api/v1/products`
  - **Then** status is `400 BadRequest` with error code `InvalidName`.
