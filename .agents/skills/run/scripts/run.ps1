# PureGram Desktop (Unigram) Fast Incremental Run Script
param(
    [switch]$SkipBuild = $false,
    [string]$Configuration = "Debug",
    [string]$Platform = "x64"
)

$ErrorActionPreference = "Stop"
$appPackageFamily = "38833FF26BA1D.UnigramExperimental_g9c9v27vpyspw"
$appId = "App"

Write-Host "==========================================" -ForegroundColor Cyan
Write-Host "PureGram Fast Inner-Loop Run" -ForegroundColor Cyan
Write-Host "==========================================" -ForegroundColor Cyan

# 1. Terminate running instance if any
$running = Get-Process -Name "Telegram" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "Stopping existing Telegram process (PID: $($running.Id))..." -ForegroundColor Yellow
    Stop-Process -Name "Telegram" -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 800
}

# 2. Incremental Build (if not skipped)
if (-not $SkipBuild) {
    Write-Host "Running fast incremental build on Telegram.csproj..." -ForegroundColor Cyan
    
    $msbuild = "C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\amd64\MSBuild.exe"
    if (-not (Test-Path $msbuild)) {
        $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
        if (Test-Path $vswhere) {
            $vsPath = & $vswhere -latest -products * -property installationPath
            if ($vsPath) {
                $candidate = Join-Path $vsPath "MSBuild\Current\Bin\amd64\MSBuild.exe"
                if (Test-Path $candidate) { $msbuild = $candidate }
            }
        }
    }

    if (-not (Test-Path $msbuild)) {
        throw "MSBuild.exe could not be found. Please ensure Build Tools / Visual Studio is installed."
    }

    $projectPath = "Telegram\Telegram.csproj"
    & $msbuild $projectPath /p:Configuration=$Configuration /p:Platform=$Platform /verbosity:minimal /m
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed with exit code $LASTEXITCODE."
    }
    Write-Host "Build succeeded!" -ForegroundColor Green
}

# 3. Synchronize binaries into development package layout
Write-Host "Synchronizing development layout..." -ForegroundColor Cyan
$targetDir = "Telegram.Msix\bin\$Platform\$Configuration"
$sourceDir = "Telegram\bin\$Platform\$Configuration"

# Ensure entrypoint target directory exists
if (-not (Test-Path "$targetDir\entrypoint")) {
    New-Item -ItemType Directory -Path "$targetDir\entrypoint" -Force | Out-Null
}

# Root launcher (8KB native bridge)
if (Test-Path "$sourceDir\Core\Telegram.exe") {
    Copy-Item "$sourceDir\Core\Telegram.exe" "$targetDir\Telegram.exe" -Force
} elseif (Test-Path "Telegram.Msix\obj\$Platform\$Configuration\PackageLayout\Telegram.exe") {
    Copy-Item "Telegram.Msix\obj\$Platform\$Configuration\PackageLayout\Telegram.exe" "$targetDir\Telegram.exe" -Force
}

# Managed entrypoint (17MB app binary)
if (Test-Path "$sourceDir\Telegram.exe") {
    Copy-Item "$sourceDir\Telegram.exe" "$targetDir\entrypoint\Telegram.exe" -Force
}

# Resources PRI
if (Test-Path "$sourceDir\resources.pri") {
    Copy-Item "$sourceDir\resources.pri" "$targetDir\resources.pri" -Force
}

# 4. Launch Application
Write-Host "Launching application..." -ForegroundColor Cyan
cmd.exe /c "start shell:AppsFolder\$appPackageFamily!$appId"

# 5. Verify process startup
Start-Sleep -Seconds 2
$newProcess = Get-Process -Name "Telegram" -ErrorAction SilentlyContinue
if ($newProcess) {
    Write-Host "Application running successfully! (PID: $($newProcess.Id), RAM: $([math]::Round($newProcess.WorkingSet64 / 1MB, 1)) MB)" -ForegroundColor Green
} else {
    Write-Host "Process not detected immediately. Checking again in 2 seconds..." -ForegroundColor Yellow
    Start-Sleep -Seconds 2
    $newProcess = Get-Process -Name "Telegram" -ErrorAction SilentlyContinue
    if ($newProcess) {
        Write-Host "Application running successfully! (PID: $($newProcess.Id))" -ForegroundColor Green
    } else {
        Write-Host "Application failed to start. Check Event Viewer." -ForegroundColor Red
    }
}
