<#
.SYNOPSIS
    Stamps a version into the project.

.DESCRIPTION
    Rewrites the version properties in Directory.Build.props and stamps the
    manifest's assembly identity, so a release build reports the right version in
    Explorer, in the tray tooltip and on the About page.

.PARAMETER Version
    Three-part version, e.g. 1.2.0.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools/Set-Version.ps1 -Version 1.1.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$props = Join-Path $root 'Directory.Build.props'

$content = Get-Content $props -Raw

$content = $content -replace '<Version>[^<]*</Version>', "<Version>$Version</Version>"
$content = $content -replace '<AssemblyVersion>[^<]*</AssemblyVersion>', "<AssemblyVersion>$Version.0</AssemblyVersion>"
$content = $content -replace '<FileVersion>[^<]*</FileVersion>', "<FileVersion>$Version.0</FileVersion>"
$content = $content -replace '<InformationalVersion>[^<]*</InformationalVersion>', "<InformationalVersion>$Version</InformationalVersion>"

Set-Content $props $content -NoNewline -Encoding utf8

# The manifests carry an assembly identity of their own; it is documentation
# only (the EXE's version comes from the properties above), but it should not
# drift behind the release.
foreach ($relative in @('src/DesktopClock.App/app.manifest', 'tests/DesktopClock.App.UiTests/app.manifest')) {
    $manifest = Join-Path $root $relative
    if (Test-Path $manifest) {
        $text = Get-Content $manifest -Raw
        $text = $text -replace '(<assemblyIdentity version=")[^"]*(")', "`${1}$Version.0`${2}"
        Set-Content $manifest $text -NoNewline -Encoding utf8
    }
}

Write-Host "Version set to $Version" -ForegroundColor Green
Write-Host 'Remember to rebuild and republish before distributing.'