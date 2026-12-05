# Feature: Product Catalog: Validation, Search, and Retrieval by ID

## 1. Overview & User Story
- **Feature ID**: `NTA-57`
- **Module**: Products & Catalog
- **Target Audience**: All authenticated users tracking food items and nutritional intake.
- **User Story**: 
  > As a user, I want to search products by name, view a product card by its ID, and add new products with valid calorie data.

---

## 2. Business Rules & Logic

1. **Retrieval by ID**:
   - Given an ID, the system looks up the product in the database.
   - If found, returns the product data with HTTP 200 OK.
   - If not found or if the ID is invalid, returns HTTP 404 Not Found with error code `ProductNotFound` and an informative message.

2. **Creation & Validation**:
   - Product `name` is required, cannot be empty or whitespace-only, and cannot exceed 200 characters.
   - Product `category` is optional, and when provided cannot exceed 100 characters.
   - Nutrients (`calories`, `proteinGrams`, `fatGrams`, `carbsGrams`) must be non-negative (`>= 0`).
   - If any nutrient is negative (e.g., `calories < 0`), `name` is empty/invalid, or `category` exceeds 100 characters, return HTTP 400 Bad Request with error code and description.
   - Successfully created products are assigned a unique identifier (`Guid`) and returned with HTTP 201 Created and `Location` header pointing to the product URL.

3. **Search & Filtering**:
   - Query parameter `searchTerm` is optional.
   - Filtering is case-insensitive and matches substrings within the product name.
   - If `searchTerm` is empty or omitted, all products are returned.
   - If no products match, returns an empty array `[]` with HTTP 200 OK.

---

## 3. API Contract

### 3.1 `GET /api/v1/products`
Lists products with optional search query.

- **Method & Route**: `GET /api/v1/products`
- **Query Parameters**:
  - `searchTerm` (string, optional): Search substring to filter products by name (case-insensitive).
- **Responses**:
  - `200 OK`: Array of product items matching the search query (or all products if omitted).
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

### 3.2 `GET /api/v1/products/{id}`
Retrieves a single product card by its ID.

- **Method & Route**: `GET /api/v1/products/{id}`
- **Path Parameters**:
  - `id` (string/guid, required): Unique identifier of the product.
- **Responses**:
  - `200 OK`: Product data.
    ```json
    {
      "id": "e832b8aa-62df-4235-a6e5-4f3b1451b695",
      "name": "Oatmeal",
      "category": "Grains",
      "calories": 389.0,
      "proteinGrams": 16.9,
      "fatGrams": 6.9,
      "carbsGrams": 66.3
    }
    ```
  - `404 Not Found`: When product does not exist or ID is unknown.
    ```json
    {
      "code": "ProductNotFound",
      "message": "Product with ID '00000000-0000-0000-0000-000000000000' was not found."
    }
    ```

---

### 3.3 `POST /api/v1/products`
Creates a new product item with nutrient validation.

- **Method & Route**: `POST /api/v1/products`
- **Request Body**:
  ```json
  {
    "name": "Chicken Breast",
    "category": "Meat & Poultry",
    "calories": 165.0,
    "proteinGrams": 31.0,
    "fatGrams": 3.6,
    "carbsGrams": 0.0
  }
  ```
- **Responses**:
  - `201 Created`: Returns newly created product with generated `id` and `Location` header (`/api/v1/products/{id}`).
  ```json
  {
    "id": "f47ac10b-58cc-4372-a567-0e02b2c3d479",
    "name": "Chicken Breast",
    "category": "Meat & Poultry",
    "calories": 165.0,
    "proteinGrams": 31.0,
    "fatGrams": 3.6,
    "carbsGrams": 0.0
  }
  ```
  - `400 Bad Request`: Validation failure (empty/too-long name, category exceeding 100 characters, negative calories/protein/fat/carbs).
  ```json
  {
    "code": "Calories",
    "message": "Calories cannot be negative."
  }
  ```

---

## 4. Frontend Requirements (Angular)
- Real-time product search with debounce (300ms).
- Product details card displaying calories and macronutrient breakdown (P/F/C).
- Product creation form with immediate client-side validation for non-negative nutrient numbers and mandatory product name.
- Proper handling of `ProductNotFound` (empty/error state banner) and 400 Bad Request feedback.

---

## 5. Acceptance Criteria (Given-When-Then)

### Acceptance Criteria 1: Retrieval of existing product
- **Given** an existing `productId`
- **When** sending `GET /api/v1/products/{id}`
- **Then** return `200 OK` with product data.

### Acceptance Criteria 2: Retrieval of non-existent product
- **Given** a non-existent `productId`
- **When** sending `GET /api/v1/products/{id}`
- **Then** return `404 Not Found` with code `'ProductNotFound'`.

### Acceptance Criteria 3: Validation on product creation
- **Given** an attempt to create a product with an empty name or negative nutrients (`calories < 0`, `proteinGrams < 0`, `fatGrams < 0`, `carbsGrams < 0`)
- **When** calling `POST /api/v1/products`
- **Then** return `400 Bad Request`.

### Acceptance Criteria 4: Case-insensitive search
- **Given** a search query `searchTerm`
- **When** sending `GET /api/v1/products?searchTerm=...`
- **Then** return only matching products, case-insensitive.
