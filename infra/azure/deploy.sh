#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/../.." && pwd)"

RESOURCE_GROUP=""
LOCATION=""
NAME_PREFIX=""
IMAGE_TAG=""
MIN_REPLICAS=""
SQL_ADMIN_LOGIN=""
SQL_ADMIN_PASSWORD=""
JWT_SECRET_KEY=""
ENV_FILE="${SCRIPT_DIR}/.env.azure"
SKIP_BUILD="false"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --resource-group|-g) RESOURCE_GROUP="$2"; shift 2 ;;
    --location|-l) LOCATION="$2"; shift 2 ;;
    --name-prefix) NAME_PREFIX="$2"; shift 2 ;;
    --image-tag) IMAGE_TAG="$2"; shift 2 ;;
    --min-replicas) MIN_REPLICAS="$2"; shift 2 ;;
    --sql-admin-login) SQL_ADMIN_LOGIN="$2"; shift 2 ;;
    --sql-admin-password) SQL_ADMIN_PASSWORD="$2"; shift 2 ;;
    --jwt-secret-key) JWT_SECRET_KEY="$2"; shift 2 ;;
    --env-file) ENV_FILE="$2"; shift 2 ;;
    --skip-build) SKIP_BUILD="true"; shift ;;
    *) echo "Unknown argument: $1" >&2; exit 1 ;;
  esac
done

