@description('Azure region for the Container Registry.')
param location string = resourceGroup().location

@description('Short lowercase alphanumeric prefix for resource naming (3-12 chars).')
@minLength(3)
@maxLength(12)
param namePrefix string = 'nutrack'

var uniqueSuffix = take(uniqueString(resourceGroup().id), 8)
var cleanPrefix = toLower(replace(replace(namePrefix, '-', ''), '_', ''))
var acrName = take('acr${cleanPrefix}${uniqueSuffix}', 50)

resource acr 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: acrName
  location: location
  sku: {
    name: 'Basic'
  }
  properties: {
    adminUserEnabled: true
  }
}

output acrName string = acr.name
output acrLoginServer string = acr.properties.loginServer
