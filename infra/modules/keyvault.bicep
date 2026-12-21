// Key Vault for the app's own secrets (third-party API keys and the like). RBAC, not access
// policies. The apps read through their managed identities (Key Vault Secrets User); the maintainer
// manages secrets (Key Vault Secrets Officer: Owner on the subscription doesn't include data actions
// on an RBAC vault). The web app loads every secret as configuration, with `--` standing for `:`
// (a secret named Email--ApiKey is Email:ApiKey).

param name string
param location string

@description('Principal ids that read secrets (the apps\' identities).')
param readerPrincipalIds array = []

@description('Object id of the maintainer, who manages secrets. Empty skips the assignment.')
param maintainerObjectId string = ''

@description('Service principals that manage secrets too (an ephemeral environment\'s deployer writes its password).')
param officerPrincipalIds array = []

@description('Production: 90-day soft delete and purge protection. Ephemeral: 7 days and none, so `down` can purge it and the name can be reused.')
param production bool = true

var secretsUser = '4633458b-17de-408a-b874-0445c86b69e6'
var secretsOfficer = 'b86a8fe4-44ce-4948-aee5-eccb2c155cd7'

resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: name
  location: location
  properties: {
    sku: {
      family: 'A'
      name: 'standard'
    }
    tenantId: tenant().tenantId
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: production ? 90 : 7
    // Production: a deleted vault (or secret) can't be purged before its retention ends. The cost is
    // that the vault's name can't be reused for 90 days after deleting it. Purge protection can't be
    // turned off once on, and `null` (not false) is how a template leaves it off.
    enablePurgeProtection: production ? true : null
  }
}

resource readers 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for id in readerPrincipalIds: {
  scope: vault
  name: guid(vault.id, id, secretsUser)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', secretsUser)
    principalId: id
    principalType: 'ServicePrincipal'
  }
}]

resource maintainer 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(maintainerObjectId)) {
  scope: vault
  name: guid(vault.id, maintainerObjectId, secretsOfficer)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', secretsOfficer)
    principalId: maintainerObjectId
    principalType: 'User'
  }
}

resource officers 'Microsoft.Authorization/roleAssignments@2022-04-01' = [for id in officerPrincipalIds: {
  scope: vault
  name: guid(vault.id, id, secretsOfficer)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', secretsOfficer)
    principalId: id
    principalType: 'ServicePrincipal'
  }
}]

output name string = vault.name
output uri string = vault.properties.vaultUri
