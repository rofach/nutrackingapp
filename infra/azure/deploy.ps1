[CmdletBinding()]
param(
    [string]$ResourceGroup = "",
    [string]$Location = "",
    [string]$NamePrefix = "",
    [string]$ImageTag = "",
    [int]$MinReplicas = -1,
    [string]$SqlAdminLogin = "",
    [string]$SqlAdminPassword = "",
    [string]$JwtSecretKey = "",
    [string]$EnvFile = "",
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$env:PYTHONUTF8 = "1"
$env:PYTHONIOENCODING = "utf-8"

function Import-DotEnvFile {
    param([string]$Path)
    $map = @{}
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        return $map
    }
    foreach ($rawLine in Get-Content -LiteralPath $Path -Encoding UTF8) {
        $line = $rawLine.Trim()
        if ([string]::IsNullOrWhiteSpace($line) -or $line.StartsWith("#")) {
            continue
        }
        $idx = $line.IndexOf("=")
        if ($idx -lt 1) {
            continue
        }
        $key = $line.Substring(0, $idx).Trim()
        $val = $line.Substring($idx + 1).Trim()
        if (($val.StartsWith('"') -and $val.EndsWith('"')) -or ($val.StartsWith("'") -and $val.EndsWith("'"))) {
            $val = $val.Substring(1, $val.Length - 2)
        }
        $map[$key] = $val
    }
    return $map
}

function Get-ConfigValue {
    param(
        [string]$ParamValue,
        [string]$Key,
        [hashtable]$AzureEnv,
        [hashtable]$RootEnv,
        [string]$DefaultValue = ""
    )
    if (-not [string]::IsNullOrWhiteSpace($ParamValue)) { return $ParamValue }
    $osVal = [Environment]::GetEnvironmentVariable($Key)
    if (-not [string]::IsNullOrWhiteSpace($osVal)) { return $osVal }
    if ($AzureEnv.ContainsKey($Key) -and -not [string]::IsNullOrWhiteSpace($AzureEnv[$Key])) { return $AzureEnv[$Key] }
    if ($RootEnv.ContainsKey($Key) -and -not [string]::IsNullOrWhiteSpace($RootEnv[$Key])) { return $RootEnv[$Key] }
    return $DefaultValue
}

function New-RandomSecret {
    param([int]$Length = 40, [switch]$SqlCompliant)
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"
        $bytes = New-Object byte[] $Length
        $rng.GetBytes($bytes)
        $sb = New-Object System.Text.StringBuilder
        for ($i = 0; $i -lt $Length; $i++) {
            [void]$sb.Append($chars[$bytes[$i] % $chars.Length])
        }
        $result = $sb.ToString()
        if ($SqlCompliant) {
            return "Nt1!" + $result
        }
        return $result
    }
    finally {
        $rng.Dispose()
    }
}

function Assert-LastExitCode {
    param([string]$StepName)
    if ($LASTEXITCODE -ne 0) {
        throw "Step '$StepName' failed with exit code $LASTEXITCODE."
    }
}

if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
    throw "Azure CLI ('az') is not installed. Install it from https://aka.ms/installazurecliwindows and try again."
}

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = (Resolve-Path (Join-Path $scriptDir "..\..")).Path
$azureEnvPath = if ([string]::IsNullOrWhiteSpace($EnvFile)) { Join-Path $scriptDir ".env.azure" } else { $EnvFile }
$rootEnvPath = Join-Path $repoRoot ".env"

$azureEnv = Import-DotEnvFile -Path $azureEnvPath
$rootEnv = Import-DotEnvFile -Path $rootEnvPath

