# Installs the newest versioned release (or -Tag) and checks that what the installer stored is the version the tag says.
# A single-file installer keeps its payload as an embedded resource that cannot be unpacked from outside, so the payload is read
# where the installer itself puts it: the installed files (Blocker.Service/UI dll+exe, the payload's setup, Apps and features entry).
param(
    [string]$Tag = '',
    [Parameter(Mandatory)][string]$WorkDirectory
)
. "$PSScriptRoot\common.ps1"
$repository = $env:GITHUB_REPOSITORY

Uninstall-WindowsDetox
if (-not $Tag) {
    $tags = @(Get-VersionedReleaseTags $repository)
    if ($tags.Count -eq 0) { throw 'there is no versioned release (v*) to check' }
    $Tag = $tags[0]
}

Write-Host "Checking release $Tag"
$setup = Save-ReleaseSetup $repository $Tag $WorkDirectory
$expected = ConvertTo-ReleaseVersion $Tag
$info = (Get-Item $setup).VersionInfo
$setupProblems = @(
    foreach ($field in 'FileVersion', 'ProductVersion') {
        if ((ConvertTo-ReleaseVersion $info.$field) -ne $expected) { "WindowsDetox-Setup.exe $field is $($info.$field), expected $expected (tag $Tag)" }
    }
)

Install-Setup $setup "$WorkDirectory\install"
$problems = $setupProblems + @(Get-InstalledVersionProblems $Tag)
if ($problems.Count -gt 0) {
    throw "Release $Tag carries a different build than its tag says:`n - $($problems -join "`n - ")"
}

Write-Host "Release $Tag carries version $expected in the installer and in every installed binary."
