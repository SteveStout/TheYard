# Reads the job hunt identity's role assignments and fails on anything but the four the templates grant:
# Storage File Data SMB Share Contributor on the jobhunt share; Storage Blob Data Owner and Storage Table Data
# Contributor on the account, which the host and the deployment container are reached with as the identity; and
# Key Vault Secrets User on the one vault (infra/jobhunt.bicep, infra/keyvault-jobhunt.bicep; ADR-072, the addendum
# on the vault). Then reads what the site's identity holds on the group and fails on anything but the two read-only
# roles the Admin tab's nightly card reads with: Reader and Monitoring Reader (ADR: The Nightly Function on the
# Admin tab, the addendum on the roles).
param([string]$Group = 'RG-JOBHUNT-SS', [string]$Identity = 'id-jobhunt-ss', [string]$SiteGroup = 'RG-THEYARD-SS', [string]$Site = 'id-theyard-ss', [string]$Vault = 'kv-theyard-ss')
$principal = az identity show -g $Group -n $Identity --query principalId -o tsv
$roles = @(az role assignment list --assignee $principal --all --query "[].{role:roleDefinitionName,scope:scope}" -o json | ConvertFrom-Json)
$roles | Format-Table -AutoSize
$wanted = @(
    @{ role = 'Storage File Data SMB Share Contributor'; scope = '*/storageAccounts/stjobhuntss/fileServices/default/shares/jobhunt' },
    @{ role = 'Storage Blob Data Owner'; scope = '*/storageAccounts/stjobhuntss' },
    @{ role = 'Storage Table Data Contributor'; scope = '*/storageAccounts/stjobhuntss' },
    @{ role = 'Key Vault Secrets User'; scope = "*/vaults/$Vault" }
)
$missing = @($wanted | Where-Object { $w = $_; -not ($roles | Where-Object { $_.role -eq $w.role -and $_.scope -like $w.scope }) })
if ($roles.Count -ne $wanted.Count -or $missing.Count -gt 0) { Write-Host "FAIL: expected exactly the four assignments, found $($roles.Count); missing: $(($missing | ForEach-Object { $_.role }) -join ', ')"; exit 1 }
Write-Host 'PASS: four assignments: the share, the host storage two, the vault read'
$scope = (az group show -n $Group --query id -o tsv)
$sitePrincipal = az identity show -g $SiteGroup -n $Site --query principalId -o tsv
# Every assignment the site's identity holds anywhere, kept when its scope is the group or a
# resource inside it, so a data role on the storage account counts as much as one on the group.
$held = @(az role assignment list --assignee $sitePrincipal --all --query "[].{role:roleDefinitionName,scope:scope}" -o json | ConvertFrom-Json) | Where-Object { $_.scope -like "$scope*" }
$held | ForEach-Object { Write-Host "  $Site on $($_.scope): $($_.role)" }
$siteRoles = @($held | ForEach-Object { if ($_.scope -eq $scope) { $_.role } else { "$($_.role) on $($_.scope)" } }) | Sort-Object
if (($siteRoles -join ',') -ne 'Monitoring Reader,Reader') { Write-Host "FAIL: expected Reader and Monitoring Reader for $Site on $Group, found $($siteRoles -join ', ')"; exit 1 }
Write-Host "PASS: $Site reads $Group, and writes nothing there"
