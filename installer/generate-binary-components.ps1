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

$docFiles = @()
foreach ($docName in @("LICENSE", "THIRD_PARTY_NOTICES.md")) {
    $docPath = Join-Path $RepoRoot $docName
    if (-not (Test-Path -LiteralPath $docPath -PathType Leaf)) {
        throw "Missing required license/notice file: $docPath"
    }
    $docFiles += Get-Item -LiteralPath $docPath
}

$pythonFiles = @(Get-ChildItem -Path $PythonRoot -File -Recurse | Sort-Object FullName)
$iconFiles = @()
if (Test-Path $IconsRoot) {
    $iconFiles = @(Get-ChildItem -Path $IconsRoot -File -Recurse | Sort-Object FullName)
}

$versions = @("2022", "2023", "2024", "2025", "2026", "2027")
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('<?xml version="1.0" encoding="UTF-8"?>')
$lines.Add('<Include xmlns="http://wixtoolset.org/schemas/v4/wxs">')

foreach ($version in $versions) {
    $binPath = Join-Path $RepoRoot "bin\$version"
    if (-not (Test-Path $binPath)) {
        throw "Missing build output directory: $binPath"
    }

    $files = @(Get-ChildItem -Path $binPath -File | Where-Object { $_.Extension -ieq ".dll" } | Sort-Object FullName)
    if (-not $files) {
        throw "No DLL files found in $binPath"
    }

    $lines.Add("  <ComponentGroup Id=""Revit${version}Binaries"">")

    $idx = 0
    foreach ($file in $files) {
        $idx++
        $componentId = "Revit${version}_Bin_${idx}"
        $source = [System.Security.SecurityElement]::Escape($file.FullName)

        $lines.Add("    <Component Id=""$componentId"" Directory=""Revit${version}PluginFolder"" Guid=""*"" Condition=""REVIT${version}INSTALLED"">")
        $lines.Add("      <File Id=""${componentId}_File"" Source=""$source"" KeyPath=""yes"" />")
        $lines.Add("    </Component>")
    }

    $docIdx = 0
    foreach ($file in $docFiles) {
        $docIdx++
        $componentId = "Revit${version}_Doc_${docIdx}"
        $source = [System.Security.SecurityElement]::Escape($file.FullName)

        $lines.Add("    <Component Id=""$componentId"" Directory=""Revit${version}PluginFolder"" Guid=""*"" Condition=""REVIT${version}INSTALLED"">")
        $lines.Add("      <File Id=""${componentId}_File"" Source=""$source"" KeyPath=""yes"" />")
        $lines.Add("    </Component>")
    }

    $iconIdx = 0
    foreach ($file in $iconFiles) {
        $iconIdx++
        $componentId = "Revit${version}_Icon_${iconIdx}"
        $relDir = [System.IO.Path]::GetDirectoryName($file.FullName.Substring($IconsRoot.Length).TrimStart('\', '/'))
        $subDir = if ([string]::IsNullOrEmpty($relDir)) { "icons" } else { "icons\$relDir" }
        $escapedSubDir = [System.Security.SecurityElement]::Escape($subDir)
        $source = [System.Security.SecurityElement]::Escape($file.FullName)

        $lines.Add("    <Component Id=""$componentId"" Directory=""Revit${version}PluginFolder"" Subdirectory=""$escapedSubDir"" Guid=""*"" Condition=""REVIT${version}INSTALLED"">")
        $lines.Add("      <File Id=""${componentId}_File"" Source=""$source"" KeyPath=""yes"" />")
        $lines.Add("    </Component>")
    }

    $pyIdx = 0
    foreach ($file in $pythonFiles) {
        $pyIdx++
        $componentId = "Revit${version}_Py_${pyIdx}"
        $relDir = [System.IO.Path]::GetDirectoryName($file.FullName.Substring($PythonRoot.Length).TrimStart('\', '/'))
        $subDir = if ([string]::IsNullOrEmpty($relDir)) { "python" } else { "python\$relDir" }
        $escapedSubDir = [System.Security.SecurityElement]::Escape($subDir)
        $source = [System.Security.SecurityElement]::Escape($file.FullName)

        $lines.Add("    <Component Id=""$componentId"" Directory=""Revit${version}PluginFolder"" Subdirectory=""$escapedSubDir"" Guid=""*"" Condition=""REVIT${version}INSTALLED"">")
        $lines.Add("      <File Id=""${componentId}_File"" Source=""$source"" KeyPath=""yes"" />")
        $lines.Add("    </Component>")
    }

    $lines.Add("  </ComponentGroup>")
}

$lines.Add("</Include>")
Set-Content -Path $OutputPath -Value ($lines -join [Environment]::NewLine) -Encoding UTF8