$ResourceGroup = Get-ConfigValue -ParamValue $ResourceGroup -Key "AZURE_RESOURCE_GROUP" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue "rg-nutracking-demo"
$Location = Get-ConfigValue -ParamValue $Location -Key "AZURE_LOCATION" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue "swedencentral"
$NamePrefix = Get-ConfigValue -ParamValue $NamePrefix -Key "AZURE_NAME_PREFIX" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue "nutrack"
$SqlAdminLogin = Get-ConfigValue -ParamValue $SqlAdminLogin -Key "SQL_ADMIN_LOGIN" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue "nutrackadmin"
$SqlAdminPassword = Get-ConfigValue -ParamValue $SqlAdminPassword -Key "SQL_ADMIN_PASSWORD" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue ""
$JwtSecretKey = Get-ConfigValue -ParamValue $JwtSecretKey -Key "Auth__Jwt__SecretKey" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue ""
$GoogleClientId = Get-ConfigValue -ParamValue "" -Key "Auth__Google__ClientId" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue ""
$GoogleClientSecret = Get-ConfigValue -ParamValue "" -Key "Auth__Google__ClientSecret" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue ""
$AdminEmails = Get-ConfigValue -ParamValue "" -Key "Auth__AdminEmails" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue ""
$ProviderMode = Get-ConfigValue -ParamValue "" -Key "ExternalFoodApis__ProviderMode" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue "OpenFoodFactsOnly"
$SpoonacularApiKey = Get-ConfigValue -ParamValue "" -Key "ExternalFoodApis__Spoonacular__ApiKey" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue ""
$AiProvider = Get-ConfigValue -ParamValue "" -Key "Ai__Provider" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue "Auto"
$AiEndpoint = Get-ConfigValue -ParamValue "" -Key "Ai__Endpoint" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue ""
$AiDeploymentName = Get-ConfigValue -ParamValue "" -Key "Ai__DeploymentName" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue ""
$AiApiKey = Get-ConfigValue -ParamValue "" -Key "Ai__ApiKey" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue ""

if ($MinReplicas -lt 0) {
    $minReplicasRaw = Get-ConfigValue -ParamValue "" -Key "AZURE_MIN_REPLICAS" -AzureEnv $azureEnv -RootEnv $rootEnv -DefaultValue "0"
    $MinReplicas = [int]$minReplicasRaw
}

if ([string]::IsNullOrWhiteSpace($ImageTag)) {
    $gitSha = ""
    if (Get-Command git -ErrorAction SilentlyContinue) {
        $gitSha = (& git -C $repoRoot rev-parse --short HEAD 2>$null)
        if ($LASTEXITCODE -ne 0) { $gitSha = "" }
    }
    $stamp = (Get-Date).ToUniversalTime().ToString("yyyyMMddHHmmss")
    $ImageTag = if ([string]::IsNullOrWhiteSpace($gitSha)) { $stamp } else { "$gitSha-$stamp" }
}

if ([string]::IsNullOrWhiteSpace($SqlAdminPassword)) {
    $SqlAdminPassword = New-RandomSecret -Length 20 -SqlCompliant
    Write-Host "[Info] Generated a random SQL admin password for this deployment." -ForegroundColor Yellow
}

if ([string]::IsNullOrWhiteSpace($JwtSecretKey) -or $JwtSecretKey.Length -lt 32 -or $JwtSecretKey -like "DEV_ONLY_*") {
    $JwtSecretKey = New-RandomSecret -Length 48
    Write-Host "[Info] Generated a random 48-char JWT secret key for this deployment." -ForegroundColor Yellow
}

Write-Host "==> Checking Azure CLI authentication..." -ForegroundColor Cyan
$accountJson = & az account show -o json 2>$null
if ($LASTEXITCODE -ne 0) {
    throw "Not logged in to Azure CLI. Run 'az login' first."
}
$account = $accountJson | ConvertFrom-Json
Write-Host "    Subscription: $($account.name) ($($account.id))" -ForegroundColor Green
Write-Host "    Resource Group: $ResourceGroup | Region: $Location | Tag: $ImageTag" -ForegroundColor Green

Write-Host "==> Ensuring required Azure resource providers are registered..." -ForegroundColor Cyan
$providers = @("Microsoft.App", "Microsoft.ContainerRegistry", "Microsoft.OperationalInsights", "Microsoft.Sql")
foreach ($ns in $providers) {
    $state = (& az provider show --namespace $ns --query "registrationState" -o tsv 2>$null)
    if ($state -ne "Registered") {
        Write-Host "    Registering $ns..." -ForegroundColor Yellow
        & az provider register --namespace $ns --wait | Out-Null
        Assert-LastExitCode "register provider $ns"
    }
}

