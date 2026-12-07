@description('Azure region for all resources.')
param location string = resourceGroup().location

@description('Short lowercase alphanumeric prefix for resource naming (3-12 chars).')
@minLength(3)
@maxLength(12)
param namePrefix string = 'nutrack'

@description('Container image tag to deploy from ACR.')
param imageTag string = 'latest'

@description('Minimum number of replicas for Container Apps (0 scales to zero when idle).')
@minValue(0)
@maxValue(2)
param minReplicas int = 0

@description('SQL Server administrator login.')
param sqlAdminLogin string = 'nutrackadmin'

@secure()
@description('SQL Server administrator password.')
param sqlAdminPassword string

@secure()
@description('JWT signing key (at least 32 characters).')
param jwtSecretKey string

@description('External food API provider mode.')
@allowed([
  'OpenFoodFactsOnly'
  'SpoonacularWithFallback'
  'SpoonacularOnly'
  'OpenFoodFactsWithFallback'
])
param externalFoodApiProviderMode string = 'OpenFoodFactsOnly'

@secure()
@description('Optional Google OAuth Client ID.')
param googleClientId string = ''

@secure()
@description('Optional Google OAuth Client Secret.')
param googleClientSecret string = ''

@description('Optional comma-separated list of admin emails automatically granted Admin role.')
param adminEmails string = ''

@secure()
@description('Optional Spoonacular API key.')
param spoonacularApiKey string = ''

@description('AI assistant provider mode.')
@allowed([
  'Auto'
  'AzureOpenAI'
  'Mock'
])
param aiProvider string = 'Auto'

@description('Optional Azure OpenAI resource endpoint.')
param aiEndpoint string = ''

@description('Optional Azure OpenAI deployment name.')
param aiDeploymentName string = ''

@secure()
@description('Optional Azure OpenAI API key.')
param aiApiKey string = ''

var uniqueSuffix = take(uniqueString(resourceGroup().id), 8)
var cleanPrefix = toLower(replace(replace(namePrefix, '-', ''), '_', ''))

var acrName = take('acr${cleanPrefix}${uniqueSuffix}', 50)
var sqlServerName = take('sql-${cleanPrefix}-${uniqueSuffix}', 63)
var sqlDatabaseName = 'NutritionTrackingDb'
var logAnalyticsName = take('log-${cleanPrefix}-${uniqueSuffix}', 63)
var containerAppsEnvName = take('cae-${cleanPrefix}-${uniqueSuffix}', 60)
var apiAppName = take('${cleanPrefix}-api', 32)
var frontendAppName = take('${cleanPrefix}-web', 32)

resource acr 'Microsoft.ContainerRegistry/registries@2023-07-01' existing = {
  name: acrName
}

var acrCredentials = acr.listCredentials()

resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: sqlServerName
  location: location
  properties: {
    administratorLogin: sqlAdminLogin
    administratorLoginPassword: sqlAdminPassword
    version: '12.0'
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }
}

resource sqlFirewallAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sqlServer
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource sqlDatabase 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: sqlDatabaseName
  location: location
  sku: {
    name: 'Basic'
    tier: 'Basic'
    capacity: 5
  }
  properties: {
    collation: 'SQL_Latin1_General_CP1_CI_AS'
    maxSizeBytes: 2147483648
  }
}

resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: logAnalyticsName
  location: location
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
  }
}

resource containerAppsEnv 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: containerAppsEnvName
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logAnalytics.properties.customerId
        sharedKey: logAnalytics.listKeys().primarySharedKey
      }
    }
  }
}

var sqlConnectionString = 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Initial Catalog=${sqlDatabaseName};Persist Security Info=False;User ID=${sqlAdminLogin};Password=${sqlAdminPassword};MultipleActiveResultSets=True;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;'
var frontendExpectedOrigin = 'https://${frontendAppName}.${containerAppsEnv.properties.defaultDomain}'

var baseApiSecrets = [
  {
    name: 'acr-password'
    value: acrCredentials.passwords[0].value
  }
  {
    name: 'sql-connection-string'
    value: sqlConnectionString
  }
  {
    name: 'jwt-secret-key'
    value: jwtSecretKey
  }
]

var optionalGoogleClientIdSecret = !empty(googleClientId)
  ? [
      {
        name: 'google-client-id'
        value: googleClientId
      }
    ]
  : []

var optionalGoogleClientSecretSecret = !empty(googleClientSecret)
  ? [
      {
        name: 'google-client-secret'
        value: googleClientSecret
      }
    ]
  : []

var optionalSpoonacularSecret = !empty(spoonacularApiKey)
  ? [
      {
        name: 'spoonacular-api-key'
        value: spoonacularApiKey
      }
    ]
  : []

var optionalAiApiKeySecret = !empty(aiApiKey)
  ? [
      {
        name: 'ai-api-key'
        value: aiApiKey
      }
    ]
  : []

var apiSecrets = concat(
  baseApiSecrets,
  optionalGoogleClientIdSecret,
  optionalGoogleClientSecretSecret,
  optionalSpoonacularSecret,
  optionalAiApiKeySecret
)

