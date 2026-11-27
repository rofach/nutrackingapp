# Feature: Persistent Relational Database (SQL Server & EF Core Migrations)

## 1. Overview & User Story
- **Feature ID**: `NTA-63`
- **Module**: Infrastructure / Persistence
- **Target Audience**: Backend services, developers, and automated test suites.
- **User Story**:
  > As a user, I want my products and food diary entries to be persisted in a relational SQL Server database across API restarts, while keeping automated tests fast and self-contained without requiring an external database server.

---

## 2. Business Rules & Architecture Constraints

1. **Database Provider**:
   - Production and local development run against **Microsoft SQL Server** via `Microsoft.EntityFrameworkCore.SqlServer`.
   - Connection string is configured under `ConnectionStrings:DefaultConnection` in `appsettings.json` (defaulting to LocalDB `(localdb)\mssqllocaldb` for local development) and can be overridden via `appsettings.Development.json`, User Secrets, or environment variables (`ConnectionStrings__DefaultConnection`).
   - If `ConnectionStrings:DefaultConnection` is missing or empty, DI registration fails fast with an `InvalidOperationException`.

2. **Clean Architecture Isolation**:
   - All database provider packages, EF Core entity configurations (`IEntityTypeConfiguration<T>`), `NutritionDbContext`, and `Migrations/` live strictly inside `NutritionTrackingApp.Infrastructure`.
   - `NutritionTrackingApp.Api` owns configuration (`appsettings.json`), startup migration execution (`MigrateAsync()`), and `Microsoft.EntityFrameworkCore.Design` for EF Core CLI tooling.
   - `NutritionTrackingApp.Domain` and `NutritionTrackingApp.Application` have **zero** dependencies on EF Core or SQL Server.

3. **Entity Configurations & Indexes**:
   - **`Products` (`ProductConfiguration`)**:
     - Primary key: `Id` (`uniqueidentifier`).
     - `Name`: required, `nvarchar(200)`, indexed (`IX_Products_Name`).
     - `Category`: optional, `nvarchar(100)`.
     - `ExternalId`: optional, `nvarchar(200)`, filtered unique index (`IX_Products_ExternalId`, `[ExternalId] IS NOT NULL`).
     - `Source`: stored as string (`nvarchar(32)`), required.
     - `Micronutrients`: owned entity type (`OwnsOne`) mapped as nullable columns on `Products`.
     - `CreatedAt`: required; `UpdatedAt`: nullable.
   - **`FoodDiaryEntries` (`FoodDiaryEntryConfiguration`)**:
     - Primary key: `Id` (`uniqueidentifier`).
     - `ProductId`: required, indexed (`IX_FoodDiaryEntries_ProductId`).
     - `ProductName`: required, `nvarchar(200)`.
     - `Date`: required (`date`), indexed (`IX_FoodDiaryEntries_Date`).
     - `MealType`: stored as string (`nvarchar(20)`), required.
     - Composite index on `(Date, MealType)` (`IX_FoodDiaryEntries_Date_MealType`) for sorted daily diary queries.
     - `CreatedAt`: required; `UpdatedAt`: nullable.

4. **Migrations & Startup Seeding**:
   - Schema changes are managed via EF Core Code-First migrations in `src/NutritionTrackingApp.Infrastructure/Migrations/`.
   - On API startup, when the configured database is relational (`Database.IsRelational()`), pending migrations are applied automatically via `Database.MigrateAsync()`, followed by idempotent `DataSeeder.SeedAsync()`.

5. **Autonomous Test Execution**:
   - Integration tests in `tests/NutritionTrackingApp.Tests` use an isolated EF Core In-Memory database (`UseInMemoryDatabase(Guid.NewGuid().ToString())`) per test instance.
   - Running `dotnet test NutritionTrackingApp.sln` must succeed completely offline without a running SQL Server instance on Windows, Linux, and macOS.

---

## 3. Configuration Contract

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=NutritionTrackingDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  }
}
```

---

## 4. Acceptance Criteria (Given-When-Then)

- **Scenario 1: Persistence across API restarts**
  - **Given** the API is started against SQL Server with `InitialCreate` migration applied
  - **When** a product or food diary entry is created and the API process is restarted
  - **Then** the previously created data is still returned by subsequent GET requests and seed data is not duplicated.

- **Scenario 2: Autonomous test execution**
  - **Given** an environment without a running SQL Server instance (e.g., CI on Linux/macOS)
  - **When** `dotnet test NutritionTrackingApp.sln` is executed
  - **Then** all unit and integration tests pass using isolated In-Memory databases.

- **Scenario 3: Missing connection string fails fast**
  - **Given** `ConnectionStrings:DefaultConnection` is absent or blank
  - **When** `AddInfrastructureServices` is invoked
  - **Then** an `InvalidOperationException` is thrown with a clear configuration message.
