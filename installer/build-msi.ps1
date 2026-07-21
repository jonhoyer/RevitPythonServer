#Requires -Version 5.1
<#
.SYNOPSIS
    Builds Revit Python Server MSI installers for one or more Revit versions.

.EXAMPLE
    .\build-msi.ps1

.EXAMPLE
    .\build-msi.ps1 -RevitVersion 2026
#>
[CmdletBinding()]
param(
    [Parameter()]
    [string[]] $RevitVersion = @("2022", "2024", "2025", "2026")
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$InstallerDir = $PSScriptRoot
$OutputDir = Join-Path $InstallerDir "dist"

if (Get-Process -Name "Revit" -ErrorAction SilentlyContinue) {
    Write-Warning "Revit is running. Close it before building if the add-in project fails to compile."
}

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

foreach ($version in $RevitVersion) {
    Write-Host "Building MSI for Revit $version..." -ForegroundColor Cyan

    & dotnet build (Join-Path $InstallerDir "RevitPythonServer.Installer.wixproj") -c $version --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "MSI build failed for Revit $version."
    }

    $msiPath = Join-Path $InstallerDir "bin\x64\$version\RevitPythonServer-$version.msi"
    if (-not (Test-Path $msiPath)) {
        throw "Expected MSI not found: $msiPath"
    }

    $destination = Join-Path $OutputDir "RevitPythonServer-$version.msi"
    Copy-Item -Path $msiPath -Destination $destination -Force
    Write-Host "  -> $destination" -ForegroundColor Green
}

Write-Host ""
Write-Host "MSI packages ready in:" -ForegroundColor Green
Write-Host "  $OutputDir"
Write-Host ""
