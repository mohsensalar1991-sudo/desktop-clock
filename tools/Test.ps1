<#
.SYNOPSIS
    Runs the automated test suite.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools/Test.ps1
#>
[CmdletBinding()]
param(
    [string]$Filter = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

Push-Location $root
try {
    $arguments = @('test', 'tests/DesktopClock.Tests/DesktopClock.Tests.csproj', '-c', 'Release', '--nologo')
    if ($Filter) { $arguments += @('--filter', $Filter) }

    dotnet @arguments
    if ($LASTEXITCODE -ne 0) { throw "Tests failed with exit code $LASTEXITCODE." }
}
finally {
    Pop-Location
}

Write-Host 'All tests passed.' -ForegroundColor Green