#Requires -Version 5.1
<#
.SYNOPSIS
    Builds the Revit Python Server MSI installer.

.DESCRIPTION
    Provisions the bundled CPython runtime + revit-rpc, cleans and compiles the add-in
    in Release mode for all supported Revit versions (2022–2026) using NuGet Revit API
    packages (no local Revit installation required), and packages RevitPythonServer.msi.

.EXAMPLE
    .\build-msi.ps1

.EXAMPLE
    .\build-msi.ps1 -WheelSourceDir ..\revire\dist -RevitRpcVersion 1.1.0
#>
[CmdletBinding()]
param(
    [string] $WheelSourceDir = "",
    [string] $RevitRpcVersion = "1.1.0",
    [string] $PythonVersion = "3.13.2"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$SupportedVersions = @("2022", "2023", "2024", "2025", "2026", "2027")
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
    $binDir = Join-Path $RepoRoot "bin\$Version"
    if (Test-Path -LiteralPath $binDir) {
        Remove-Item -LiteralPath $binDir -Recurse -Force
    }

    Write-Step "Building add-in for Revit $Version..."
    & dotnet build (Join-Path $RepoRoot "RevitPythonServer.csproj") `
        -c $Version `
        -p:SkipRevitAddinsCopy=true `
        -p:SkipPreparePython=true `
        --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "Add-in build failed for Revit $Version."
    }
}

if (Get-Process -Name "Revit" -ErrorAction SilentlyContinue) {
    Write-Warning "Revit is running. Close it before installing or uninstalling the MSI."
}

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

Write-Step "Preparing bundled Python environment (Python $PythonVersion, revit-rpc==$RevitRpcVersion)..."
$prepareArgs = @{
    PythonVersion   = $PythonVersion
    RevitRpcVersion = $RevitRpcVersion
    Force           = $true
}
if (-not [string]::IsNullOrWhiteSpace($WheelSourceDir)) {
    $prepareArgs["WheelSourceDir"] = $WheelSourceDir
}
& (Join-Path $InstallerDir "prepare-python.ps1") @prepareArgs
if ($LASTEXITCODE -ne 0) {
    throw "Bundled Python preparation failed."
}

foreach ($version in $SupportedVersions) {
    Build-AddIn $version
}

$missing = @($SupportedVersions | Where-Object { -not (Test-AddInBuildOutput $_) })
if ($missing) {
    throw "Missing build output for: $($missing -join ', ')"
}

Write-Step "Building MSI..."
$installerBinDir = Join-Path $InstallerDir "bin"
if (Test-Path -LiteralPath $installerBinDir) {
    Remove-Item -LiteralPath $installerBinDir -Recurse -Force
}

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
