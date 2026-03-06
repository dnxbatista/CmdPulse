# CmdPulse Build and Release Script
# This script builds the application in Release mode and creates the installer

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  CmdPulse Build and Release Script" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# Step 1: Clean previous builds
Write-Host "[1/4] Cleaning previous builds..." -ForegroundColor Yellow
if (Test-Path "CmdPulse\bin\Release") {
    Remove-Item -Path "CmdPulse\bin\Release" -Recurse -Force
    Write-Host "      Cleaned bin\Release folder" -ForegroundColor Green
}
if (Test-Path "CmdPulse\obj\Release") {
    Remove-Item -Path "CmdPulse\obj\Release" -Recurse -Force
    Write-Host "      Cleaned obj\Release folder" -ForegroundColor Green
}
if (Test-Path "installer") {
    Remove-Item -Path "installer" -Recurse -Force
    Write-Host "      Cleaned installer folder" -ForegroundColor Green
}
Write-Host ""

# Step 2: Restore dependencies
Write-Host "[2/4] Restoring NuGet packages..." -ForegroundColor Yellow
dotnet restore CmdPulse\CmdPulse.csproj
if ($LASTEXITCODE -ne 0) {
    Write-Host "      ERROR: Failed to restore packages" -ForegroundColor Red
    exit 1
}
Write-Host "      Packages restored successfully" -ForegroundColor Green
Write-Host ""

# Step 3: Build and publish
Write-Host "[3/4] Building Release version..." -ForegroundColor Yellow
dotnet publish CmdPulse\CmdPulse.csproj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:PublishReadyToRun=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true

if ($LASTEXITCODE -ne 0) {
    Write-Host "      ERROR: Build failed" -ForegroundColor Red
    exit 1
}
Write-Host "      Build completed successfully" -ForegroundColor Green
Write-Host ""

# Step 4: Create installer (if Inno Setup is available)
Write-Host "[4/4] Creating installer..." -ForegroundColor Yellow
$innoSetupPath = "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"

if (Test-Path $innoSetupPath) {
    & $innoSetupPath "CmdPulse-Setup.iss"
    
    if ($LASTEXITCODE -eq 0) {
        Write-Host "      Installer created successfully!" -ForegroundColor Green
        Write-Host ""
        Write-Host "========================================" -ForegroundColor Cyan
        Write-Host "  Build Complete!" -ForegroundColor Green
        Write-Host "========================================" -ForegroundColor Cyan
        Write-Host "Executable: CmdPulse\bin\Release\net10.0-windows\win-x64\publish\CmdPulse.exe" -ForegroundColor White
        Write-Host "Installer:  installer\CmdPulse-Setup-1.0.0.exe" -ForegroundColor White
    } else {
        Write-Host "      ERROR: Installer creation failed" -ForegroundColor Red
        exit 1
    }
} else {
    Write-Host "      WARNING: Inno Setup not found at:" -ForegroundColor Yellow
    Write-Host "      $innoSetupPath" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "      Download Inno Setup from: https://jrsoftware.org/isdl.php" -ForegroundColor Yellow
    Write-Host "      After installation, run this script again to create the installer." -ForegroundColor Yellow
    Write-Host ""
    Write-Host "========================================" -ForegroundColor Cyan
    Write-Host "  Build Complete (No Installer)" -ForegroundColor Yellow
    Write-Host "========================================" -ForegroundColor Cyan
    Write-Host "Executable: CmdPulse\bin\Release\net10.0-windows\win-x64\publish\CmdPulse.exe" -ForegroundColor White
}

Write-Host ""
