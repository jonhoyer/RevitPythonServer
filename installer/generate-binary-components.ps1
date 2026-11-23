#Requires -Version 5.1
param(
    [Parameter(Mandatory = $true)]
    [string] $RepoRoot,

    [Parameter(Mandatory = $true)]
    [string] $OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepoRoot = (Resolve-Path $RepoRoot).Path
$PythonRoot = Join-Path $RepoRoot "python"
$IconsRoot = Join-Path $RepoRoot "icons"

if (-not (Test-Path $PythonRoot)) {
    throw "Missing bundled Python directory: $PythonRoot. Run prepare-python.ps1 first."
}

$pythonFiles = @(Get-ChildItem -Path $PythonRoot -File -Recurse | Where-Object { $_.FullName -notmatch '__pycache__' })
$iconFiles = @()
if (Test-Path $IconsRoot) {
    $iconFiles = @(Get-ChildItem -Path $IconsRoot -File -Recurse)
}

$versions = @("2022", "2023", "2024", "2025", "2026")
$lines = @(
    '<?xml version="1.0" encoding="UTF-8"?>',
    '<Include xmlns="http://wixtoolset.org/schemas/v4/wxs">'
)

foreach ($version in $versions) {
    $binPath = Join-Path $RepoRoot "bin\$version"
    if (-not (Test-Path $binPath)) {
        throw "Missing build output directory: $binPath"
    }

    $files = Get-ChildItem -Path $binPath -File | Where-Object { $_.Extension -in ".dll", ".pdb" }
    if (-not $files) {
        throw "No DLL or PDB files found in $binPath"
    }

    $lines += "  <ComponentGroup Id=""Revit${version}Binaries"">"

    $idx = 0
    foreach ($file in $files) {
        $idx++
        $componentId = "Revit${version}_Bin_${idx}"
        $source = $file.FullName

        $lines += "    <Component Id=""$componentId"" Directory=""Revit${version}PluginFolder"" Guid=""*"" Condition=""REVIT${version}INSTALLED"">"
        $lines += "      <File Id=""${componentId}_File"" Source=""$source"" KeyPath=""yes"" />"
        $lines += "    </Component>"
    }

    $iconIdx = 0
    foreach ($file in $iconFiles) {
        $iconIdx++
        $componentId = "Revit${version}_Icon_${iconIdx}"
        $relDir = [System.IO.Path]::GetDirectoryName($file.FullName.Substring($IconsRoot.Length).TrimStart('\', '/'))
        $subDir = if ([string]::IsNullOrEmpty($relDir)) { "icons" } else { "icons\$relDir" }
        $source = $file.FullName

        $lines += "    <Component Id=""$componentId"" Directory=""Revit${version}PluginFolder"" Subdirectory=""$subDir"" Guid=""*"" Condition=""REVIT${version}INSTALLED"">"
        $lines += "      <File Id=""${componentId}_File"" Source=""$source"" KeyPath=""yes"" />"
        $lines += "    </Component>"
    }

    $pyIdx = 0
    foreach ($file in $pythonFiles) {
        $pyIdx++
        $componentId = "Revit${version}_Py_${pyIdx}"
        $relDir = [System.IO.Path]::GetDirectoryName($file.FullName.Substring($PythonRoot.Length).TrimStart('\', '/'))
        $subDir = if ([string]::IsNullOrEmpty($relDir)) { "python" } else { "python\$relDir" }
        $source = $file.FullName

        $lines += "    <Component Id=""$componentId"" Directory=""Revit${version}PluginFolder"" Subdirectory=""$subDir"" Guid=""*"" Condition=""REVIT${version}INSTALLED"">"
        $lines += "      <File Id=""${componentId}_File"" Source=""$source"" KeyPath=""yes"" />"
        $lines += "    </Component>"
    }

    $lines += "  </ComponentGroup>"
}

$lines += "</Include>"
Set-Content -Path $OutputPath -Value ($lines -join [Environment]::NewLine) -Encoding UTF8
