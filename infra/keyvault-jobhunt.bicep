// The job hunt's side of the one vault (infra/keyvault.bicep), deployed by infra/jobhunt.bicep as a module into the
// vault's resource group: the Function's identity reads secrets, and the share's connection string is written from
// the account key at deploy time, so the vault's copy follows the key whenever the template runs. The key is a
// secure parameter here and never a value in the repository (ADR-072, the addendum on the vault).

@description('The vault, by name, in this resource group.')
param vaultName string

@description('The Function identity\'s principal id, given Key Vault Secrets User on the vault.')
param principalId string

@description('The jobhunt share\'s connection string, built from the account key by jobhunt.bicep.')
@secure()
param shareConnection string

var secretsUser = '4633458b-17de-408a-b874-0445c86b69e6'

resource vault 'Microsoft.KeyVault/vaults@2023-07-01' existing = {
  name: vaultName
}

resource reader 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(vault.id, principalId, secretsUser)
  scope: vault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', secretsUser)
    principalId: principalId
    principalType: 'ServicePrincipal'
  }
}

resource shareSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: vault
  name: 'jobhunt-storage-connection'
  properties: {
    value: shareConnection
    contentType: 'Azure Files connection string for the jobhunt share'
  }
}
