#Requires -Version 5.1
<#
.SYNOPSIS
    Builds the Revit Python Server MSI installer.

.DESCRIPTION
    Builds the add-in for each supported Revit version using NuGet Revit API
    packages (no local Revit installation required), then packages the MSI.

.EXAMPLE
    .\build-msi.ps1
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$SupportedVersions = @("2022", "2023", "2024", "2025", "2026")
$InstallerDir = $PSScriptRoot
$RepoRoot = Split-Path -Parent $InstallerDir
$OutputDir = Join-Path $InstallerDir "dist"

function Write-Step([string] $Message) {
    Write-Host $Message -ForegroundColor Cyan
}

function Test-AddInBuildOutput([string] $Version) {
    Test-Path (Join-Path $RepoRoot "bin\$Version\RevitPythonServer.dll")
}

function Build-AddIn([string] $Version) {
    Write-Step "Building add-in for Revit $Version..."
    & dotnet build (Join-Path $RepoRoot "RevitPythonServer.csproj") -c $Version -p:SkipRevitAddinsCopy=true --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "Add-in build failed for Revit $Version."
    }
}

if (Get-Process -Name "Revit" -ErrorAction SilentlyContinue) {
    Write-Warning "Revit is running. Close it before building if the post-build copy step fails."
}

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

Write-Step "Preparing bundled Python environment..."
& (Join-Path $InstallerDir "prepare-python.ps1")

foreach ($version in $SupportedVersions) {
    if (-not (Test-AddInBuildOutput $version)) {
        Build-AddIn $version
    }
}

$missing = @($SupportedVersions | Where-Object { -not (Test-AddInBuildOutput $_) })
if ($missing) {
    throw "Missing build output for: $($missing -join ', ')"
}

Write-Step "Building MSI..."
& dotnet build (Join-Path $InstallerDir "RevitPythonServer.Installer.wixproj") -c Release --nologo
if ($LASTEXITCODE -ne 0) {
    throw "MSI build failed."
}

$msiPath = Join-Path $InstallerDir "bin\x64\Release\RevitPythonServer.msi"
if (-not (Test-Path $msiPath)) {
    throw "Expected MSI not found: $msiPath"
}

$destination = Join-Path $OutputDir "RevitPythonServer.msi"
Copy-Item -Path $msiPath -Destination $destination -Force

Write-Host ""
Write-Host "MSI ready:" -ForegroundColor Green
Write-Host "  $destination"
Write-Host ""
