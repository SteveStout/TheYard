// The Foreman's model (ADR: The Foreman gets a model): one Microsoft Foundry resource of kind AIServices, one
// deployment of gpt-5-mini on Global Standard, the one role two identities hold on it, and a $5 budget on it alone.
// No key exists: local sign-in is off, so the only way in is a token for one of the two identities below.
//
// HOW THIS IS DEPLOYED. By hand, from a machine signed in as an owner, incremental mode always (infra/main.bicep's
// header says what complete mode deletes); read the what-if first:
//
//   az deployment group what-if -g RG-THEYARD-SS --mode Incremental -f infra/foundry.bicep -p alertEmail=<address>
//   az deployment group create  -g RG-THEYARD-SS --mode Incremental -f infra/foundry.bicep -p alertEmail=<address>
//
// The deploy identity cannot run it: it holds neither the right to create the account nor to assign a role.

@description('Where the resource lives. Global Standard serves from anywhere; only the resource\'s home is here.')
param location string = 'westus3'

@description('The account\'s name and its custom subdomain.')
param name string = 'foundry-theyard-ss'

@description('The deployment\'s capacity, in thousands of tokens a minute.')
param capacity int = 50

@description('The site\'s managed identity, id-theyard-ss: it runs the night.')
param sitePrincipalId string = 'dd34b0a6-4df7-4381-b6af-d1262a98f9ef'

@description('The deploy identity gha-theyard-deploy\'s service principal: it runs the eval.')
param deployPrincipalId string = 'a27f1c00-f587-4a3c-94b9-848b34cd9f5d'

@description('What the resource may cost in a month, in the billing currency.')
param budgetAmount int = 5

@description('The first day the budget counts from, the first of a month.')
param budgetStart string = '2026-12-01'

@description('The address the budget emails; passed at deploy time, never committed.')
param alertEmail string

// Cognitive Services OpenAI User: read deployments and call chat completions, nothing else.
var openAiUser = '5e0bd9bd-7b93-4f28-af87-19fc36ad61bd'

// #region foundry-account
resource account 'Microsoft.CognitiveServices/accounts@2025-06-01' = {
  name: name
  location: location
  kind: 'AIServices'
  sku: {
    name: 'S0'
  }
  properties: {
    customSubDomainName: name
    disableLocalAuth: true
    publicNetworkAccess: 'Enabled'
  }
}

resource deployment 'Microsoft.CognitiveServices/accounts/deployments@2025-06-01' = {
  parent: account
  name: 'foreman-mini'
  sku: {
    name: 'GlobalStandard'
    capacity: capacity
  }
  properties: {
    model: {
      format: 'OpenAI'
      name: 'gpt-5-mini'
      version: '2025-08-07'
    }
    versionUpgradeOption: 'NoAutoUpgrade'
  }
}
// #endregion foundry-account

// #region foundry-roles
resource siteRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: account
  name: guid(account.id, sitePrincipalId, openAiUser)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', openAiUser)
    principalId: sitePrincipalId
    principalType: 'ServicePrincipal'
  }
}

resource deployRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: account
  name: guid(account.id, deployPrincipalId, openAiUser)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', openAiUser)
    principalId: deployPrincipalId
    principalType: 'ServicePrincipal'
  }
}
// #endregion foundry-roles

// #region foundry-budget
resource budget 'Microsoft.Consumption/budgets@2023-05-01' = {
  name: 'budget-foundry-theyard-ss'
  properties: {
    category: 'Cost'
    amount: budgetAmount
    timeGrain: 'Monthly'
    timePeriod: {
      startDate: budgetStart
    }
    filter: {
      dimensions: {
        name: 'ResourceId'
        operator: 'In'
        values: [
          account.id
        ]
      }
    }
    notifications: {
      actual80: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 80
        thresholdType: 'Actual'
        contactEmails: [
          alertEmail
        ]
      }
      actual100: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 100
        thresholdType: 'Actual'
        contactEmails: [
          alertEmail
        ]
      }
    }
  }
}
// #endregion foundry-budget

output endpoint string = account.properties.endpoint
output deploymentName string = deployment.name