Write-Host "==> Step 1/4: Creating Resource Group '$ResourceGroup'..." -ForegroundColor Cyan
& az group create --name $ResourceGroup --location $Location --output none
Assert-LastExitCode "az group create"

Write-Host "==> Step 2/4: Provisioning Azure Container Registry..." -ForegroundColor Cyan
$acrOutputsJson = & az deployment group create `
    --resource-group $ResourceGroup `
    --name "acr-deployment" `
    --template-file (Join-Path $scriptDir "acr.bicep") `
    --parameters location=$Location namePrefix=$NamePrefix `
    --query "properties.outputs" `
    -o json
Assert-LastExitCode "acr.bicep deployment"
$acrOutputs = $acrOutputsJson | ConvertFrom-Json
$acrName = $acrOutputs.acrName.value
Write-Host "    ACR ready: $($acrOutputs.acrLoginServer.value)" -ForegroundColor Green

if (-not $SkipBuild) {
    Write-Host "==> Step 3/4: Building container images in Azure (az acr build)..." -ForegroundColor Cyan
    Write-Host "    Building nutrition-api:$ImageTag..." -ForegroundColor Cyan
    & az acr build `
        --registry $acrName `
        --image "nutrition-api:$ImageTag" `
        --file (Join-Path $repoRoot "src\NutritionTrackingApp.Api\Dockerfile") `
        $repoRoot
    Assert-LastExitCode "az acr build api"

    Write-Host "    Building nutrition-frontend:$ImageTag..." -ForegroundColor Cyan
    & az acr build `
        --registry $acrName `
        --image "nutrition-frontend:$ImageTag" `
        --file (Join-Path $repoRoot "frontend\Dockerfile") `
        (Join-Path $repoRoot "frontend")
    Assert-LastExitCode "az acr build frontend"
}
else {
    Write-Host "==> Step 3/4: Skipping image build (-SkipBuild)." -ForegroundColor Yellow
}

Write-Host "==> Step 4/4: Deploying Azure SQL Database and Azure Container Apps..." -ForegroundColor Cyan
$deployOutputsJson = & az deployment group create `
    --resource-group $ResourceGroup `
    --name "app-deployment" `
    --template-file (Join-Path $scriptDir "main.bicep") `
    --parameters `
        location=$Location `
        namePrefix=$NamePrefix `
        imageTag=$ImageTag `
        minReplicas=$MinReplicas `
        sqlAdminLogin=$SqlAdminLogin `
        sqlAdminPassword=$SqlAdminPassword `
        jwtSecretKey=$JwtSecretKey `
        externalFoodApiProviderMode=$ProviderMode `
        googleClientId=$GoogleClientId `
        googleClientSecret=$GoogleClientSecret `
        adminEmails=$AdminEmails `
        spoonacularApiKey=$SpoonacularApiKey `
        aiProvider=$AiProvider `
        aiEndpoint=$AiEndpoint `
        aiDeploymentName=$AiDeploymentName `
        aiApiKey=$AiApiKey `
    --query "properties.outputs" `
    -o json
Assert-LastExitCode "main.bicep deployment"
$deployOutputs = $deployOutputsJson | ConvertFrom-Json

Write-Host ""
Write-Host "==========================================================" -ForegroundColor Green
Write-Host " Deployment completed successfully!" -ForegroundColor Green
Write-Host "==========================================================" -ForegroundColor Green
Write-Host " Frontend URL : $($deployOutputs.frontendUrl.value)"
Write-Host " API URL      : $($deployOutputs.apiUrl.value)"
Write-Host " Health Check : $($deployOutputs.apiHealthUrl.value)"
Write-Host " SQL Server   : $($deployOutputs.sqlServerFqdn.value)"
Write-Host " ACR Server   : $($deployOutputs.acrLoginServer.value)"
Write-Host ""
Write-Host " To stop all billing and delete all resources:" -ForegroundColor Yellow
Write-Host "   .\infra\azure\teardown.ps1 -ResourceGroup $ResourceGroup"
Write-Host "==========================================================" -ForegroundColor Green
