// Azure SQL with Entra-only authentication: no SQL logins, no passwords anywhere. The server's
// administrator is an Entra group (tools/azure-bootstrap.sh creates it and adds the apps' managed
// identities and the maintainer). The apps connect with
//   Authentication=Active Directory Managed Identity; User Id=<identity client id>
// and the web app applies migrations at startup, which needs the DDL rights the group gives it.
//
// Tighter, when the project grows: keep only the maintainer in the admin group, and create a
// contained user per identity with the roles it needs:
//   CREATE USER [<identity name>] FROM EXTERNAL PROVIDER; ALTER ROLE db_owner ADD MEMBER [...];

param serverName string
param databaseName string
param location string

@description('Display name of the Entra group that administers the server.')
param adminGroupName string

@description('Object id of that group.')
param adminGroupObjectId string

@description('Database SKU. Basic is 5 DTU and cheapest; S0 (10 DTU) is a common first upgrade.')
param skuName string = 'Basic'

param skuTier string = 'Basic'

resource server 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: serverName
  location: location
  properties: {
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      login: adminGroupName
      sid: adminGroupObjectId
      principalType: 'Group'
      tenantId: tenant().tenantId
    }
  }
}

// Container Apps without a VNet reach SQL as an Azure service. A developer's machine needs its own
// rule, which tools/backup-prod.sh --open-firewall adds for the length of a copy.
resource allowAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: server
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource database 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: server
  name: databaseName
  location: location
  sku: {
    name: skuName
    tier: skuTier
  }
  properties: {
    requestedBackupStorageRedundancy: 'Local'
  }
}

output serverName string = server.name
output serverFqdn string = server.properties.fullyQualifiedDomainName
output databaseName string = database.name
