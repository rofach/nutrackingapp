# Feature: Azure Container Deployment Scripts (NTA-103)

## 1. Overview & User Story
- **Feature ID**: `NTA-103`
- **Target Audience**: Developers and QA engineers deploying temporary or demo environments to Microsoft Azure.
- **User Story**: As a developer, I want idempotent infrastructure-as-code and deployment scripts for Microsoft Azure (Azure Container Apps, Azure Container Registry, Azure SQL Database), so that I can deploy and tear down the entire NutritionTrackingApp stack from any machine and any Azure subscription with minimal manual steps and controlled cost.

---

## 2. Infrastructure Architecture & Rules

### 2.1 Azure Resources (`infra/azure/main.bicep`)
- **Resource Group**: Created by the deployment script in the chosen region (default: `swedencentral`).
- **Azure Container Registry (ACR)**: `Basic` SKU (`adminUserEnabled: true` so deployments work under both `Owner` and `Contributor` RBAC roles without requiring `roleAssignments` permission).
- **Azure SQL Server & Database**: `Basic` SKU (5 DTU, 2 GB max size), database name `NutritionTrackingDb`, with firewall rule `AllowAzureServices` (`0.0.0.0` - `0.0.0.0`).
- **Log Analytics Workspace**: `PerGB2018` (free tier covers first 5 GB/month).
- **Azure Container Apps Environment**: Consumption workload profile.
- **Container App `api`**:
  - Image: `<acrLoginServer>/nutrition-api:<imageTag>`
  - External HTTPS ingress on target port `8080`
  - Scaling: `minReplicas: 0`, `maxReplicas: 2` (cost-optimized for dev/demo)
  - Health probe: `GET /health`
  - Secrets: `sql-connection-string`, `jwt-secret-key`, optional `google-client-id`, `google-client-secret`, `spoonacular-api-key`
  - Environment variables: `ASPNETCORE_ENVIRONMENT=Production`, `HttpsRedirection__Enabled=false`, `ExternalFoodApis__ProviderMode`, `Cors__AllowedOrigins__0`
- **Container App `frontend`**:
  - Image: `<acrLoginServer>/nutrition-frontend:<imageTag>`
  - External HTTPS ingress on target port `80`
  - Scaling: `minReplicas: 0`, `maxReplicas: 2`
  - Environment variables: `API_UPSTREAM_URL=https://<api-fqdn>` (proxied via Nginx `/api/` location with SNI enabled)
- **Future extensibility (`NTA-69`)**: Container Apps Environment supports adding an internal-ingress `ai-service` container app without changing the external network topology.

### 2.2 Backend Configuration Rules (`NutritionTrackingApp.Api`)
- **Configurable CORS**: `Program.cs` reads `Cors:AllowedOrigins` (string array) from configuration. When empty or missing, defaults to `["http://localhost:4200", "https://localhost:4200"]`.
- **Configurable HTTPS Redirection**: `Program.cs` reads `HttpsRedirection:Enabled` (boolean, default `true` in non-Development). When set to `false` (behind Azure Container Apps TLS-terminating ingress), `UseHttpsRedirection()` is skipped to prevent redirect warnings/loops.
- **Health Check Endpoint**: `GET /health` registered via ASP.NET Core `AddHealthChecks()` / `MapHealthChecks("/health")` returning HTTP `200 OK`.

### 2.3 Containerization Rules
- `src/NutritionTrackingApp.Api/Dockerfile`: Multi-stage build using `mcr.microsoft.com/dotnet/sdk:10.0` and `mcr.microsoft.com/dotnet/aspnet:10.0`, exposing port `8080`.
- `frontend/Dockerfile` + `frontend/nginx.conf.template`: Multi-stage build using `node:22-alpine` and `nginx:alpine`, serving Angular SPA with `try_files $uri $uri/ /index.html` and proxying `/api/` to `${API_UPSTREAM_URL}`.
- Images are built in the cloud via `az acr build`, so local Docker Desktop is not required.

### 2.4 Scripts & Portability
- `infra/azure/deploy.ps1` (Windows PowerShell 5.1+) and `infra/azure/deploy.sh` (Bash for Linux/macOS):
  - Account-agnostic: uses whichever subscription is active in `az login`.
  - Globally unique resource names derived from `uniqueString(resourceGroup().id)` / configurable prefix.
  - Idempotent: safe to re-run for updates.
  - No secrets committed to Git; secrets come from parameters, environment variables, or local git-ignored `.env.azure` / `.env` files.
- `infra/azure/teardown.ps1` and `infra/azure/teardown.sh`:
  - Deletes the Resource Group to stop all billing immediately.

---

## 3. API Contract
- **Method & Route**: `GET /health`
- **Authentication**: Anonymous
- **HTTP Status Codes**:
  - `200 OK` (`Healthy`) when the API process is running and ready.

---

## 4. Acceptance Criteria (Given-When-Then)
- **Scenario 1 (Deploy)**: Given a logged-in Azure CLI session (`az login`), when a developer runs `infra/azure/deploy.ps1` (or `deploy.sh`), then ACR, Azure SQL Database, and Azure Container Apps (`api` and `frontend`) are provisioned, Docker images are built in ACR, EF Core migrations and seeding execute on API startup, and both HTTPS URLs are printed.
- **Scenario 2 (Frontend-to-API Communication)**: Given the deployed Azure environment, when a user opens the `frontend` HTTPS URL, then SPA routes resolve properly and `/api/v1/*` requests succeed without CORS errors.
- **Scenario 3 (Teardown)**: Given a deployed Resource Group, when a developer runs `infra/azure/teardown.ps1` (or `teardown.sh`), then the Resource Group and all its Azure resources are deleted.
- **Scenario 4 (Autonomous Local Build & Tests)**: Given no Azure login or Docker daemon, when running `dotnet build` and `dotnet test`, then the solution compiles with zero errors and all unit/integration tests pass.
