// The job hunt, cloud native (mentor\PROMPT-JOBHUNT-CLOUD-NATIVE.md in Steve's
// job-hunt folder). Not part of TheYard's site: it shares the repository so the
// nightly workflow and its Function live beside the rest of his Azure work, and
// it deploys to its own resource group, RG-JOBHUNT-SS, never to RG-THEYARD-SS.
//
// What it holds, and nothing else:
//   - the storage account and the jobhunt share (the job-hunt folder, in Azure),
//     soft delete kept 14 days; the daily snapshot is taken by the Function;
//   - the Function app on Flex Consumption and its plan;
//   - Application Insights (appi-jobhunt-ss) on TheYard's Log Analytics workspace;
//   - one user-assigned identity with four roles: Storage File Data SMB Share
//     Contributor on the share; Storage Blob Data Owner and Storage Table Data
//     Contributor on the account, which the host and the deployment container
//     are reached with; and Key Vault Secrets User on the one vault
//     (keyvault-jobhunt.bicep). functions/jobhunt/role-check.ps1 reads its
//     assignments and fails on any other.
//
// The Function's secrets are Key Vault references (ADR-072, the addendum on the
// vault): no app setting holds an account key or a token. The host's storage
// and the deployment container are reached as the identity; the share, which
// Azure Files serves to the SDK by connection string, has its connection string
// in the vault, written there from the account key by this template.
//
// HOW THIS IS DEPLOYED. Incremental mode, always:
//
//   az deployment group create -g RG-JOBHUNT-SS --mode Incremental -f infra/jobhunt.bicep

@description('Region. centralus: closest Azure region to Saint Charles, and Flex Consumption is offered there (read with az functionapp list-flexconsumption-locations on 2026-10-20).')
param location string = 'centralus'

@description('Storage account name, globally unique, lowercase')
param storageName string = 'stjobhuntss'

@description('Function app name')
param functionAppName string = 'func-jobhunt-ss'

@description('The share holding the job-hunt folder')
param shareName string = 'jobhunt'

@description('The Log Analytics workspace the job hunt\'s Application Insights writes to: TheYard\'s, so one workspace holds both.')
param logWorkspaceId string = '/subscriptions/df3b718c-6d99-4904-8102-6f865941f640/resourceGroups/RG-THEYARD-SS/providers/Microsoft.OperationalInsights/workspaces/log-theyard-ss'

var smbShareContributor = '0c867c2a-1d8c-454a-a3db-ab2ea1bdc8bb'
var blobDataContributor = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
// The host's two documented roles on its own storage account when AzureWebJobsStorage is an identity connection
// (Microsoft Learn, "Create a function app that connects to Azure services using identities"): Blob Data Owner, which
// covers the deployment container's Blob Data Contributor too, and Table Data Contributor for the host's diagnostic events.
var blobDataOwner = 'b7e6dc6d-f1e8-4753-8033-0f276bb0955b'
var tableDataContributor = '0a9a7e1f-b9d0-4cc4-a60d-0319b160aaa3'
var deployContainer = 'deploy'
var tags = { owner: 'SS', lane: 'jobhunt-cloud-native' }

resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: storageName
  location: location
  tags: tags
  kind: 'StorageV2'
  sku: { name: 'Standard_LRS' }
  properties: {
    minimumTlsVersion: 'TLS1_2'
    allowBlobPublicAccess: false
    supportsHttpsTrafficOnly: true
  }
}

resource fileService 'Microsoft.Storage/storageAccounts/fileServices@2023-05-01' = {
  parent: storage
  name: 'default'
  properties: {
    shareDeleteRetentionPolicy: { enabled: true, days: 14 }
  }
}

resource share 'Microsoft.Storage/storageAccounts/fileServices/shares@2023-05-01' = {
  parent: fileService
  name: shareName
  properties: {
    shareQuota: 100
    // Transaction optimized, not Hot (2026-10-24): the share is small and busy, so the bill is its
    // transactions, which cost about a fifth of Hot's here; the gigabytes cost a little more.
    accessTier: 'TransactionOptimized'
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource deploy 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobService
  name: deployContainer
}

// The blog's pictures (ADR-113, the addendum on where the pictures live): private, read and written only by
// TheYard's web identity, which serves them from the site's own address with a year's cache.
resource blogContainer 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobService
  name: 'blog'
  properties: {
    publicAccess: 'None'
    metadata: { purpose: 'the blog\'s pictures, served at /blog/images/<hash>' }
  }
}

