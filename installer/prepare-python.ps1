#Requires -Version 5.1
<#
.SYNOPSIS
    Downloads the official Python 3.13 Windows embeddable package, verifies its SHA-256 checksum,
    installs pinned revit-rpc into Lib\site-packages, runs a post-install smoke check, and
    pre-compiles bytecode so all bundled files are tracked cleanly by Windows Installer.
#>
[CmdletBinding()]
param(
    [string] $PythonVersion = "3.13.2",
    [string] $PythonEmbedSha256 = "",
    [string] $RevitRpcVersion = "1.0.0",
    [string] $WheelSourceDir = "",
    [string] $TargetDir = "",
    [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$KnownEmbedSha256 = @{
    "3.13.2" = "1e803610b140cbf69dfa2ceaaeb39651bef75a239c381289e827c30862a27b93"
}

$ExpectedSha256 = if (-not [string]::IsNullOrWhiteSpace($PythonEmbedSha256)) {
    $PythonEmbedSha256.Trim().ToLowerInvariant()
}
elseif ($KnownEmbedSha256.ContainsKey($PythonVersion)) {
    $KnownEmbedSha256[$PythonVersion].ToLowerInvariant()
}
else {
    throw "No SHA-256 checksum configured for Python $PythonVersion. Specify -PythonEmbedSha256 explicitly."
}

$ResolvedWheelSourceDir = ""
if (-not [string]::IsNullOrWhiteSpace($WheelSourceDir)) {
    if (-not (Test-Path -LiteralPath $WheelSourceDir -PathType Container)) {
        throw "WheelSourceDir does not exist or is not a directory: '$WheelSourceDir'."
    }
    $ResolvedWheelSourceDir = (Resolve-Path -LiteralPath $WheelSourceDir).Path
}

if ([string]::IsNullOrWhiteSpace($TargetDir)) {
    $TargetDir = Join-Path (Split-Path -Parent $PSScriptRoot) "python"
}

$MajorMinor = ($PythonVersion.Split('.')[0..1] -join '')
$DllName = "python$MajorMinor.dll"
$PthName = "python$MajorMinor._pth"
$ZipName = "python$MajorMinor.zip"

$DllPath = Join-Path $TargetDir $DllName
$PythonExe = Join-Path $TargetDir "python.exe"
$SitePackagesDir = Join-Path $TargetDir "Lib\site-packages"
$RevitRpcDir = Join-Path $SitePackagesDir "revit_rpc"
$SmokeCode = "import revit_rpc, revit_wire; assert revit_rpc.__version__ == '$RevitRpcVersion', revit_rpc.__version__"

if (-not $Force -and [string]::IsNullOrWhiteSpace($ResolvedWheelSourceDir) -and (Test-Path $DllPath) -and (Test-Path $PythonExe) -and (Test-Path $RevitRpcDir)) {
    $smokeOk = $false
    $prevEap = $ErrorActionPreference
    try {
        $ErrorActionPreference = "Continue"
        & $PythonExe -B -c $SmokeCode *> $null
        if ($LASTEXITCODE -eq 0) {
            $smokeOk = $true
        }
    }
    catch {
        $smokeOk = $false
    }
    finally {
        $ErrorActionPreference = $prevEap
    }

    if ($smokeOk) {
        & $PythonExe -m compileall --invalidation-mode checked-hash -q $SitePackagesDir
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to pre-compile bytecode in '$SitePackagesDir'."
        }
        Write-Host "Bundled Python $PythonVersion with revit-rpc==$RevitRpcVersion already exists at '$TargetDir'." -ForegroundColor Green
        exit 0
    }
}

Write-Host "Preparing embedded Python $PythonVersion (revit-rpc==$RevitRpcVersion) in '$TargetDir'..." -ForegroundColor Cyan

$CacheDir = Join-Path $PSScriptRoot "obj\python-cache"
New-Item -ItemType Directory -Path $CacheDir -Force | Out-Null
$CachedZip = Join-Path $CacheDir "python-$PythonVersion-embed-amd64.zip"

$TempDir = Join-Path ([System.IO.Path]::GetTempPath()) "revit-python-embed-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $TempDir -Force | Out-Null

try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

    if (Test-Path $CachedZip) {
        $cachedHash = (Get-FileHash -Path $CachedZip -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($cachedHash -ne $ExpectedSha256) {
            Write-Warning "Cached python-$PythonVersion-embed-amd64.zip had unexpected SHA-256 ($cachedHash); re-downloading..."
            Remove-Item -LiteralPath $CachedZip -Force
        }
    }

    if (-not (Test-Path $CachedZip)) {
        $EmbedUrl = "https://www.python.org/ftp/python/$PythonVersion/python-$PythonVersion-embed-amd64.zip"
        $EmbedZip = Join-Path $TempDir "python-embed.zip"

        Write-Host "Downloading $EmbedUrl..." -ForegroundColor Cyan
        Invoke-WebRequest -Uri $EmbedUrl -OutFile $EmbedZip -UseBasicParsing

        $actualHash = (Get-FileHash -Path $EmbedZip -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actualHash -ne $ExpectedSha256) {
            throw "SHA-256 checksum mismatch for '$EmbedUrl'. Expected '$ExpectedSha256', got '$actualHash'."
        }

        Copy-Item -LiteralPath $EmbedZip -Destination $CachedZip -Force
    }
    else {
        $actualHash = (Get-FileHash -Path $CachedZip -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actualHash -ne $ExpectedSha256) {
            throw "SHA-256 checksum mismatch for '$CachedZip'. Expected '$ExpectedSha256', got '$actualHash'."
        }
    }

    Write-Host "Verified SHA-256 checksum for python-$PythonVersion-embed-amd64.zip ($ExpectedSha256)." -ForegroundColor Green

    if ($Force -and (Test-Path $TargetDir)) {
        Remove-Item -LiteralPath $TargetDir -Recurse -Force
    }

    if (-not (Test-Path $DllPath)) {
        New-Item -ItemType Directory -Path $TargetDir -Force | Out-Null
        Write-Host "Extracting embedded Python..." -ForegroundColor Cyan
        Expand-Archive -Path $CachedZip -DestinationPath $TargetDir -Force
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

    if (Test-Path $SitePackagesDir) {
        Remove-Item -LiteralPath $SitePackagesDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $SitePackagesDir -Force | Out-Null

    $GetPipPath = Join-Path $TempDir "get-pip.py"
    Write-Host "Downloading get-pip.py..." -ForegroundColor Cyan
    Invoke-WebRequest -Uri "https://bootstrap.pypa.io/get-pip.py" -OutFile $GetPipPath -UseBasicParsing

    Write-Host "Bootstrapping pip..." -ForegroundColor Cyan
    & $PythonExe $GetPipPath --no-warn-script-location
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to bootstrap pip in embedded Python (exit code $LASTEXITCODE)."
    }

    if (-not [string]::IsNullOrWhiteSpace($ResolvedWheelSourceDir)) {
        $findLinksArgs = @("--find-links", $ResolvedWheelSourceDir)
        foreach ($subDirName in @("revit-wire", "revit-rpc")) {
            $candidateSubDir = Join-Path $ResolvedWheelSourceDir $subDirName
            if (Test-Path -LiteralPath $candidateSubDir -PathType Container) {
                $findLinksArgs += @("--find-links", $candidateSubDir)
            }
        }

        Write-Host "Installing revit-wire==$RevitRpcVersion and revit-rpc==$RevitRpcVersion from '$ResolvedWheelSourceDir'..." -ForegroundColor Cyan
        & $PythonExe -m pip install --upgrade --force-reinstall --no-cache-dir --no-warn-script-location --no-index @findLinksArgs "revit-wire==$RevitRpcVersion" "revit-rpc==$RevitRpcVersion"
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to install revit-wire==$RevitRpcVersion and revit-rpc==$RevitRpcVersion from '$ResolvedWheelSourceDir' (exit code $LASTEXITCODE)."
        }
    }
    else {
        Write-Host "Installing revit-rpc==$RevitRpcVersion from PyPI..." -ForegroundColor Cyan
        & $PythonExe -m pip install --upgrade --force-reinstall --no-cache-dir --no-warn-script-location "revit-rpc==$RevitRpcVersion"
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to install revit-rpc==$RevitRpcVersion from PyPI (exit code $LASTEXITCODE)."
        }
    }

    Write-Host "Cleaning up pip and packaging tools..." -ForegroundColor Cyan
    $prevEap = $ErrorActionPreference
    try {
        $ErrorActionPreference = "Continue"
        & $PythonExe -m pip uninstall -y pip setuptools wheel *> $null
    }
    finally {
        $ErrorActionPreference = $prevEap
    }

    $ScriptsDir = Join-Path $TargetDir "Scripts"
    if (Test-Path $ScriptsDir) {
        Remove-Item -Path $ScriptsDir -Recurse -Force -ErrorAction SilentlyContinue
    }

    Get-ChildItem -Path $TargetDir -Include "__pycache__" -Recurse -Directory -ErrorAction SilentlyContinue |
        Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

    Write-Host "Running post-install smoke check..." -ForegroundColor Cyan
    & $PythonExe -B -c $SmokeCode
    if ($LASTEXITCODE -ne 0) {
        throw "Post-install smoke check failed for revit-rpc==$RevitRpcVersion."
    }

    Write-Host "Pre-compiling bytecode in site-packages..." -ForegroundColor Cyan
    & $PythonExe -m compileall --invalidation-mode checked-hash -q -f $SitePackagesDir
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to pre-compile bytecode in '$SitePackagesDir'."
    }

    Write-Host "Bundled Python $PythonVersion (revit-rpc==$RevitRpcVersion) is ready at '$TargetDir'." -ForegroundColor Green
}
finally {
    if (Test-Path $TempDir) {
        Remove-Item -Path $TempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
