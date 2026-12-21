// The container registry the deploy workflow pushes to. Admin user off: the apps pull with their
// managed identities (AcrPull), and the workflow pushes as its OIDC identity (AcrPush).

param name string
param location string

@description('Principal ids allowed to pull (the apps\' identities).')
param pullPrincipalIds array = []

@description('Principal ids allowed to push (the deploy workflow\'s service principal).')
param pushPrincipalIds array = []

var acrPull = '7f951dda-4ed3-4680-a7ca-43fe172d538d'
var acrPush = '8311e382-0749-4cb8-b61a-304f252e45ec'

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: name
  location: location
  sku: { name: 'Basic' }
  properties: {
    adminUserEnabled: false
  }
}

resource pulls 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for id in pullPrincipalIds: {
  scope: registry
  name: guid(registry.id, id, acrPull)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPull)
    principalId: id
    principalType: 'ServicePrincipal'
  }
}]

resource pushes 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for id in pushPrincipalIds: {
  scope: registry
  name: guid(registry.id, id, acrPush)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPush)
    principalId: id
    principalType: 'ServicePrincipal'
  }
}]

output name string = registry.name
output loginServer string = registry.properties.loginServer
