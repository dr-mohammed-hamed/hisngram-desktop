# PureGram Desktop (Unigram) Fast Incremental Run Script
param(
    [switch]$SkipBuild = $false,
    [string]$Configuration = "Debug",
    [string]$Platform = "x64"
)

$ErrorActionPreference = "Stop"
$pkg = Get-AppxPackage *PureGram* -ErrorAction SilentlyContinue | Select-Object -First 1
if ($pkg) {
    $appPackageFamily = $pkg.PackageFamilyName
} else {
    $pkg = Get-AppxPackage *Unigram* -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($pkg) {
        $appPackageFamily = $pkg.PackageFamilyName
    } else {
        $appPackageFamily = "38833FF26BA1D.PureGramExperimental_g9c9v27vpyspw"
    }
}
$appId = "App"

Write-Host "==========================================" -ForegroundColor Cyan
Write-Host "PureGram Fast Inner-Loop Run" -ForegroundColor Cyan
Write-Host "==========================================" -ForegroundColor Cyan

# 1. Terminate running instances (both main app and notification stub)
cmd.exe /c "taskkill /F /IM Telegram.exe /IM Telegram.Stub.exe 2>nul" | Out-Null
Start-Sleep -Milliseconds 1500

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

function Copy-FileSafe($src, $dst) {
    if (Test-Path $src) {
        try {
            Copy-Item $src $dst -Force -ErrorAction Stop
        } catch {
            $tempDst = "$dst.old"
            try {
                if (Test-Path $tempDst) { Remove-Item $tempDst -Force -ErrorAction SilentlyContinue }
                Move-Item $dst $tempDst -Force -ErrorAction Stop
                Copy-Item $src $dst -Force -ErrorAction Stop
                Remove-Item $tempDst -Force -ErrorAction SilentlyContinue
                Write-Host "Replaced locked file $dst via temporary move." -ForegroundColor Yellow
            } catch {
                Write-Host "Notice: $dst was in use by Windows; preserved." -ForegroundColor Gray
            }
        }
    }
}

# Managed entrypoint (17MB app binary)
Copy-FileSafe "$sourceDir\Telegram.exe" "$targetDir\entrypoint\Telegram.exe"

# Resources PRI & XAML Root XML
Copy-FileSafe "$sourceDir\resources.pri" "$targetDir\resources.pri"
Copy-FileSafe "$sourceDir\Telegram.xr.xml" "$targetDir\Telegram.xr.xml"
if (Test-Path "$sourceDir\Telegram.pdb") {
    Copy-FileSafe "$sourceDir\Telegram.pdb" "$targetDir\Telegram.pdb"
    Copy-FileSafe "$sourceDir\Telegram.pdb" "$targetDir\entrypoint\Telegram.pdb"
}
# Synchronize all compiled XBF files and UI directories
Get-ChildItem -Path $sourceDir -Filter "*.xbf" -Recurse | ForEach-Object {
    $rel = $_.FullName.Substring((Resolve-Path $sourceDir).Path.Length + 1)
    $destFile = Join-Path $targetDir $rel
    $destDir = Split-Path $destFile -Parent
    if (-not (Test-Path $destDir)) {
        New-Item -ItemType Directory -Path $destDir -Force | Out-Null
    }
    if ((-not (Test-Path $destFile)) -or ($_.LastWriteTime -gt (Get-Item $destFile).LastWriteTime)) {
        Copy-Item $_.FullName $destFile -Force
    }
}

# Telegram.Stub background notification runner
$stubCs = "Telegram.Stub\Program.cs"
$stubRes = "Telegram.Stub\Resources.res"
$stubSource = "Telegram.Stub\bin\Debug\net10.0-windows10.0.18362.0\win-x64\publish\Telegram.Stub.exe"
$needsStubRebuild = (-not (Test-Path $stubSource)) `
    -or ((Test-Path $stubCs) -and ((Get-Item $stubCs).LastWriteTime -gt (Get-Item $stubSource).LastWriteTime)) `
    -or ((Test-Path $stubRes) -and ((Get-Item $stubRes).LastWriteTime -gt (Get-Item $stubSource).LastWriteTime))

if ($needsStubRebuild) {
    Write-Host "Rebuilding Telegram.Stub..." -ForegroundColor Cyan
    cmd.exe /c "dotnet publish Telegram.Stub\Telegram.Stub.csproj -c Debug -r win-x64 -v:q" | Out-Null
}
if (Test-Path $stubSource) {
    if (-not (Test-Path "$targetDir\Telegram.Stub")) {
        New-Item -ItemType Directory -Path "$targetDir\Telegram.Stub" -Force | Out-Null
    }
    Copy-Item $stubSource "$targetDir\Telegram.Stub\Telegram.Stub.exe" -Force
}

# Assets Logos and Tray
if (Test-Path "Telegram\Assets\Logos") {
    if (-not (Test-Path "$targetDir\Assets\Logos")) {
        New-Item -ItemType Directory -Path "$targetDir\Assets\Logos" -Force | Out-Null
    }
    Copy-Item "Telegram\Assets\Logos\*" "$targetDir\Assets\Logos\" -Force
}
if (Test-Path "Telegram\Assets\Tray") {
    if (-not (Test-Path "$targetDir\Assets\Tray")) {
        New-Item -ItemType Directory -Path "$targetDir\Assets\Tray" -Force | Out-Null
    }
    Copy-Item "Telegram\Assets\Tray\*" "$targetDir\Assets\Tray\" -Force

    if (-not (Test-Path "$targetDir\entrypoint\Assets\Tray")) {
        New-Item -ItemType Directory -Path "$targetDir\entrypoint\Assets\Tray" -Force | Out-Null
    }
    Copy-Item "Telegram\Assets\Tray\*" "$targetDir\entrypoint\Assets\Tray\" -Force
}
if (Test-Path "Telegram\Assets\PureGram") {
    if (-not (Test-Path "$targetDir\Assets\PureGram")) {
        New-Item -ItemType Directory -Path "$targetDir\Assets\PureGram" -Force | Out-Null
    }
    Copy-Item "Telegram\Assets\PureGram\*" "$targetDir\Assets\PureGram\" -Force

    if (-not (Test-Path "$targetDir\entrypoint\Assets\PureGram")) {
        New-Item -ItemType Directory -Path "$targetDir\entrypoint\Assets\PureGram" -Force | Out-Null
    }
    Copy-Item "Telegram\Assets\PureGram\*" "$targetDir\entrypoint\Assets\PureGram\" -Force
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
