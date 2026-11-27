# AI Assistant Instructions & Project Context

> **Target Audience**: AI coding assistants (Antigravity, Cursor, Copilot, Claude Code, etc.) working on this repository.

---

## 1. Project Overview & Tech Stack

- **Project Name**: `NutritionTrackingApp`
- **Domain**: Nutrition and fitness tracking application (food diary, water intake, weight progress, calorie/macro calculation).
- **Backend**: **.NET 10** (`C# 14`), **ASP.NET Core Web API** using **Controllers** (not Minimal APIs).
- **ORM / Database**: Entity Framework Core with **SQL Server** (`Microsoft.EntityFrameworkCore.SqlServer`) + Code-First Migrations in `Infrastructure/Migrations/`, and isolated In-Memory databases for `dotnet test`.
- **API Documentation**: Scalar UI (`/scalar/v1`) via built-in `Microsoft.AspNetCore.OpenApi`.
- **Frontend**: **Angular** (runs on `http://localhost:4200` with pre-configured CORS).
- **Unit Testing**: xUnit (`tests/NutritionTrackingApp.Tests`).

---

## 2. Architecture: Clean / Onion Architecture

The solution follows a strict Onion / Clean Architecture pattern:

```text
NutritionTrackingApp/
├── specs/                                # Functional feature specs (SDD)
├── docs/                                 # Engineering standards & commit rules
├── src/
│   ├── NutritionTrackingApp.Domain/      # Innermost layer: Entities, Enums, Interfaces
│   ├── NutritionTrackingApp.Application/ # Business logic: Services, DTOs, Calculations
│   ├── NutritionTrackingApp.Infrastructure/ # Persistence: EF Core DbContext, Repositories
│   └── NutritionTrackingApp.Api/         # Entry point: Controllers, DI, Middleware
└── tests/
    └── NutritionTrackingApp.Tests/       # Unit tests (xUnit)
```

### Architectural Constraints (IMPORTANT):
1. **NO CQRS / NO MediatR**: Do NOT introduce MediatR, CQRS handlers, or bloated UseCases abstractions. Use clean service interfaces and implementations in `NutritionTrackingApp.Application.Services`.
2. **Layer Dependencies**:
   - `Domain`: Has zero dependencies on other projects or EF Core.
   - `Application`: References only `Domain`.
   - `Infrastructure`: References `Application` and `Domain`.
   - `Api`: References `Application` and `Infrastructure` (for DI composition root).
3. **Enum Serialization**: All Enums are serialized as strings in JSON (`JsonStringEnumConverter`) for clean Angular integration.
4. **NO XML Documentation Comments**: Do NOT write XML documentation comments (`/// <summary>...`) on methods, classes, or endpoints unless explicitly requested. Write clean, self-documenting code without boilerplate comments.
5. **Clean / Thin Controllers**: Controllers must contain zero business logic or validation rules. They strictly receive HTTP requests, delegate immediately to Application services, and return the mapped result.
6. **Result Pattern for Error Handling**: Use `Result<T>` and `Result` (`NutritionTrackingApp.Domain.Common`) across all Application services. Do NOT throw exceptions for domain/validation/not-found outcomes. Return `Result.Failure(Error.Validation(...))` or `Result.Failure(Error.NotFound(...))`. Use `result.ToActionResult()` in controllers for consistent HTTP status codes.
7. **Positional Record DTOs**: Always define DTOs as immutable C# `record` types with primary constructor parameters (`public record SomeDto(string Name, double Value);`). Avoid mutable classes with `{ get; set; }` boilerplate for data transfer.
8. **Feature-based Folder Organization**: Structure and sort files (DTOs, Services, Repositories) into subfolders by domain feature (e.g. `NutritionGoals/`, `Products/`, `FoodDiary/`, `WaterTracking/`, `WeightTracking/`) to keep the codebase organized and navigable as it grows.
9. **FluentValidation for All Validations**: Always use **FluentValidation** (`AbstractValidator<TDto>`) for validating request DTOs — even for simple checks (e.g. required strings, non-negative numbers). Never write manual inline `if` checks in services or controllers. Validators reside alongside their DTOs in the feature folder. In services, validate via `IValidator<TDto>` and map failures into `Result.Failure(Error.Validation(error.PropertyName, error.ErrorMessage))`.