var baseApiEnv = [
  {
    name: 'ASPNETCORE_ENVIRONMENT'
    value: 'Production'
  }
  {
    name: 'HttpsRedirection__Enabled'
    value: 'false'
  }
  {
    name: 'ConnectionStrings__DefaultConnection'
    secretRef: 'sql-connection-string'
  }
  {
    name: 'Auth__Jwt__SecretKey'
    secretRef: 'jwt-secret-key'
  }
  {
    name: 'ExternalFoodApis__ProviderMode'
    value: externalFoodApiProviderMode
  }
  {
    name: 'Cors__AllowedOrigins__0'
    value: frontendExpectedOrigin
  }
  {
    name: 'Ai__Provider'
    value: aiProvider
  }
]

var optionalGoogleClientIdEnv = !empty(googleClientId)
  ? [
      {
        name: 'Auth__Google__ClientId'
        secretRef: 'google-client-id'
      }
    ]
  : []

var optionalGoogleClientSecretEnv = !empty(googleClientSecret)
  ? [
      {
        name: 'Auth__Google__ClientSecret'
        secretRef: 'google-client-secret'
      }
    ]
  : []

var optionalSpoonacularEnv = !empty(spoonacularApiKey)
  ? [
      {
        name: 'ExternalFoodApis__Spoonacular__ApiKey'
        secretRef: 'spoonacular-api-key'
      }
    ]
  : []

var optionalAiEndpointEnv = !empty(aiEndpoint)
  ? [
      {
        name: 'Ai__Endpoint'
        value: aiEndpoint
      }
    ]
  : []

var optionalAiDeploymentNameEnv = !empty(aiDeploymentName)
  ? [
      {
        name: 'Ai__DeploymentName'
        value: aiDeploymentName
      }
    ]
  : []

var optionalAiApiKeyEnv = !empty(aiApiKey)
  ? [
      {
        name: 'Ai__ApiKey'
        secretRef: 'ai-api-key'
      }
    ]
  : []

var optionalAdminEmailsEnv = !empty(adminEmails)
  ? [
      {
        name: 'Auth__AdminEmails'
        value: adminEmails
      }
    ]
  : []

var apiEnv = concat(
  baseApiEnv,
  optionalGoogleClientIdEnv,
  optionalGoogleClientSecretEnv,
  optionalSpoonacularEnv,
  optionalAiEndpointEnv,
  optionalAiDeploymentNameEnv,
  optionalAiApiKeyEnv,
  optionalAdminEmailsEnv
)

resource apiApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: apiAppName
  location: location
  dependsOn: [
    sqlDatabase
    sqlFirewallAzure
  ]
  properties: {
    managedEnvironmentId: containerAppsEnv.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
      }
      registries: [
        {
          server: acr.properties.loginServer
          username: acrCredentials.username
          passwordSecretRef: 'acr-password'
        }
      ]
      secrets: apiSecrets
    }
    template: {
      containers: [
        {
          name: 'api'
          image: '${acr.properties.loginServer}/nutrition-api:${imageTag}'
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: apiEnv
          probes: [
            {
              type: 'Startup'
              httpGet: {
                path: '/health'
                port: 8080
              }
              initialDelaySeconds: 10
              periodSeconds: 5
              failureThreshold: 12
            }
            {
              type: 'Readiness'
              httpGet: {
                path: '/health'
                port: 8080
              }
              periodSeconds: 15
              failureThreshold: 3
            }
          ]
        }
      ]
      scale: {
        minReplicas: minReplicas
        maxReplicas: 2
      }
    }
  }
}

resource frontendApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: frontendAppName
  location: location
  properties: {
    managedEnvironmentId: containerAppsEnv.id
    configuration: {
      ingress: {
        external: true
        targetPort: 80
        transport: 'auto'
        allowInsecure: false
      }
      registries: [
        {
          server: acr.properties.loginServer
          username: acrCredentials.username
          passwordSecretRef: 'acr-password'
        }
      ]
      secrets: [
        {
          name: 'acr-password'
          value: acrCredentials.passwords[0].value
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'frontend'
          image: '${acr.properties.loginServer}/nutrition-frontend:${imageTag}'
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            {
              name: 'API_UPSTREAM_URL'
              value: 'https://${apiApp.properties.configuration.ingress.fqdn}'
            }
          ]
        }
      ]
      scale: {
        minReplicas: minReplicas
        maxReplicas: 2
      }
    }
  }
}

output frontendUrl string = 'https://${frontendApp.properties.configuration.ingress.fqdn}'
output apiUrl string = 'https://${apiApp.properties.configuration.ingress.fqdn}'
output apiHealthUrl string = 'https://${apiApp.properties.configuration.ingress.fqdn}/health'
output acrLoginServer string = acr.properties.loginServer
output sqlServerFqdn string = sqlServer.properties.fullyQualifiedDomainName
output containerAppsEnvironmentName string = containerAppsEnv.name
