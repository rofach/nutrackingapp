#!/usr/bin/env bash
set -euo pipefail

RESOURCE_GROUP="rg-nutracking-demo"
FORCE="false"
WAIT="false"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --resource-group|-g) RESOURCE_GROUP="$2"; shift 2 ;;
    --yes|-y|--force) FORCE="true"; shift ;;
    --wait) WAIT="true"; shift ;;
    *) echo "Unknown argument: $1" >&2; exit 1 ;;
  esac
done

if ! command -v az >/dev/null 2>&1; then
  echo "Azure CLI ('az') is not installed." >&2
  exit 1
fi

if ! az account show --output none 2>/dev/null; then
  echo "Not logged in to Azure CLI. Run 'az login' first." >&2
  exit 1
fi

if [[ "$(az group exists --name "$RESOURCE_GROUP" -o tsv)" != "true" ]]; then
  echo "Resource Group '${RESOURCE_GROUP}' does not exist. Nothing to delete."
  exit 0
fi

if [[ "$FORCE" != "true" ]]; then
  read -r -p "Delete Resource Group '${RESOURCE_GROUP}' and ALL resources inside it? Type 'yes' to confirm: " confirm
  if [[ "$confirm" != "yes" ]]; then
    echo "Cancelled."
    exit 0
  fi
fi

echo "Deleting Resource Group '${RESOURCE_GROUP}'..."
if [[ "$WAIT" == "true" ]]; then
  az group delete --name "$RESOURCE_GROUP" --yes
  echo "Resource Group '${RESOURCE_GROUP}' deleted."
else
  az group delete --name "$RESOURCE_GROUP" --yes --no-wait
  echo "Deletion of Resource Group '${RESOURCE_GROUP}' initiated in the background."
fi
