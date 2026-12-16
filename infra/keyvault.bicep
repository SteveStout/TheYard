// The one Key Vault for every app secret of the site and the job hunt's Function (ADR-072, the addendum on the
// vault). Each app's settings hold a reference, @Microsoft.KeyVault(VaultName=...;SecretName=...), and App Service
// resolves it as the app's own user-assigned identity; the value is in the vault and nowhere else.
//
// What it holds, and nothing else:
//   - the vault: standard tier, Azure RBAC for data access (no access policies), soft delete kept 90 days;
//   - "Key Vault Secrets User" on the vault for each principal it is given, the role that reads a secret's value
//     and nothing wider. The site's identity comes from main.bicep, the Function's from jobhunt.bicep through
//     keyvault-jobhunt.bicep.
//
// Purge protection is never named here: turning it on cannot be undone, so it is a choice of its own, not a default.
// Public network access stays on: the Flex Consumption Function and the App Service here have no virtual network.
//
// HOW THIS IS DEPLOYED. Incremental mode, always, into RG-THEYARD-SS (main.bicep calls it as a module):
//
//   az deployment group create -g RG-THEYARD-SS --mode Incremental -f infra/keyvault.bicep -p readerPrincipalIds='["<id>"]'
//
// Secrets are never written by this template. A value is set with az keyvault secret set, piped, never echoed.

@description('The vault\'s name, globally unique. One vault for both apps.')
param vaultName string = 'kv-theyard-ss'

@description('Region. centralus, beside the Function; the site in westus3 reads it across regions, a few calls at start.')
param location string = 'centralus'

@description('Principals given Key Vault Secrets User on the vault: each app\'s user-assigned identity.')
param readerPrincipalIds array = []

var secretsUser = '4633458b-17de-408a-b874-0445c86b69e6'
var tags = { owner: 'SS', lane: 'keyvault' }

resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: vaultName
  location: location
  tags: tags
  properties: {
    tenantId: subscription().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 90
    publicNetworkAccess: 'Enabled'
  }
}

resource readers 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for principalId in readerPrincipalIds: {
    name: guid(vault.id, principalId, secretsUser)
    scope: vault
    properties: {
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', secretsUser)
      principalId: principalId
      principalType: 'ServicePrincipal'
    }
  }
]

output vaultName string = vault.name
output vaultUri string = vault.properties.vaultUri
