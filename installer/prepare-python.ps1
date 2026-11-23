#Requires -Version 5.1
<#
.SYNOPSIS
    Downloads the official Python 3.13 Windows embeddable package and installs revit-rpc into Lib\site-packages.
#>
[CmdletBinding()]
param(
    [string] $PythonVersion = "3.13.2",
    [string] $TargetDir = "",
    [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($TargetDir)) {
    $TargetDir = Join-Path (Split-Path -Parent $PSScriptRoot) "python"
}

$MajorMinor = ($PythonVersion.Split('.')[0..1] -join '')
$DllName = "python$MajorMinor.dll"
$PthName = "python$MajorMinor._pth"
$ZipName = "python$MajorMinor.zip"

$DllPath = Join-Path $TargetDir $DllName
$SitePackagesDir = Join-Path $TargetDir "Lib\site-packages"
$RevitRpcDir = Join-Path $SitePackagesDir "revit_rpc"

if (-not $Force -and (Test-Path $DllPath) -and (Test-Path $RevitRpcDir)) {
    Write-Host "Bundled Python with revit-rpc already exists at '$TargetDir'." -ForegroundColor Green
    exit 0
}

Write-Host "Preparing embedded Python $PythonVersion in '$TargetDir'..." -ForegroundColor Cyan

$TempDir = Join-Path ([System.IO.Path]::GetTempPath()) "revit-python-embed-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $TempDir -Force | Out-Null

try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

    if ($Force -or -not (Test-Path $DllPath)) {
        $EmbedUrl = "https://www.python.org/ftp/python/$PythonVersion/python-$PythonVersion-embed-amd64.zip"
        $EmbedZip = Join-Path $TempDir "python-embed.zip"

        Write-Host "Downloading $EmbedUrl..." -ForegroundColor Cyan
        Invoke-WebRequest -Uri $EmbedUrl -OutFile $EmbedZip -UseBasicParsing

        if (-not (Test-Path $TargetDir)) {
            New-Item -ItemType Directory -Path $TargetDir -Force | Out-Null
        }

        Write-Host "Extracting embedded Python..." -ForegroundColor Cyan
        Expand-Archive -Path $EmbedZip -DestinationPath $TargetDir -Force
    }

    # Configure ._pth so embedded Python includes Lib\site-packages and runs site.main()
    $PthPath = Join-Path $TargetDir $PthName
    $PthContent = @(
        $ZipName,
        ".",
        "Lib\site-packages",
        "import site"
    )
    Set-Content -Path $PthPath -Value ($PthContent -join [Environment]::NewLine) -Encoding ASCII

    New-Item -ItemType Directory -Path $SitePackagesDir -Force | Out-Null

    if ($Force -or -not (Test-Path $RevitRpcDir)) {
        $PythonExe = Join-Path $TargetDir "python.exe"
        $GetPipPath = Join-Path $TempDir "get-pip.py"

        Write-Host "Downloading get-pip.py..." -ForegroundColor Cyan
        Invoke-WebRequest -Uri "https://bootstrap.pypa.io/get-pip.py" -OutFile $GetPipPath -UseBasicParsing

        Write-Host "Bootstrapping pip..." -ForegroundColor Cyan
        & $PythonExe $GetPipPath --no-warn-script-location
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to bootstrap pip in embedded Python."
        }

        Write-Host "Installing revit-rpc from PyPI..." -ForegroundColor Cyan
        & $PythonExe -m pip install --upgrade --no-cache-dir --no-warn-script-location revit-rpc
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "revit-rpc could not be installed from PyPI yet. Ensure it is published on PyPI or installed into '$SitePackagesDir' manually."
        }

        Write-Host "Cleaning up pip and packaging tools..." -ForegroundColor Cyan
        & $PythonExe -m pip uninstall -y pip setuptools wheel 2>$null | Out-Null

        $ScriptsDir = Join-Path $TargetDir "Scripts"
        if (Test-Path $ScriptsDir) {
            Remove-Item -Path $ScriptsDir -Recurse -Force -ErrorAction SilentlyContinue
        }

        Get-ChildItem -Path $TargetDir -Include "__pycache__" -Recurse -Directory -ErrorAction SilentlyContinue |
            Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    }

    Write-Host "Bundled Python $PythonVersion is ready at '$TargetDir'." -ForegroundColor Green
}
finally {
    if (Test-Path $TempDir) {
        Remove-Item -Path $TempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