---

## 3. Spec-Driven Development (SDD) — Source of Truth

- **Always check `specs/` first**: Before writing or modifying any feature code, inspect the corresponding feature spec in `specs/`:
  - [`specs/README.md`](./specs/README.md) — SDD workflow and feature spec template.
  - [`specs/01-products-catalog.md`](./specs/01-products-catalog.md) — Sample feature: Product catalog and search.
- **Create Spec When Missing (`Spec First`)**: If no spec exists in `specs/` for a requested feature, create `specs/XX-feature-name.md` following the template in [`specs/README.md`](./specs/README.md) **before or alongside** implementing any feature code. Never implement a new feature without a corresponding spec file.
- **Contract Adherence**: API routes, query parameters, HTTP status codes, and JSON schemas must strictly follow the specification files.
- **Updating Specs**: If business logic or contracts change, update the corresponding file in `specs/`.
- **Do NOT Modify `docs/test-cases.md` Unasked**: Never edit, add entries to, or reorganize [`docs/test-cases.md`](./docs/test-cases.md) unless the user explicitly asks you to update test cases.
- **No Frontend (Angular) Tests**: Do NOT write or generate unit/component/e2e tests (`*.spec.ts`) for the Angular frontend unless explicitly requested (pass `--skip-tests` when using Angular CLI generators).
- **Strict Scope (No Unrequested Additions)**: Implement only what the user explicitly requested. Do NOT add extra endpoints, unrelated features, or unrelated refactoring. Minimal changes to shared code (DI, `ResultExtensions`, existing entities/configs) are allowed **only when strictly required** for the requested task to compile and work.

---

## 4. Database & EF Core Migrations Workflow

Whenever modifying Domain entities, `NutritionDbContext`, or table mappings, **strictly follow [`docs/ef-migrations-workflow.md`](./docs/ef-migrations-workflow.md)**:
- **Entity Mappings**: Always use `IEntityTypeConfiguration<T>` in `src/NutritionTrackingApp.Infrastructure/Data/Configurations/` (never inline mappings in `OnModelCreating`).
- **Migrations Location & Tooling**: Always generate migrations via `dotnet ef migrations add <PascalCaseName> --project src/NutritionTrackingApp.Infrastructure --startup-project src/NutritionTrackingApp.Api --output-dir Migrations`.
- **Immutability**: Never hand-edit `NutritionDbContextModelSnapshot.cs` or `*.Designer.cs`, and never modify/delete migrations already merged to `main`.
- **Merge Conflicts**: Never hand-merge `NutritionDbContextModelSnapshot.cs`. Remove your branch's unmerged migration, take `main`'s snapshot, and regenerate the migration cleanly on top of `main`.
- **Autonomous Tests**: Never require a live SQL Server instance for `dotnet test`; keep integration tests on isolated In-Memory databases.

---

## 5. Git Commit Standards

All commits, branches, and PR titles must follow **Conventional Commits** + Jira traceability as detailed in [`docs/git-commit-rules.md`](./docs/git-commit-rules.md):
- **Format**: `<type>: <short description> (NTA-X)` (include uppercase Jira key when tied to a story/task).
- **Style**: Imperative mood, lowercase description, no trailing period, under 72 chars. Do NOT mention `angular` in commit messages or scopes (use generic scopes like `frontend` or omit scope).
- **Examples**:
  - `feat: add water tracking endpoint (NTA-62)`
  - `fix: correct bmr multiplier for female (NTA-56)`
  - `docs: update food diary contract spec (NTA-58)`
  - `test: add unit test for macro scaling (NTA-58)`

---

## 6. Build & Test Commands

Always verify that the solution builds with zero errors and all tests pass before completing tasks:

```powershell
# Build solution
dotnet build NutritionTrackingApp.sln

# Run all unit tests
dotnet test NutritionTrackingApp.sln

# Run API locally
dotnet run --project src/NutritionTrackingApp.Api
```

