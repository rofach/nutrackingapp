# Project Development Guidelines

This document outlines the development workflow, project standards, and repository structure for **NutritionTrackingApp**.

---

## 1. Documentation Structure

We maintain a clean separation between **technical guidelines** and **feature specifications**:

```text
├── docs/                 # Engineering rules, standards, and conventions
│   ├── git-commit-rules.md   # Conventional commit message formats
│   └── project-guidelines.md # Workflow, architectural layers, and team rules
│
└── specs/                # Spec-Driven Development (SDD) functional feature specs
    ├── README.md             # SDD lifecycle and spec template
    ├── 01-nutrition-goals-calculation.md
    ├── 02-products-catalog.md
    ├── 03-food-diary.md
    └── 04-water-tracking.md
```

- **`docs/`**: "How we work" (rules, conventions, dev tools).
- **`specs/`**: "What we build" (business logic, endpoints, DTO contracts, UI requirements).

---

## 2. Development Workflow (SDD)

1. **Spec First**: Always ensure the feature has an approved specification in `specs/XX-feature-name.md` before coding.
2. **Branching**:
   - `main`: Stable production branch.
   - `feat/<short-name>`: New feature branch (e.g. `feat/water-tracking`).
   - `fix/<short-name>`: Bug fix branch.
3. **Atomic Commits**: Follow [`docs/git-commit-rules.md`](./git-commit-rules.md).
4. **Backend Implementation**:
   - `Domain`: Pure entities and interfaces.
   - `Application`: Services, calculations, DTOs (no direct DB dependencies).
   - `Infrastructure`: EF Core, repositories, external APIs.
   - `Api`: Controllers, Swagger/Scalar, CORS.
5. **Testing**: Run `dotnet test` before pushing to ensure all calculations and logic pass.
6. **Frontend Integration**: Angular services consume endpoints adhering strictly to the JSON schema defined in the `specs/` file.

