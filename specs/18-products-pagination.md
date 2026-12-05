# Feature Spec: Products Catalog & Search Pagination (NTA-95)

## 1. Overview & User Story

- **Feature ID**: `NTA-95`
- **Module**: Products Catalog (`Application`, `Api`, `frontend/src/app/products/`, `frontend/src/app/food-diary/`)
- **Target Audience**: Authenticated users browsing large local and cached external product catalogs
- **User Story**:
  > Як користувач, я хочу переглядати каталог продуктів і результати пошуку сторінками (з вибором розміру сторінки та поступовим дозавантаженням у модалках), щоб інтерфейс залишався швидким і зручним навіть при великій кількості записів.

---

## 2. Business Rules & Logic

1. **Backward Compatibility**:
   - Existing `GET /api/v1/products` and `GET /api/v1/products/search` endpoints remain unchanged (`ProductDto[]`).
   - Pagination is introduced via `GET /api/v1/products/paged`.
2. **Paged Query Rules & Validation (`GetPagedProductsQueryDtoValidator`)**:
   - `page`: optional `int`, default `1`, must be `>= 1` (`"Page must be at least 1."`).
   - `pageSize`: optional `int`, default `12`, must be between `1` and `100` inclusive (`"Page size must be between 1 and 100."`).
   - `searchTerm`: optional `string?`, max `200` characters (`"Search term cannot exceed 200 characters."`).
   - `excludeRestricted`: optional `bool`, default `false`.
3. **Filtering & Slicing Order**:
   - Filter visible products (`IsVisibleToCurrentUser`), apply user dietary restrictions (`ApplyRestrictions`), and if `excludeRestricted == true`, filter out restricted products **before** computing `totalCount` and slicing `Items`.
   - `TotalPages = TotalCount == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize)`.
   - `HasPreviousPage = Page > 1 && TotalCount > 0`.
   - `HasNextPage = Page < TotalPages`.
   - If `Page > TotalPages` (or `TotalCount == 0`), `Items` is empty `[]` with `200 OK` and accurate metadata.
4. **Frontend Pagination UX**:
   - **Products Catalog (`/products`)**:
     - When `searchTerm` is empty or `"Тільки локальна БД"` is enabled, queries `GET /api/v1/products/paged` (server-side pagination) with selectable page size (`12`, `24`, `48`).
     - When unified dual-source search is active (non-empty query and `"Тільки локальна БД"` is off), paginates the deduplicated merged list on the client using the same page controls and resets to page `1` when query, filters, or page size change.
   - **Diary Entry Modal (`DiaryEntryModal`)**:
     - Loads products incrementally (`10` per page) and shows a `"Показати ще"` button whenever additional products are available (`hasNextPage`).

---

## 3. API Contract

### 3.1 `GET /api/v1/products/paged`

- **Query Parameters**:
  - `searchTerm` (`string?`, optional, max `200`)
  - `excludeRestricted` (`bool`, optional, default `false`)
  - `page` (`int`, optional, default `1`, `>= 1`)
  - `pageSize` (`int`, optional, default `12`, `1..100`)
- **Response (`200 OK`) — `PagedResultDto<ProductDto>`**:
  ```json
  {
    "items": [],
    "page": 1,
    "pageSize": 12,
    "totalCount": 35,
    "totalPages": 3,
    "hasNextPage": true,
    "hasPreviousPage": false
  }
  ```
- **Response (`400 Bad Request`)**:
  ```json
  {
    "code": "Page",
    "message": "Page must be at least 1."
  }
  ```

---

## 4. Acceptance Criteria (Given-When-Then)

1. **AC-1 (Paged Slice & Metadata)**: Given 25 visible products, when calling `GET /api/v1/products/paged?page=2&pageSize=10`, then `200 OK` returns `10` items with `totalCount = 25`, `totalPages = 3`, `hasPreviousPage = true`, `hasNextPage = true`.
2. **AC-2 (Post-Restriction Totals)**: Given `excludeRestricted = true`, `totalCount` and `totalPages` reflect only unrestricted products.
3. **AC-3 (Validation Error)**: Given `page = 0` or `pageSize = 101`, then `400 Bad Request` is returned with `{ code, message }`.
4. **AC-4 (Catalog & Modal Pagination)**: Changing pages or page size (`12/24/48`) in `/products` updates the displayed slice and range summary; clicking `"Показати ще"` in `DiaryEntryModal` appends the next batch without clearing selection.
