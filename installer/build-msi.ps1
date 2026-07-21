#Requires -Version 5.1
<#
.SYNOPSIS
    Builds the Revit Python Server MSI installer.

.DESCRIPTION
    Builds the add-in for each supported Revit version and packages them into
    a single MSI that installs only for Revit versions detected on the target machine.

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
    Write-Warning "Revit is running. Close it before building if compilation fails."
}

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

foreach ($version in $SupportedVersions) {
    if (Test-AddInBuildOutput $version) { continue }

    $revitExe = Join-Path ${env:ProgramFiles} "Autodesk\Revit $version\Revit.exe"
    if (-not (Test-Path $revitExe)) {
        throw "Revit $version is required to build the MSI but was not found at $revitExe"
    }

    Build-AddIn $version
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
