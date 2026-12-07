# NutritionTrackingApp

Web application for tracking nutrition, calories, macronutrients, and daily calorie limits. Built with **Clean / Onion Architecture** and **Spec-Driven Development (SDD)**.

---

## Tech Stack & Tool Versions

| Tool / Package | Version | Purpose |
| :--- | :--- | :--- |
| **.NET SDK** | `10.0.x` | Platform|
| **ASP.NET Core Web API** | `.NET 10` | Controller-based REST API |
| **Entity Framework Core** | `.NET 10` | ORM for database access |
| **FluentValidation** | `12.x` | Request DTO validation |
| **Scalar.AspNetCore** | `2.20.0` | OpenAPI / interactive API docs |
| **xUnit** | `2.9.3` | Unit testing framework |
| **Moq** | `4.21.0` | Test doubles library|
| **coverlet.collector** | `6.0.4` | Code coverage collector |

---

## Environment Configuration (`.env`)

In `Development` mode, the API automatically loads environment variables from a `.env` file in the repository root (without requiring `dotnet user-secrets`). Real OS / Docker environment variables always take precedence over `.env`.

1. Copy the template file to `.env`:
   - **Windows (PowerShell)**: `Copy-Item .env.example .env`
   - **Linux / macOS**: `cp .env.example .env`
2. Optionally fill in API keys / secrets in `.env` (`.env` is git-ignored and must never be committed):
   - `ConnectionStrings__DefaultConnection` — SQL Server connection string (defaults to Windows LocalDB)
   - `Auth__Jwt__SecretKey` — JWT signing key (32+ characters)
   - `Auth__Google__ClientId` — Google OAuth 2.0 Web Client ID (optional, for Google Sign-In)
   - `ExternalFoodApis__ProviderMode` — `OpenFoodFactsOnly` (default), `SpoonacularWithFallback`, `SpoonacularOnly`, or `OpenFoodFactsWithFallback`
   - `ExternalFoodApis__Spoonacular__ApiKey` — Spoonacular API key (optional, required if using Spoonacular)
   - `MSSQL_SA_PASSWORD` — SQL Server `sa` password (for Docker Compose)

---

## Environment Setup & Commands

### Windows

```powershell
# 1. Verify installed .NET SDK (10.0+ required)
dotnet --version

# 2. Clone the repository and navigate to the project directory
git clone https://github.com/rofach/nutrackingapp.git
cd nutrackingapp

# 3. Create local .env from template
Copy-Item .env.example .env

# 4. Restore dependencies and build the solution
dotnet restore NutritionTrackingApp.sln
dotnet build NutritionTrackingApp.sln --no-restore

# 4. Run all tests
dotnet test NutritionTrackingApp.sln

# 5. Run a single isolated test by name
dotnet test NutritionTrackingApp.sln --filter "FullyQualifiedName~CalorieLimitMonitorTests.Evaluate_AtEightyPercentBoundary_ReturnsEightyPercentUsed"

# 6. Run tests with code coverage collection
dotnet test NutritionTrackingApp.sln --collect:"XPlat Code Coverage" --results-directory ./TestResults

# 7. Generate an HTML coverage report
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:"TestResults/**/coverage.cobertura.xml" -targetdir:"TestResults/html" -reporttypes:Html

# 8. Run the API locally (Scalar UI: http://localhost:5048/scalar/v1)
dotnet run --project src/NutritionTrackingApp.Api
```

### Linux

```bash
# 1. Verify installed .NET SDK (10.0+ required)
dotnet --version

# 2. Clone the repository and navigate to the project directory
git clone https://github.com/rofach/nutrackingapp.git
cd nutrackingapp

# 3. Create local .env from template
cp .env.example .env

# 4. Restore dependencies and build the solution
dotnet restore NutritionTrackingApp.sln
dotnet build NutritionTrackingApp.sln --no-restore

# 4. Run all tests
dotnet test NutritionTrackingApp.sln

# 5. Run a single isolated test by name
dotnet test NutritionTrackingApp.sln --filter "FullyQualifiedName~CalorieLimitMonitorTests.Evaluate_AtEightyPercentBoundary_ReturnsEightyPercentUsed"

# 6. Run tests with code coverage collection
dotnet test NutritionTrackingApp.sln --collect:"XPlat Code Coverage" --results-directory ./TestResults

# 7. Generate an HTML coverage report
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:"TestResults/**/coverage.cobertura.xml" -targetdir:"TestResults/html" -reporttypes:Html

# 8. Run the API locally (Scalar UI: http://localhost:5048/scalar/v1)
dotnet run --project src/NutritionTrackingApp.Api
```

---

## Azure Container Deployment (`infra/azure/`)

The repository includes idempotent Bicep templates and deployment scripts to run the full stack (**Azure Container Registry Basic**, **Azure SQL Database Basic**, and **Azure Container Apps** for `api` and `frontend`) on any Azure subscription. Container images are built in the cloud via `az acr build`, so local Docker Desktop is not required.

### Prerequisites
- [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) (`az`) installed
- Authenticated session: `az login` (and optionally `az account set --subscription "<SUBSCRIPTION_NAME_OR_ID>"`)
- Optional: copy `infra/azure/.env.azure.example` to `infra/azure/.env.azure` (git-ignored) to customize region, resource group, or secrets. If `SQL_ADMIN_PASSWORD` or `Auth__Jwt__SecretKey` are omitted, the deploy script generates strong random values automatically.

### Deploy (Windows PowerShell)

```powershell
az login
.\infra\azure\deploy.ps1
```

Optional parameters:
```powershell
.\infra\azure\deploy.ps1 -ResourceGroup rg-nutracking-demo -Location swedencentral -NamePrefix nutrack
```

### Deploy (Linux / macOS)

```bash
az login
chmod +x infra/azure/deploy.sh infra/azure/teardown.sh
./infra/azure/deploy.sh
```

### Teardown (Stop All Billing)

```powershell
# Windows PowerShell
.\infra\azure\teardown.ps1 -ResourceGroup rg-nutracking-demo
```

```bash
# Linux / macOS
./infra/azure/teardown.sh --resource-group rg-nutracking-demo
```
