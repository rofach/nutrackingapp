# Spec-Driven Development (SDD) Guidelines

This repository follows a **Spec-Driven Development (SDD)** workflow. Every feature begins as a modular specification document before implementation in code. The specifications serve as the single source of truth for both the backend (ASP.NET Core Web API) and the frontend (Angular).

---

## 1. Feature Lifecycle

```mermaid
flowchart LR
    A["Draft Spec (.md)"] --> B["Review & Alignment"]
    B --> C["Contract Definition (API / DTO)"]
    C --> D["Implementation (Backend & Frontend)"]
    D --> E["Acceptance Verification (Tests)"]
    E --> F["Shipped & Maintained"]
```

1. **Draft Spec**: Create a new `.md` specification file in `specs/` using the standard template below.
2. **Review & Alignment**: Team reviews requirements, rules, formulas, and UI expectations.
3. **Contract Definition**: Define exact endpoints, HTTP methods, status codes, and request/response JSON schemas.
4. **Implementation**:
   - Backend: Domain entities -> Application services -> API controllers.
   - Frontend: Angular interfaces, services, and components.
5. **Acceptance Verification**: Verify against Acceptance Criteria via unit/integration tests.
6. **Maintenance**: Keep spec and code in sync in the same pull request.

---

## 2. Directory Structure

```text
specs/
├── README.md                      # Guidelines and conventions (this file)
└── 01-products-catalog.md         # Sample feature spec: Products Catalog
```

---

## 3. Standard Feature Spec Template

When introducing a new feature, follow this structure:

```markdown
# Feature: [Feature Name]

## 1. Overview & User Story
- **Feature ID**: [e.g. FEAT-01]
- **Target Audience**: [e.g. All authenticated users]
- **User Story**: As a [role], I want to [action], so that [business value / outcome].

## 2. Business Rules & Logic
- Formulas, thresholds, default values.
- Edge cases and validation constraints.

## 3. API Contract
- **Method & Route**: `HTTP_METHOD /api/v1/...`
- **Request Headers & Query Params**
- **Request Body (JSON Schema / Example)**
- **Response Body (JSON Example)**
- **HTTP Status Codes** (200, 201, 400, 404, 422, etc.)

## 4. Frontend Requirements (Angular)
- Inputs, components, client-side validations, UX states (loading, empty state, errors).

## 5. Acceptance Criteria (Given-When-Then)
- Scenario 1: Happy path
- Scenario 2: Validation failure / Edge case
```

---

## 4. Rules for Developers & AI Assistants

1. **Do not deviate from the contract**: Endpoint paths, property names (camelCase in JSON), and data types must match the specification.
2. **Update spec on change**: Never change business logic or API contracts without updating the corresponding spec file.
3. **Keep specs concise and actionable**: Avoid ambiguous prose; use concrete examples, tables, and acceptance criteria.
