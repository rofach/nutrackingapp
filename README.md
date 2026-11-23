# NutritionTrackingApp

Web application for tracking nutrition, calories, macronutrients, and daily calorie limits. Built with **Clean / Onion Architecture** and **Spec-Driven Development (SDD)**.

---

## Tech Stack & Tool Versions

| Tool / Package | Version | Purpose |
| :--- | :--- | :--- |
| **.NET SDK** | `10.0.x` (or newer compatible, e.g. `11.0.100`) | Platform & C# compiler |
| **ASP.NET Core Web API** | `.NET 10` | Controller-based REST API |
| **Entity Framework Core** | `.NET 10` | ORM for database access |
| **FluentValidation** | `12.x` | Request DTO validation |
| **Scalar.AspNetCore** | `2.20.0` | OpenAPI / interactive API docs (`/scalar/v1`) |
| **xUnit** | `2.9.3` | Unit testing framework |
| **Moq** | `4.21.0` | Test doubles library (mock / stub) |
| **coverlet.collector** | `6.0.4` | Code coverage collector (Cobertura XML) |

---

## Environment Setup & Commands

All commands run from the command line without relying on an IDE.

### Windows (PowerShell)

```powershell
# 1. Verify installed .NET SDK (10.0+ required)
dotnet --version

# 2. Clone the repository and navigate to the project directory
git clone https://github.com/rofach/nutrackingapp.git
cd nutrackingapp

# 3. Restore dependencies and build the solution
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

### Linux / macOS (bash / zsh)

```bash
# 1. Verify installed .NET SDK (10.0+ required)
dotnet --version

# 2. Clone the repository and navigate to the project directory
git clone https://github.com/rofach/nutrackingapp.git
cd nutrackingapp

# 3. Restore dependencies and build the solution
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
