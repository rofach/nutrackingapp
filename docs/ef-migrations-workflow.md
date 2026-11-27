# EF Core Migrations & Team Database Workflow

> **Target Audience**: Developers and AI coding assistants (Antigravity, Cursor, Copilot, Claude Code, etc.) making schema or persistence changes in `NutritionTrackingApp`.

---

## 1. Golden Rules (Mandatory)

1. **Never hand-edit generated files**: Do NOT manually edit `NutritionDbContextModelSnapshot.cs` or `*.Designer.cs`. Always let `dotnet ef` generate and update them.
2. **Never edit or delete merged migrations**: Once a migration is merged into `main`, treat it as immutable. To fix or adjust a merged schema, always create a new forward migration.
3. **One `IEntityTypeConfiguration<T>` per entity**: Place all table mappings, column constraints, string enum conversions, and indexes in `src/NutritionTrackingApp.Infrastructure/Data/Configurations/`. Do NOT add inline `modelBuilder.Entity<...>()` blocks to `NutritionDbContext.OnModelCreating`.
4. **Preserve Clean Architecture**: Keep all EF Core and SQL Server packages strictly inside `NutritionTrackingApp.Infrastructure` (and `Microsoft.EntityFrameworkCore.Design` in `NutritionTrackingApp.Api`). `Domain` and `Application` must have zero database provider dependencies.
5. **Keep tests autonomous**: Unit and integration tests in `tests/NutritionTrackingApp.Tests` must continue using isolated In-Memory databases (`UseInMemoryDatabase(Guid.NewGuid().ToString())`) so `dotnet test` passes on Windows, Linux, and macOS without a running SQL Server instance.
6. **One clean migration per feature PR**: Before opening or merging a PR, combine iterative local migrations into a single descriptive migration.

---

## 2. Standard EF Core Commands

All commands are run from the repository root (`NutritionTrackingApp.sln` directory).

### Prerequisites (one-time per machine)
```powershell
dotnet tool install --global dotnet-ef --version 10.0.*
```

### Add a new migration
```powershell
dotnet ef migrations add <MigrationName> `
  --project src/NutritionTrackingApp.Infrastructure `
  --startup-project src/NutritionTrackingApp.Api `
  --output-dir Migrations
```

### Apply migrations to local SQL Server (LocalDB)
```powershell
dotnet ef database update `
  --project src/NutritionTrackingApp.Infrastructure `
  --startup-project src/NutritionTrackingApp.Api
```
> Note: On API startup (`Program.cs`), pending migrations are also applied automatically when `dbContext.Database.IsRelational()` is `true`, followed by idempotent `DataSeeder.SeedAsync()`.

### Remove the last unmerged local migration
```powershell
dotnet ef migrations remove `
  --project src/NutritionTrackingApp.Infrastructure `
  --startup-project src/NutritionTrackingApp.Api
```

### Verify no unmigrated model changes remain
```powershell
dotnet ef migrations has-pending-model-changes `
  --project src/NutritionTrackingApp.Infrastructure `
  --startup-project src/NutritionTrackingApp.Api
