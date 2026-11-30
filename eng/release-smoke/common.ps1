Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$InstallDir = Join-Path $env:ProgramFiles 'WindowsDetox'
$DataDir = Join-Path $env:ProgramData 'WindowsDetox'
$ServiceNames = 'WindowsDetoxService', 'WindowsDetoxWatchdog'
$PayloadFiles = 'Blocker.Service.dll', 'Blocker.Service.exe', 'Blocker.UI.dll', 'Blocker.UI.exe', 'Blocker.Setup.exe'
$UninstallKey = 'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\WindowsDetox'

function ConvertTo-ReleaseVersion([string]$Text) {
    $match = [regex]::Match($Text, '^v?(\d+)\.(\d+)\.(\d+)')
    if (-not $match.Success) { throw "cannot read a version from '$Text'" }
    [version]::new([int]$match.Groups[1].Value, [int]$match.Groups[2].Value, [int]$match.Groups[3].Value)
}

function Get-VersionedReleaseTags([string]$Repository) {
    $json = gh release list --repo $Repository --limit 200 --json tagName,isDraft,isPrerelease
    if ($LASTEXITCODE -ne 0) { throw 'gh release list failed' }
    @($json | ConvertFrom-Json) |
        Where-Object { -not $_.isDraft -and -not $_.isPrerelease -and $_.tagName -match '^v\d+\.\d+\.\d+$' } |
        Sort-Object { ConvertTo-ReleaseVersion $_.tagName } -Descending |
        ForEach-Object { $_.tagName }
}

function Save-ReleaseSetup([string]$Repository, [string]$Tag, [string]$Directory) {
    New-Item -ItemType Directory -Force $Directory | Out-Null
    gh release download $Tag --repo $Repository --pattern 'WindowsDetox-Setup.exe' --dir $Directory --clobber
    if ($LASTEXITCODE -ne 0) { throw "could not download WindowsDetox-Setup.exe of $Tag" }
    Join-Path $Directory 'WindowsDetox-Setup.exe'
}

function Get-InstalledVersionProblems([string]$Tag) {
    $expected = ConvertTo-ReleaseVersion $Tag
    $problems = [System.Collections.Generic.List[string]]::new()
    foreach ($name in $PayloadFiles) {
        $path = Join-Path $InstallDir $name
        if (-not (Test-Path $path)) { $problems.Add("$name is missing from the installation"); continue }
        $info = (Get-Item $path).VersionInfo
        foreach ($field in 'FileVersion', 'ProductVersion') {
            $actual = $info.$field
            if ((ConvertTo-ReleaseVersion $actual) -ne $expected) {
                $problems.Add("$name $field is $actual, expected $expected (tag $Tag)")
            }
        }
    }

    $display = (Get-ItemProperty $UninstallKey -ErrorAction SilentlyContinue).DisplayVersion
    if ($display -and (ConvertTo-ReleaseVersion $display) -ne $expected) {
        $problems.Add("Apps and features DisplayVersion is $display, expected $expected (tag $Tag)")
    }

    $problems
}

function Install-Setup([string]$SetupPath, [string]$LogPrefix) {
    $process = Start-Process $SetupPath -ArgumentList '--quiet' -Wait -PassThru -RedirectStandardOutput "$LogPrefix.log" -RedirectStandardError "$LogPrefix.err"
    Get-Content "$LogPrefix.log", "$LogPrefix.err" -ErrorAction SilentlyContinue
    if ($process.ExitCode -ne 0) { throw "installer exit code $($process.ExitCode)" }
    Start-Sleep -Seconds 10
    Assert-ServicesRunning 'after the installation'
}

function Assert-ServicesRunning([string]$When) {
    foreach ($name in $ServiceNames) {
        $service = Get-Service $name -ErrorAction SilentlyContinue
        if (-not $service) { throw "$name is not registered $When" }
        "$name $($service.Status)"
        if ($service.Status -ne 'Running') { throw "$name is not running $When" }
    }
}

function Uninstall-WindowsDetox {
    Get-Process Blocker.UI, Blocker.Stub -ErrorAction SilentlyContinue | Stop-Process -Force
    $launcher = Join-Path $InstallDir 'Blocker.Setup.exe'
    if (-not (Test-Path $launcher)) { Write-Host 'WindowsDetox is not installed.'; return }
    $temp = if ($env:RUNNER_TEMP) { $env:RUNNER_TEMP } else { $env:TEMP }
    $process = Start-Process $launcher -ArgumentList '--uninstall', '--quiet' -Wait -PassThru -RedirectStandardOutput "$temp\uninstall.log" -RedirectStandardError "$temp\uninstall.err"
    if ($process.ExitCode -ne 0) { throw "uninstaller launcher exit code $($process.ExitCode)" }
    for ($i = 0; $i -lt 120 -and (Get-Process Blocker.Setup -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 500 }
    Get-Content "$temp\uninstall.log", "$temp\uninstall.err" -ErrorAction SilentlyContinue
    if (Get-Process Blocker.Setup -ErrorAction SilentlyContinue) { throw 'uninstaller still running' }
    if (Test-Path $InstallDir) { throw 'install directory left behind' }
    if (Get-Service WindowsDetoxService -ErrorAction SilentlyContinue) { throw 'service still registered' }
}

function Write-LogTails([int]$Lines = 60) {
    $logs = Join-Path $DataDir 'logs'
    if (-not (Test-Path $logs)) { Write-Host "no logs in $logs"; return }
    foreach ($file in Get-ChildItem $logs -File) {
        Write-Host "::group::$($file.Name) (last $Lines lines)"
        Get-Content $file.FullName -Tail $Lines
        Write-Host '::endgroup::'
    }
}

function Assert-NoCriticalLogs {
    $logs = Join-Path $DataDir 'logs'
    if (-not (Test-Path $logs)) { return }
    $hits = @(Get-ChildItem $logs -File | Select-String -Pattern '\[Critical\]')
    if ($hits.Count -gt 0) {
        throw "The service logged a critical error:`n$(($hits | Select-Object -First 5 | ForEach-Object { "$($_.Filename): $($_.Line)" }) -join "`n")"
    }
}