load_env_file() {
  local file="$1"
  [[ -f "$file" ]] || return 0
  while IFS= read -r raw_line || [[ -n "$raw_line" ]]; do
    local line="${raw_line%$'\r'}"
    [[ -z "$line" || "$line" =~ ^[[:space:]]*# ]] && continue
    [[ "$line" != *=* ]] && continue
    local key="${line%%=*}"
    local val="${line#*=}"
    key="$(echo "$key" | xargs)"
    val="$(echo "$val" | sed -e 's/^"//' -e 's/"$//' -e "s/^'//" -e "s/'$//")"
    if [[ -z "${!key:-}" && -n "$val" ]]; then
      export "$key=$val"
    fi
  done < "$file"
}

gen_random() {
  local len="$1"
  LC_ALL=C tr -dc 'A-Za-z0-9' </dev/urandom | head -c "$len"
}

if ! command -v az >/dev/null 2>&1; then
  echo "Azure CLI ('az') is not installed. See https://learn.microsoft.com/cli/azure/install-azure-cli" >&2
  exit 1
fi

load_env_file "$ENV_FILE"
load_env_file "${REPO_ROOT}/.env"

RESOURCE_GROUP="${RESOURCE_GROUP:-${AZURE_RESOURCE_GROUP:-rg-nutracking-demo}}"
LOCATION="${LOCATION:-${AZURE_LOCATION:-swedencentral}}"
NAME_PREFIX="${NAME_PREFIX:-${AZURE_NAME_PREFIX:-nutrack}}"
MIN_REPLICAS="${MIN_REPLICAS:-${AZURE_MIN_REPLICAS:-0}}"
SQL_ADMIN_LOGIN="${SQL_ADMIN_LOGIN:-${SQL_ADMIN_LOGIN:-nutrackadmin}}"
SQL_ADMIN_PASSWORD="${SQL_ADMIN_PASSWORD:-}"
JWT_SECRET_KEY="${JWT_SECRET_KEY:-${Auth__Jwt__SecretKey:-}}"
GOOGLE_CLIENT_ID="${Auth__Google__ClientId:-}"
GOOGLE_CLIENT_SECRET="${Auth__Google__ClientSecret:-}"
ADMIN_EMAILS="${Auth__AdminEmails:-}"
PROVIDER_MODE="${ExternalFoodApis__ProviderMode:-OpenFoodFactsOnly}"
SPOONACULAR_API_KEY="${ExternalFoodApis__Spoonacular__ApiKey:-}"
AI_PROVIDER="${Ai__Provider:-Auto}"
AI_ENDPOINT="${Ai__Endpoint:-}"
AI_DEPLOYMENT_NAME="${Ai__DeploymentName:-}"
AI_API_KEY="${Ai__ApiKey:-}"

if [[ -z "$IMAGE_TAG" ]]; then
  GIT_SHA="$(git -C "$REPO_ROOT" rev-parse --short HEAD 2>/dev/null || true)"
  STAMP="$(date -u +%Y%m%d%H%M%S)"
  IMAGE_TAG="${GIT_SHA:+${GIT_SHA}-}${STAMP}"
fi

if [[ -z "$SQL_ADMIN_PASSWORD" ]]; then
  SQL_ADMIN_PASSWORD="Nt1!$(gen_random 20)"
  echo "[Info] Generated a random SQL admin password for this deployment."
fi

if [[ -z "$JWT_SECRET_KEY" || ${#JWT_SECRET_KEY} -lt 32 || "$JWT_SECRET_KEY" == DEV_ONLY_* ]]; then
  JWT_SECRET_KEY="$(gen_random 48)"
  echo "[Info] Generated a random 48-char JWT secret key for this deployment."
fi

echo "==> Checking Azure CLI authentication..."
if ! az account show --output none 2>/dev/null; then
  echo "Not logged in to Azure CLI. Run 'az login' first." >&2
  exit 1
fi
SUB_NAME="$(az account show --query name -o tsv)"
SUB_ID="$(az account show --query id -o tsv)"
echo "    Subscription: ${SUB_NAME} (${SUB_ID})"
echo "    Resource Group: ${RESOURCE_GROUP} | Region: ${LOCATION} | Tag: ${IMAGE_TAG}"

echo "==> Ensuring required Azure resource providers are registered..."
for ns in Microsoft.App Microsoft.ContainerRegistry Microsoft.OperationalInsights Microsoft.Sql; do
  state="$(az provider show --namespace "$ns" --query registrationState -o tsv 2>/dev/null || echo "")"
  if [[ "$state" != "Registered" ]]; then
    echo "    Registering ${ns}..."
    az provider register --namespace "$ns" --wait >/dev/null
  fi
done

echo "==> Step 1/4: Creating Resource Group '${RESOURCE_GROUP}'..."
az group create --name "$RESOURCE_GROUP" --location "$LOCATION" --output none

echo "==> Step 2/4: Provisioning Azure Container Registry..."
ACR_NAME="$(az deployment group create \
  --resource-group "$RESOURCE_GROUP" \
  --name "acr-deployment" \
  --template-file "${SCRIPT_DIR}/acr.bicep" \
  --parameters location="$LOCATION" namePrefix="$NAME_PREFIX" \
  --query "properties.outputs.acrName.value" \
  -o tsv)"
echo "    ACR ready: ${ACR_NAME}.azurecr.io"

if [[ "$SKIP_BUILD" != "true" ]]; then
  echo "==> Step 3/4: Building container images in Azure (az acr build)..."
  echo "    Building nutrition-api:${IMAGE_TAG}..."
  az acr build \
    --registry "$ACR_NAME" \
    --image "nutrition-api:${IMAGE_TAG}" \
    --file "${REPO_ROOT}/src/NutritionTrackingApp.Api/Dockerfile" \
    "$REPO_ROOT"

  echo "    Building nutrition-frontend:${IMAGE_TAG}..."
  az acr build \
    --registry "$ACR_NAME" \
    --image "nutrition-frontend:${IMAGE_TAG}" \
    --file "${REPO_ROOT}/frontend/Dockerfile" \
    "${REPO_ROOT}/frontend"
else
  echo "==> Step 3/4: Skipping image build (--skip-build)."
fi

echo "==> Step 4/4: Deploying Azure SQL Database and Azure Container Apps..."
az deployment group create \
  --resource-group "$RESOURCE_GROUP" \
  --name "app-deployment" \
  --template-file "${SCRIPT_DIR}/main.bicep" \
  --parameters \
    location="$LOCATION" \
    namePrefix="$NAME_PREFIX" \
    imageTag="$IMAGE_TAG" \
    minReplicas="$MIN_REPLICAS" \
    sqlAdminLogin="$SQL_ADMIN_LOGIN" \
    sqlAdminPassword="$SQL_ADMIN_PASSWORD" \
    jwtSecretKey="$JWT_SECRET_KEY" \
    externalFoodApiProviderMode="$PROVIDER_MODE" \
    googleClientId="$GOOGLE_CLIENT_ID" \
    googleClientSecret="$GOOGLE_CLIENT_SECRET" \
    adminEmails="$ADMIN_EMAILS" \
    spoonacularApiKey="$SPOONACULAR_API_KEY" \
    aiProvider="$AI_PROVIDER" \
    aiEndpoint="$AI_ENDPOINT" \
    aiDeploymentName="$AI_DEPLOYMENT_NAME" \
    aiApiKey="$AI_API_KEY" \
  --output none

FRONTEND_URL="$(az deployment group show -g "$RESOURCE_GROUP" -n "app-deployment" --query "properties.outputs.frontendUrl.value" -o tsv)"
API_URL="$(az deployment group show -g "$RESOURCE_GROUP" -n "app-deployment" --query "properties.outputs.apiUrl.value" -o tsv)"
HEALTH_URL="$(az deployment group show -g "$RESOURCE_GROUP" -n "app-deployment" --query "properties.outputs.apiHealthUrl.value" -o tsv)"
SQL_FQDN="$(az deployment group show -g "$RESOURCE_GROUP" -n "app-deployment" --query "properties.outputs.sqlServerFqdn.value" -o tsv)"

echo ""
echo "=========================================================="
echo " Deployment completed successfully!"
echo "=========================================================="
echo " Frontend URL : ${FRONTEND_URL}"
echo " API URL      : ${API_URL}"
echo " Health Check : ${HEALTH_URL}"
echo " SQL Server   : ${SQL_FQDN}"
echo " ACR Server   : ${ACR_NAME}.azurecr.io"
echo ""
echo " To stop all billing and delete all resources:"
echo "   ./infra/azure/teardown.sh --resource-group ${RESOURCE_GROUP}"
echo "=========================================================="
