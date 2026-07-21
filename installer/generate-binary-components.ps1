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

    foreach ($file in $files) {
        $safeName = ($file.Name -replace '[^a-zA-Z0-9_]', '_')
        $componentId = "Revit${version}_${safeName}"
        $source = $file.FullName.Replace('\', '\\')

        $lines += "    <Component Id=""$componentId"" Directory=""Revit${version}PluginFolder"" Guid=""*"" Condition=""REVIT${version}INSTALLED"">"
        $lines += "      <File Source=""$source"" KeyPath=""yes"" />"
        $lines += "    </Component>"
    }

    $lines += "  </ComponentGroup>"
}

$lines += "</Include>"
Set-Content -Path $OutputPath -Value ($lines -join [Environment]::NewLine) -Encoding UTF8
