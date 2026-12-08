# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

#Requires -Version 7

<#
.SYNOPSIS
Creates the signing key of the Signal helper releases (ECDSA P-256), stores the private key ONLY as the secret
DISTILL_SM_SIGNING_KEY of the GitHub environment distill-sm-signing and writes the public key into deploy/distill-sm-signing.pub,
which is compiled into Distill.

.DESCRIPTION
When the environment distill-sm-signing does not exist yet, creates it (through `gh api`): the repository owner as required reviewer
(every signing run waits for his approval) and deployment branches limited to main, so a branch pushed by anyone with write access
cannot reach the key. An existing environment is never changed: its rules are only read, and a missing reviewer or branch rule is
reported as a warning. The private key goes straight from memory to `gh secret set` on standard input; it is never written to a
file and never printed. Prints only the public key (base64 SubjectPublicKeyInfo). Commit and push the changed
deploy/distill-sm-signing.pub afterwards, then sign releases with the workflow sm-sign-release (or sm-build with release_tag), both
started on main. A new key makes every manifest signed with the old one worthless: Distill then accepts no release signed before, so
the script refuses to replace an existing key or secret unless -Replace is given. Needs gh signed in with admin rights on the
repository.

.PARAMETER Repository
The GitHub repository that holds the environment and the secret.

.PARAMETER Replace
Allows replacing an existing key and secret (key rotation).
#>
param(
    [string] $Repository = 'HeribertG/Klacks.Distill',
    [switch] $Replace
)

$ErrorActionPreference = 'Stop'
$secretName = 'DISTILL_SM_SIGNING_KEY'
$environmentName = 'distill-sm-signing'
$mainBranch = 'main'
$environmentPath = "repos/$Repository/environments/$environmentName"
$publicKeyFile = Join-Path (Split-Path -Parent $PSScriptRoot) 'deploy/distill-sm-signing.pub'

if ((Test-Path -LiteralPath $publicKeyFile) -and -not [string]::IsNullOrWhiteSpace([string](Get-Content -Raw -LiteralPath $publicKeyFile)) -and -not $Replace) {
    throw "$publicKeyFile already holds a key. Use -Replace to rotate it (manifests signed with the old key are then refused)."
}

& gh api $environmentPath --silent 2>$null
if ($LASTEXITCODE -ne 0) {
    $owner = $Repository.Split('/')[0]
    $ownerId = & gh api "users/$owner" --jq '.id'
    if ($LASTEXITCODE -ne 0) { throw "The account $owner could not be read ($LASTEXITCODE)." }
    $rules = @{
        prevent_self_review      = $false
        reviewers                = @(@{ type = 'User'; id = [long]$ownerId })
        deployment_branch_policy = @{ protected_branches = $false; custom_branch_policies = $true }
    } | ConvertTo-Json -Depth 4 -Compress
    $rules | & gh api --method PUT $environmentPath --input - | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "The environment $environmentName could not be created ($LASTEXITCODE)." }
    & gh api --method POST "$environmentPath/deployment-branch-policies" -f "name=$mainBranch" -f 'type=branch' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "The branch rule $mainBranch of $environmentName could not be set ($LASTEXITCODE)." }
    Write-Output "Environment $environmentName created: reviewer $owner, only runs of $mainBranch."
}
else {
    $reviewers = & gh api $environmentPath --jq '[.protection_rules[]? | select(.type == "required_reviewers") | .reviewers[]?] | length'
    $branches = & gh api "$environmentPath/deployment-branch-policies" --jq '.branch_policies[].name'
    if ([int]$reviewers -eq 0) { Write-Warning "The environment $environmentName has no required reviewer; it was left as it is." }
    if (-not (($branches -split "`n") -contains $mainBranch)) {
        Write-Warning "The environment $environmentName does not limit its runs to $mainBranch; it was left as it is."
    }
}

$existing = & gh secret list --env $environmentName --repo $Repository --json name --jq '.[].name'
if ($LASTEXITCODE -ne 0) { throw "gh secret list failed ($LASTEXITCODE); check that gh is signed in." }
if (($existing -split "`n") -contains $secretName -and -not $Replace) {
    throw "$secretName already exists in the environment $environmentName of $Repository. Use -Replace to rotate it (manifests signed with the old key are then refused)."
}

$key = [System.Security.Cryptography.ECDsa]::Create([System.Security.Cryptography.ECCurve+NamedCurves]::nistP256)
try {
    $key.ExportPkcs8PrivateKeyPem() | & gh secret set $secretName --env $environmentName --repo $Repository
    if ($LASTEXITCODE -ne 0) { throw "gh secret set failed ($LASTEXITCODE); nothing was written to $publicKeyFile." }
    $publicKey = [Convert]::ToBase64String($key.ExportSubjectPublicKeyInfo())
    [System.IO.File]::WriteAllText($publicKeyFile, "$publicKey`n")
    Write-Output "Secret $secretName set in the environment $environmentName of $Repository."
    Write-Output "Public key (written to deploy/distill-sm-signing.pub):"
    Write-Output $publicKey
}
finally {
    $key.Dispose()
}
