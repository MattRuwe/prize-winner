// Blob and queue storage. Shared-key access is off: everything reaches it through managed
// identities (and the developer through Entra, `az ... --auth-mode login`).

param name string
param location string

@description('Blob containers to create. data-protection-keys holds the web app\'s ASP.NET Core key ring, so cookies survive a new revision and work across replicas.')
param containers array = ['data-protection-keys']

@description('Queues to create.')
param queues array = []

@description('Principal ids given Storage Blob Data Contributor and Storage Queue Data Contributor.')
param dataContributorPrincipalIds array = []

@description('Principal ids given Storage Blob Data Owner (the Functions host\'s identity-based AzureWebJobsStorage needs it for its leases) and Storage Queue Data Contributor.')
param dataOwnerPrincipalIds array = []

var roles = {
  blobContributor: 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
  blobOwner: 'b7e6dc6d-f1e8-4753-8033-0f276bb0955b'
  queueContributor: '974c5e8b-45b9-4653-ba55-5f855dd0fb88'
}

resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: name
  location: location
  kind: 'StorageV2'
  sku: { name: 'Standard_LRS' }
  properties: {
    minimumTlsVersion: 'TLS1_2'
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
    supportsHttpsTrafficOnly: true
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource blobContainers 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = [for c in containers: {
  parent: blobService
  name: c
}]

resource queueService 'Microsoft.Storage/storageAccounts/queueServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource storageQueues 'Microsoft.Storage/storageAccounts/queueServices/queues@2023-05-01' = [for q in queues: {
  parent: queueService
  name: q
}]

resource contributorBlobs 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for id in dataContributorPrincipalIds: {
  scope: storage
  name: guid(storage.id, id, roles.blobContributor)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.blobContributor)
    principalId: id
    principalType: 'ServicePrincipal'
  }
}]

resource ownerBlobs 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for id in dataOwnerPrincipalIds: {
  scope: storage
  name: guid(storage.id, id, roles.blobOwner)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.blobOwner)
    principalId: id
    principalType: 'ServicePrincipal'
  }
}]

resource queueAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for id in concat(dataContributorPrincipalIds, dataOwnerPrincipalIds): {
  scope: storage
  name: guid(storage.id, id, roles.queueContributor)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.queueContributor)
    principalId: id
    principalType: 'ServicePrincipal'
  }
}]

output name string = storage.name
output blobEndpoint string = storage.properties.primaryEndpoints.blob
output queueEndpoint string = storage.properties.primaryEndpoints.queue
