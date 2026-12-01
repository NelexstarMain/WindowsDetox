# Installs the release before the latest one, lets the app offer and install the latest release the way a user does (Settings page, then
# the "Install update" button), and checks the result. Needs the published tools/Blocker.HumanTest.
param(
    [Parameter(Mandatory)][string]$WorkDirectory,
    [Parameter(Mandatory)][string]$HumanTestExe,
    [Parameter(Mandatory)][string]$ScenarioDirectory,
    [Parameter(Mandatory)][string]$OutDirectory,
    [int]$UpdateTimeoutMinutes = 10
)
. "$PSScriptRoot\common.ps1"
$repository = $env:GITHUB_REPOSITORY

function Invoke-Phase([string]$Prefix, [string]$Version) {
    $scenarios = Join-Path $WorkDirectory "scenarios-$Prefix"
    New-Item -ItemType Directory -Force $scenarios | Out-Null
    foreach ($file in Get-ChildItem $ScenarioDirectory -Filter "$Prefix-*.json") {
        (Get-Content $file.FullName -Raw).Replace('@VERSION@', $Version) | Set-Content (Join-Path $scenarios $file.Name) -Encoding utf8
    }

    & $HumanTestExe --app (Join-Path $InstallDir 'Blocker.UI.exe') --out (Join-Path $OutDirectory $Prefix) $scenarios
    if ($LASTEXITCODE -ne 0) { throw "human scenario phase $Prefix failed (see $OutDirectory\$Prefix\report.md)" }
}

$latest = gh api "repos/$repository/releases/latest" --jq .tag_name
if ($LASTEXITCODE -ne 0 -or -not $latest) { throw 'could not read the latest release' }
$target = ConvertTo-ReleaseVersion $latest
$previous = @(Get-VersionedReleaseTags $repository) | Where-Object { (ConvertTo-ReleaseVersion $_) -lt $target } | Select-Object -First 1
if (-not $previous) {
    Write-Host "::notice::there is no release older than $latest, nothing to update from"
    return
}

Write-Host "Updating $previous -> $latest"
New-Item -ItemType Directory -Force $OutDirectory | Out-Null
Uninstall-WindowsDetox
Install-Setup (Save-ReleaseSetup $repository $previous "$WorkDirectory\previous") "$WorkDirectory\install-previous"
$oldProblems = @(Get-InstalledVersionProblems $previous)
if ($oldProblems.Count -gt 0) { Write-Host "::warning::previous release $previous is itself inconsistent: $($oldProblems -join '; ')" }

Invoke-Phase '01' $target.ToString()

$deadline = [DateTime]::UtcNow.AddMinutes($UpdateTimeoutMinutes)
do {
    Start-Sleep -Seconds 5
    $problems = @(Get-InstalledVersionProblems $latest)
    $settled = $problems.Count -eq 0 -and -not (Test-Path (Join-Path $DataDir 'updates\upgrade-pending.txt'))
} until ($settled -or [DateTime]::UtcNow -gt $deadline)
if (-not $settled) {
    throw "The update from $previous did not reach $latest within $UpdateTimeoutMinutes minutes:`n - $($problems -join "`n - ")"
}

Start-Sleep -Seconds 10
Assert-ServicesRunning 'after the update'
if (-not ([System.IO.Directory]::GetFiles('\\.\pipe\') | Where-Object { $_ -like '*WindowsDetox.Service' })) { throw 'service pipe is not listening after the update' }
Assert-NoCriticalLogs
Invoke-Phase '02' $target.ToString()
Write-Host "Update $previous -> $latest succeeded."
