[CmdletBinding()]
param(
    [string]$ResourceGroup = "rg-nutracking-demo",
    [switch]$Force,
    [switch]$Wait
)

$ErrorActionPreference = "Stop"

if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
    throw "Azure CLI ('az') is not installed."
}

& az account show --output none 2>$null
if ($LASTEXITCODE -ne 0) {
    throw "Not logged in to Azure CLI. Run 'az login' first."
}

$exists = (& az group exists --name $ResourceGroup -o tsv).Trim()
if ($exists -ne "true") {
    Write-Host "Resource Group '$ResourceGroup' does not exist. Nothing to delete." -ForegroundColor Yellow
    exit 0
}

if (-not $Force) {
    $confirm = Read-Host "Delete Resource Group '$ResourceGroup' and ALL resources inside it? Type 'yes' to confirm"
    if ($confirm -ne "yes") {
        Write-Host "Cancelled." -ForegroundColor Yellow
        exit 0
    }
}

Write-Host "Deleting Resource Group '$ResourceGroup'..." -ForegroundColor Cyan
if ($Wait) {
    & az group delete --name $ResourceGroup --yes
}
else {
    & az group delete --name $ResourceGroup --yes --no-wait
}

if ($LASTEXITCODE -ne 0) {
    throw "Failed to delete Resource Group '$ResourceGroup'."
}

if ($Wait) {
    Write-Host "Resource Group '$ResourceGroup' deleted." -ForegroundColor Green
}
else {
    Write-Host "Deletion of Resource Group '$ResourceGroup' initiated in the background." -ForegroundColor Green
}
