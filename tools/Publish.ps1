<#
.SYNOPSIS
    Publishes the standalone single-file Windows executable.

.DESCRIPTION
    Produces one self-contained EXE that needs no .NET runtime installed and no
    administrator rights to run. Trimming is deliberately off: WPF cannot be
    trimmed safely, and a wrong trim in a desktop app fails at runtime rather
    than at build time.

    Output: artifacts/win-<arch>/DesktopClock.exe
    along with the Persian documentation and an example settings file.

.PARAMETER Architecture
    win-x64 (default) or win-arm64.

.PARAMETER Version
    Optional version stamp, e.g. 1.0.1. Written into the assembly metadata.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools/Publish.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools/Publish.ps1 -Architecture win-arm64 -Version 1.1.0
#>
[CmdletBinding()]
param(
    [ValidateSet('win-x64', 'win-arm64')]
    [string]$Architecture = 'win-x64',

    [string]$Version = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "artifacts/$Architecture"

Write-Host "Publishing Desktop Clock for $Architecture..." -ForegroundColor Cyan

$arguments = @(
    'publish', 'src/DesktopClock.App/DesktopClock.App.csproj',
    '-c', 'Release',
    '-r', $Architecture,
    '--self-contained', 'true',
    '-p:PublishSingleFile=true',
    '-p:EnableCompressionInSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:DebugType=embedded',
    '-o', $output
)

if ($Version) {
    $arguments += @("-p:Version=$Version", "-p:FileVersion=$Version.0", "-p:AssemblyVersion=$Version.0")
}

Push-Location $root
try {
    dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw "Publish failed with exit code $LASTEXITCODE." }

    foreach ($doc in @('PERSIAN-INSTALL.md', 'PERSIAN-MANUAL.md', 'KNOWN-LIMITATIONS.md', 'settings.example.json')) {
        $source = Join-Path $root "docs/$doc"
        if (Test-Path $source) {
            Copy-Item $source $output -Force
        }
    }

    $exe = Get-Item (Join-Path $output 'DesktopClock.exe')
    Write-Host ''
    Write-Host "Published: $($exe.FullName)" -ForegroundColor Green
    Write-Host ("Size:      {0:N0} bytes ({1:N1} MB)" -f $exe.Length, ($exe.Length / 1MB))
    Write-Host ("Version:   {0}" -f $exe.VersionInfo.FileVersion)
    Write-Host ''
    Write-Host 'Distribute DesktopClock.exe on its own; nothing else is required.' -ForegroundColor Green
}
finally {
    Pop-Location
}