// The hook for a cap on the pictures: a lifecycle rule that is off until a cap is chosen.
resource lifecycle 'Microsoft.Storage/storageAccounts/managementPolicies@2023-05-01' = {
  parent: storage
  name: 'default'
  properties: {
    policy: {
      rules: [
        {
          enabled: false
          name: 'blog-cap-hook'
          type: 'Lifecycle'
          definition: {
            actions: { baseBlob: { delete: { daysAfterModificationGreaterThan: 36500 } } }
            filters: { blobTypes: [ 'blockBlob' ], prefixMatch: [ 'blog/' ] }
          }
        }
      ]
    }
  }
}

@description('TheYard web identity (id-theyard-ss) principal id, which writes the blog pictures; empty leaves the grant out.')
param siteIdentityPrincipalId string = ''

resource blogWriter 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(siteIdentityPrincipalId)) {
  name: guid(blogContainer.id, siteIdentityPrincipalId, blobDataContributor)
  scope: blogContainer
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', blobDataContributor)
    principalId: siteIdentityPrincipalId
    principalType: 'ServicePrincipal'
  }
}

resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-jobhunt-ss'
  location: location
  tags: tags
}

resource shareRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(share.id, identity.id, smbShareContributor)
  scope: share
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', smbShareContributor)
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource hostBlobRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storage.id, identity.id, blobDataOwner)
  scope: storage
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', blobDataOwner)
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource hostTableRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storage.id, identity.id, tableDataContributor)
  scope: storage
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', tableDataContributor)
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// The one vault (infra/keyvault.bicep) lives in TheYard's resource group; the Function's identity reads its secrets,
// and the share's connection string is written there from the account key, so a redeploy keeps the two in step.
@description('The one Key Vault every app secret lives in (infra/keyvault.bicep).')
param vaultName string = 'kv-theyard-ss'

@description('The vault\'s resource group.')
param vaultGroup string = 'RG-THEYARD-SS'

module vaultAccess 'keyvault-jobhunt.bicep' = {
  name: 'jobhunt-vault-access'
  scope: resourceGroup(vaultGroup)
  params: {
    vaultName: vaultName
    principalId: identity.properties.principalId
    shareConnection: storageConnection
  }
}

// The Function's telemetry: every function's invocations, failures and logs, in TheYard's workspace.
resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: 'appi-jobhunt-ss'
  location: location
  tags: tags
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logWorkspaceId
  }
}

resource plan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: 'plan-jobhunt-ss'
  location: location
  tags: tags
  kind: 'functionapp'
  sku: { tier: 'FlexConsumption', name: 'FC1' }
  properties: { reserved: true }
}

var storageConnection = 'DefaultEndpointsProtocol=https;AccountName=${storage.name};AccountKey=${storage.listKeys().keys[0].value};EndpointSuffix=${environment().suffixes.storage}'

// The job hunt's schemas live in the site's database, beside its tables: the Function
// signs in as its own identity, whose database user may touch the campaign, card and jobhunt schemas only, so the
// connection string names the identity's client id and holds no secret.
@description('The site\'s logical server (infra/main.bicep).')
param campaignSqlServer string = 'sql-theyard-ss-westus3'
@description('The site\'s database, which holds the job hunt\'s schemas.')
param campaignSqlDatabase string = 'sqldb-theyard-ss-basic'
var campaignSql = 'Server=tcp:${campaignSqlServer}${environment().suffixes.sqlServerHostname},1433;Initial Catalog=${campaignSqlDatabase};Encrypt=True;TrustServerCertificate=False;Authentication=Active Directory Managed Identity;User Id=${identity.properties.clientId};'

