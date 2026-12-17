<#
.SYNOPSIS
    Builds Desktop Clock in Release configuration.

.DESCRIPTION
    Compiles the core library, the application and the test project.
    Requires only the .NET 10 SDK; no Visual Studio installation is needed.

.PARAMETER Configuration
    Build configuration, Release by default.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools/Build.ps1
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

Write-Host "Building Desktop Clock ($Configuration)..." -ForegroundColor Cyan

Push-Location $root
try {
    dotnet build DesktopClock.sln -c $Configuration --nologo
    if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE." }
}
finally {
    Pop-Location
}

Write-Host "Build succeeded." -ForegroundColor Green