```

---

## 3. Naming Conventions

- Use **PascalCase** describing the schema intent, not the Jira ticket number:
  - Good: `InitialCreate`, `AddWaterIntakeEntriesTable`, `AddWeightLogsTable`, `AddUserIdToFoodDiaryEntry`
  - Bad: `NTA63`, `FixDb`, `Update1`, `Migration2`
- Include the Jira key in the **git commit message**, not the migration class name:
  - Example: `feat(db): add water intake table migration (NTA-64)`

---

## 4. Standard Feature Workflow (Single Branch)

1. Sync your branch with the latest `main`:
   ```powershell
   git fetch origin
   git checkout -b feat/NTA-XX-short-description origin/main
   ```
2. Update Domain entity/enum (if needed) and create/update its `IEntityTypeConfiguration<T>` in `src/NutritionTrackingApp.Infrastructure/Data/Configurations/`.
3. Add `DbSet<T>` to `NutritionDbContext` (if adding a new aggregate/table).
4. Generate the migration with `dotnet ef migrations add <MigrationName> ...`.
5. **Inspect the generated `<timestamp>_<MigrationName>.cs`**:
   - Confirm `Up()` and `Down()` match your intended changes.
   - Verify string lengths (`nvarchar(...)`), enum string conversions, and indexes.
   - For unique indexes on nullable columns in SQL Server, ensure `.HasFilter("[ColumnName] IS NOT NULL")` is present.
6. Verify locally:
   - `dotnet build NutritionTrackingApp.sln`
   - `dotnet test NutritionTrackingApp.sln`
   - `dotnet ef database update ...` (when LocalDB / SQL Server is available locally).

---

## 5. Team Collaboration & Resolving Snapshot Merge Conflicts

When two teammates (or two AI sessions) create migrations on separate branches from the same `main` commit, the second branch to merge will hit a conflict in `NutritionDbContextModelSnapshot.cs` (or silently diverge from `main`'s model snapshot).

**NEVER manually merge `NutritionDbContextModelSnapshot.cs`. Follow this exact recovery procedure instead:**

### Step-by-step conflict resolution
1. If you already applied your branch's unmerged migration to your local SQL Server database, roll back to the last migration from `main` (or plan to recreate local dev DB in Step 6):
   ```powershell
   dotnet ef database update <LastMainMigrationName> `
     --project src/NutritionTrackingApp.Infrastructure `
     --startup-project src/NutritionTrackingApp.Api
   ```
2. Delete **only your branch's unmerged migration files** (`Migrations/<timestamp>_<YourMigration>.cs` and `Migrations/<timestamp>_<YourMigration>.Designer.cs`).
3. Bring in the latest `main` (`git merge origin/main` or `git rebase origin/main`) and take `main`'s version of `src/NutritionTrackingApp.Infrastructure/Migrations/NutritionDbContextModelSnapshot.cs`:
   - During `git merge origin/main`:
     ```powershell
     git checkout --theirs src/NutritionTrackingApp.Infrastructure/Migrations/NutritionDbContextModelSnapshot.cs
     ```
   - During `git rebase origin/main`:
     ```powershell
     git checkout --ours src/NutritionTrackingApp.Infrastructure/Migrations/NutritionDbContextModelSnapshot.cs
     ```
4. Regenerate your branch's migration cleanly on top of `main`:
   ```powershell
   dotnet ef migrations add <YourMigrationName> `
     --project src/NutritionTrackingApp.Infrastructure `
     --startup-project src/NutritionTrackingApp.Api `
     --output-dir Migrations
   ```
5. Verify there are no pending model changes and all tests pass:
   ```powershell
   dotnet ef migrations has-pending-model-changes `
     --project src/NutritionTrackingApp.Infrastructure `
     --startup-project src/NutritionTrackingApp.Api
   dotnet test NutritionTrackingApp.sln
   ```
6. Update your local SQL Server database:
   ```powershell
   dotnet ef database update `
     --project src/NutritionTrackingApp.Infrastructure `
     --startup-project src/NutritionTrackingApp.Api
   ```
   *(If local dev DB schema is out of sync due to an earlier unmerged migration, run `dotnet ef database drop --force --project src/NutritionTrackingApp.Infrastructure --startup-project src/NutritionTrackingApp.Api` and then `dotnet ef database update ...`.)*

---

## 6. Connection Strings & Secrets

- Default local connection string lives in `src/NutritionTrackingApp.Api/appsettings.json` using LocalDB:
  ```json
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=NutritionTrackingDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
  }
  ```
- For custom SQL Server instances (Docker, remote SQL Server, credentials), override via **User Secrets** or environment variable `ConnectionStrings__DefaultConnection` — **never commit passwords or personal server paths** into `appsettings.json` or `appsettings.Development.json`.

---

## 7. Pre-PR Checklist for Schema Changes

- [ ] Entity configuration uses `IEntityTypeConfiguration<T>` in `Infrastructure/Data/Configurations/`.
- [ ] Migration is placed in `src/NutritionTrackingApp.Infrastructure/Migrations/`.
- [ ] `Up()` and `Down()` methods were reviewed for unintended drops/renames.
- [ ] `dotnet ef migrations has-pending-model-changes` reports no pending changes.
- [ ] Only one clean migration is included for the feature branch (re-generated on top of latest `main` if `main` moved ahead).
- [ ] `dotnet build NutritionTrackingApp.sln` succeeds with 0 warnings and 0 errors.
- [ ] `dotnet test NutritionTrackingApp.sln` passes completely without a running SQL Server instance.