resource app 'Microsoft.Web/sites@2024-04-01' = {
  name: functionAppName
  location: location
  tags: tags
  kind: 'functionapp,linux'
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${identity.id}': {} }
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    // The identity every @Microsoft.KeyVault reference below is resolved as; without it a user-assigned app's
    // references read as their own text.
    keyVaultReferenceIdentity: identity.id
    functionAppConfig: {
      deployment: {
        storage: {
          type: 'blobContainer'
          value: '${storage.properties.primaryEndpoints.blob}${deployContainer}'
          authentication: {
            type: 'UserAssignedIdentity'
            userAssignedIdentityResourceId: identity.id
          }
        }
      }
      scaleAndConcurrency: { maximumInstanceCount: 40, instanceMemoryMB: 512 }
      runtime: { name: 'dotnet-isolated', version: '11.0' }
    }
    // #region jobhunt-settings
    // This list REPLACES the app's settings on every deploy of this template: a setting that is on
    // in Azure and missing here is off after the next deploy. functions/jobhunt.Tests holds the
    // list to every name the Function reads, and MERGER and both dispatches to 'on' as they run
    // (ADR: The tracker merger runs in Azure).
    siteConfig: {
      appSettings: [
        // The host's storage as the identity, no key (Microsoft Learn, "App settings reference for Azure Functions").
        { name: 'AzureWebJobsStorage__accountName', value: storage.name }
        { name: 'AzureWebJobsStorage__credential', value: 'managedidentity' }
        { name: 'AzureWebJobsStorage__clientId', value: identity.properties.clientId }
        // Every secret is a reference to the one vault (ADR-072, the addendum on the vault), so a redeploy keeps them
        // all; a reference the platform cannot resolve reads as unset in the worker (functions/jobhunt/VaultReferences.cs).
        { name: 'JOBHUNT_SHARE_CONNECTION', value: '@Microsoft.KeyVault(VaultName=${vaultName};SecretName=jobhunt-storage-connection)' }
        { name: 'GMAIL_CLIENT_ID', value: '@Microsoft.KeyVault(VaultName=${vaultName};SecretName=gmail-client-id)' }
        { name: 'GMAIL_CLIENT_SECRET', value: '@Microsoft.KeyVault(VaultName=${vaultName};SecretName=gmail-client-secret)' }
        { name: 'GMAIL_REFRESH_TOKEN', value: '@Microsoft.KeyVault(VaultName=${vaultName};SecretName=gmail-refresh-token)' }
        { name: 'NIGHTLY_GITHUB_TOKEN', value: '@Microsoft.KeyVault(VaultName=${vaultName};SecretName=nightly-github-token)' }
        { name: 'HUNTER_KEY', value: '@Microsoft.KeyVault(VaultName=${vaultName};SecretName=hunter-key)' }
        // The Google search finder's key: unset until the secret exists, which the finder reads as off.
        { name: 'SERPAPI_KEY', value: '@Microsoft.KeyVault(VaultName=${vaultName};SecretName=serpapi-key)' }
        { name: 'JOBHUNT_SHARE_NAME', value: shareName }
        // Application Insights for every function in the app (the host reads it; no code does).
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
        // The 4:00 AM reply lane and the four-hour records run, both on in Azure. NIGHTLY_GITHUB_TOKEN
        // is the vault reference above.
        { name: 'NIGHTLY_DISPATCH', value: 'on' }
        { name: 'BOOKKEEPING_DISPATCH', value: 'on' }
        { name: 'NIGHTLY_REPO', value: 'SteveStout/TheYard' }
        // The tracker merger: the only writer of Job_Hunt_Tracker.csv and its moved-out file on the
        // share. 'off' hands the tracker back to the laptop's merger (the roll back in the record).
        { name: 'MERGER', value: 'on' }
        // The shared .md files' appends, on since the cutover: the same Merger is their one writer. 'off'
        // hands them back to the laptop's merger (-AppendsOnly), with the two switches in its scripts.
        { name: 'APPENDS', value: 'on' }
        // The tracker's SQL copy (PROMPT-JOBHUNT-TRACKER-SQL, functions/jobhunt/Merger.cs): 'import' copies the CSV into
        // jobhunt.Tracker once, when the copy is empty, and checks it byte for byte; 'on' copies the rows that changed
        // after every merge and checks the whole file on the first pass of each Central day; anything else is off. The
        // CSV stays the master either way.
        { name: 'TRACKER_SQL', value: 'on' }
        // The Sheet mirror (functions/JobHunt.Application/Features/Sheet): 'shadow' writes its plan to the share and adds
        // nothing; 'on' appends the master's missing rows to the Sheet and checks the read-back; anything else is off.
        // On since 12/1 (Steve 11:51 CST: "On and make sure no bugs"): the mirror is the only writer of
        // new rows to Sheet1, so a redeploy keeps it on. The Google client and its refresh token are vault references
        // above; the Sheet's id is set out of band.
        { name: 'SHEET_MIRROR', value: 'on' }
        // The watch (functions/jobhunt/WatchTimer.cs, at 13, 28, 43 and 58 past): 'shadow' reads every test's real source and
        // writes J:\dispatch\WATCH.md, healing nothing; 'on' also runs the heal ladder; anything else is off.
        { name: 'WATCH', value: 'shadow' }
        // The 30-minute inbox pass (functions/jobhunt/AtsSweepTimer.cs, at 20 and 50 past each hour), three parts.
        // The ATS sweep (functions/JobHunt.Application/Features/Ats): 'on' drops the rows in the spool, archives and reads the labels back;
        // 'shadow' writes its plan and archives nothing; anything else is off.
        { name: 'ATS_SWEEP', value: 'on' }
        // The leads harvest (functions/JobHunt.Application/Features/Leads): 'on' appends each whole alert's jobs to nightly/leads-<date>.md,
        // then archives it; 'shadow' writes leads-shadow/ only.
        { name: 'LEADS', value: 'on' }
        // The leads list and the campaign's lead run (ADR-118, Decision 5): 'on' fires nightly.yml's leads run (Sonnet, low effort,
        // LEADS-LANE.md) when a pass harvested a lead that passed the filter and that leads/scored.tsv does not hold;
        // 'shadow' writes what it would fire to the pass's line; anything else never starts it.
        { name: 'LEADS_LIST', value: 'on' }
        // Human mail never waits for 4 AM (rung 5): 'on' fires nightly.yml's reply run (drafts only) when a person
        // waits on a thread with no draft, at most once every four hours between 7 AM and 9 PM Central; 'shadow'
        // writes what it would fire to the pass's line; anything else never starts it.
        { name: 'REPLY_ON_HUMAN', value: 'shadow' }
        // The model's step: 'on' fires nightly.yml's triage run (Sonnet, low effort) when the inbox holds mail
        // that no triage run has judged; anything else never starts it.
        { name: 'TRIAGE', value: 'on' }
        // The daily card (functions/JobHunt.Infrastructure/Features/Card): 'on' keeps nightly/CARD.md current, the one page Steve reads.
        { name: 'DAILY_CARD', value: 'on' }
        // The hiring-manager email campaign (functions/jobhunt/CampaignSendTimer.cs, ADR-118), at 8 AM Central seven
        // days a week: 'shadow' writes what it would send to EmailsSent and calls no mail service; 'on' sends from
        // Steve's Gmail, at most ten a day with a three, five, ten start; anything else is off. 'on' is Steve's
        // switch after seven mornings of shadow, never a deploy's.
        { name: 'EMAIL_CAMPAIGN', value: 'shadow' }
        // The posted leads (functions/JobHunt.Application/Features/Campaign/PostedFeed.cs): a decision maker named for a
        // posting with no application yet. 'shadow' writes the Day 2 would-sends to campaign/shadow/ on the share and sends
        // none; 'on' sends them with the rest of the day's ten; anything else holds them. 'on' is set after a read shadow pass.
        { name: 'POSTED_SEND', value: 'shadow' }
        // The no-role first touch (functions/JobHunt.Application/Features/Campaign/Templates/N-v1.md, PLAN-UNSTOPPABLE1217
        // C1): a Track B lead's first email at a company on the hiring-signal file names their hiring in place of a posting.
        // 'on' sends it; anything else, or absent, keeps B v2 and its holds. Off until Steve says yes.
        { name: 'NOROLE_EMAIL', value: 'off' }
        // The Day 7 follow-up (functions/JobHunt.Application/Features/Campaign/DaySeven.cs, RULE 25 as amended 12/5): a reply
        // in the first email's thread. 'shadow' writes the due ones to campaign/shadow/ and sends none; 'on' sends them in
        // the day's ten; anything else holds them. 'on' is set after a read shadow pass.
        { name: 'FOLLOWUP_SEND', value: 'shadow' }
        // The network log (functions/jobhunt/NetworkLogTimer.cs), in the 6 o'clock hour Central: 'shadow' logs every
        // two-way conversation and writes the Monday would-drafts to the share; 'on' writes Gmail drafts under
        // Follow-up/Ready, and sends email reconnects only when NETWORK_SEND reads 'on'; anything else is off.
        // NETWORK_LOG_ANY_HOUR 'on' lets a pass run outside the hour.
        { name: 'NETWORK_LOG', value: 'shadow' }
        { name: 'NETWORK_LOG_ANY_HOUR', value: 'off' }
        // NETWORK_SEND, read only while NETWORK_LOG is 'on': 'on' sends each email reconnect in RECONNECT-v1 through the
        // campaign's GmailSender; anything else is shadow, which drafts it and writes the HTML that would send.
        { name: 'NETWORK_SEND', value: 'shadow' }
        // The reply screen (functions/JobHunt.Domain/Features/Ats/ReplyScreen.cs), read by the five-minute reply pass:
        // 'on' holds a blacklisted, red-carried or two-flag first-contact message back (no item, no draft), logs it and
        // archives it; anything else is shadow, which writes what it would screen to inbox-pass/would-screen and changes nothing.
        { name: 'REPLY_SCREEN', value: 'shadow' }
        // CALL_WATCH (CallWatchPass): 'on' mails Steve's own address a booked call an email cancelled or moved, deletes the
        // Function's own untouched drafts to that person and rows it; anything else is shadow, which writes
        // dispatch/CALL-CHANGES.md and inbox-pass/call-changes/*.would-mail.txt and mails, deletes and rows nothing.
        { name: 'CALL_WATCH', value: 'shadow' }
        // REPLY_DECLINE (ReplyDeclines): 'on' sends a decided no (off target, rate under the floor, or red) in DECLINE-v1
        // through the gated GmailSender and reads it back in Sent; anything else is shadow, which writes the would-send
        // to inbox-pass/would-declines and drafts the reply for Steve as before.
        { name: 'REPLY_DECLINE', value: 'shadow' }
        // LINKEDIN_DECLINE (ReplyDeclines): 'on' queues a LinkedIn polite no (a pitch, a role he already passed on, days on
        // site, pay under the floor) in POLITENO-v1 for the box's LinkedIn sending lane; anything else is shadow, which
        // writes the would-send to inbox-pass/would-declines and drafts as before.
        { name: 'LINKEDIN_DECLINE', value: 'shadow' }
        // LOWBALL_REPLY (ReplyDeclines): 'on' sends a below-range reply (stated pay under his ask) in LOWBALL-v1 on a
        // channel whose own switch is on, door open, in a thread he has written in too; anything else is shadow, which
        // writes the would-send and drafts as before.
        { name: 'LOWBALL_REPLY', value: 'shadow' }
        // MARK_READ_ON_DECLINE (ReplyDeclines.Marks): 'on' marks the message an emailed no answered read and labels its
        // thread "Polite no sent", once Sent shows the no; never archives or deletes. Anything else is shadow, which logs
        // what it would mark.
        { name: 'MARK_READ_ON_DECLINE', value: 'shadow' }
        // LINKEDIN_INBOX_READ (LinkedInInbox): 'on' queues a decline-only item for an unread LinkedIn conversation the box read
        // in its own Chrome and spooled, so a message LinkedIn sent no Gmail notice of still gets its decided no; anything
        // else is shadow, which lists it in inbox-pass/would-inbox/<day>.tsv and queues nothing.
        { name: 'LINKEDIN_INBOX_READ', value: 'shadow' }
        // DRAFT_SWEEP (DraftSweepPass): 'on' deletes a Gmail draft the Function placed itself once it is dead (a machine
        // recipient, seven days unsent, a note to Steve, or a thread he answered) and nobody edited it; anything else is
        // shadow, which writes inbox-pass/would-retire/<day>.tsv and deletes nothing.
        { name: 'DRAFT_SWEEP', value: 'shadow' }
        { name: 'CAMPAIGN_SQL', value: campaignSql }
      ]
    }
    // #endregion jobhunt-settings
  }
  dependsOn: [hostBlobRole, hostTableRole, vaultAccess]
}

output shareUnc string = '\\\\${storage.name}.file.${environment().suffixes.storage}\\${shareName}'
output identityPrincipalId string = identity.properties.principalId
output functionApp string = app.name
