<#
.SYNOPSIS
    Cross-platform self-contained release packager for Si Pitung: Legends of Batavia.
    Created by Ariana Mischa Fadhila from Syubadubin Studios.

.DESCRIPTION
    Builds self-contained .NET 10 installers for:
      - Windows x64   (SiPitung-v<Ver>-win-x64-installer.zip + Inno Setup .exe if ISCC.exe is installed)
      - Linux x64     (SiPitung-v<Ver>-linux-x64-installer.tar.gz with POSIX 0755 permissions)
      - macOS arm64   (SiPitung-v<Ver>-macos-arm64-installer.tar.gz with Si Pitung.app bundle)
      - macOS x64     (SiPitung-v<Ver>-macos-x64-installer.tar.gz with Si Pitung.app bundle)
      - Dedicated Co-op Horde Server (win-x64 .zip & linux-x64 .tar.gz)
      - SHA256SUMS.txt
#>
[CmdletBinding()]
param(
    [string]$Version = '1.3.1',
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$gameProj = Join-Path $repoRoot 'src\SiPitung.Game\SiPitung.Game.csproj'
$serverProj = Join-Path $repoRoot 'src\SiPitung.Server\SiPitung.Server.csproj'
$slnPath = Join-Path $repoRoot 'SiPitung.sln'
$packCs = Join-Path $repoRoot 'installer\pack-targz.cs'
$stageRoot = Join-Path $repoRoot 'dist\staging'
$outDir = Join-Path $repoRoot "dist\v$Version"

Write-Host "========================================================================" -ForegroundColor Yellow
Write-Host "  SI PITUNG: LEGENDS OF BATAVIA — Release Packager v$Version" -ForegroundColor Yellow
Write-Host "  Created by Ariana Mischa Fadhila from Syubadubin Studios" -ForegroundColor Cyan
Write-Host "========================================================================" -ForegroundColor Yellow

if (-not $SkipTests) {
    Write-Host "`n[1/7] Verifying Release build & unit test suite..." -ForegroundColor Cyan
    dotnet build $slnPath -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Release build failed.' }
    dotnet test (Join-Path $repoRoot 'tests\SiPitung.Tests\SiPitung.Tests.csproj') -c Release --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Unit tests failed.' }
}

if (Test-Path $stageRoot) { Remove-Item -LiteralPath $stageRoot -Recurse -Force }
if (Test-Path $outDir) { Remove-Item -LiteralPath $outDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageRoot, $outDir -Force | Out-Null

function Publish-Project([string]$proj, [string]$rid, [string]$target) {
    Write-Host "  -> Publishing $(Split-Path -Leaf $proj) for $rid..." -ForegroundColor Gray
    dotnet publish $proj -c Release -r $rid --self-contained true -p:PublishTrimmed=false -p:DebugType=none -p:DebugSymbols=false -o $target
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed for $proj ($rid)" }
}

function Pack-TarGz([string]$srcDir, [string]$destFile, [string]$execNames) {
    dotnet run $packCs -- $srcDir $destFile $execNames
    if ($LASTEXITCODE -ne 0) { throw "pack-targz failed for $destFile" }
}

# --- 2. Windows x64 Game Installer ---
Write-Host "`n[2/7] Building Windows x64 installer..." -ForegroundColor Cyan
$winPub = Join-Path $stageRoot 'win-x64'
Publish-Project $gameProj 'win-x64' $winPub

$winPkg = Join-Path $stageRoot 'pkg-win-x64'
New-Item -ItemType Directory -Path (Join-Path $winPkg 'app') -Force | Out-Null
Copy-Item -Path (Join-Path $winPub '*') -Destination (Join-Path $winPkg 'app') -Recurse -Force
Copy-Item (Join-Path $repoRoot 'installer\windows\Install-SiPitung.bat') $winPkg -Force
Copy-Item (Join-Path $repoRoot 'installer\windows\install-windows.ps1') $winPkg -Force
Copy-Item (Join-Path $repoRoot 'installer\windows\Uninstall-SiPitung.ps1') $winPkg -Force
Copy-Item (Join-Path $repoRoot 'assets\art\SiPitung.ico') $winPkg -Force
Copy-Item (Join-Path $repoRoot 'LICENSE') $winPkg -Force
Set-Content -Path (Join-Path $winPkg 'VERSION.txt') -Value $Version -NoNewline

$winZip = Join-Path $outDir "SiPitung-v$Version-win-x64-installer.zip"
Compress-Archive -Path (Join-Path $winPkg '*') -DestinationPath $winZip -CompressionLevel Optimal -Force
Write-Host ("  [OK] {0} ({1:N2} MB)" -f (Split-Path -Leaf $winZip), ((Get-Item $winZip).Length / 1MB)) -ForegroundColor Green

# Optional Inno Setup .exe if ISCC.exe is installed locally
$isccCandidates = @(
    'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
    'C:\Program Files\Inno Setup 6\ISCC.exe'
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($iscc) {
    Write-Host "  -> Inno Setup detected; compiling native Windows Setup .exe..." -ForegroundColor Cyan
    & $iscc "/DAppVersion=$Version" "/DPublishDir=$winPub" "/DOutputDir=$outDir" (Join-Path $repoRoot 'installer\SiPitung.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed.' }
}

# --- 3. Linux x64 Game Installer ---
Write-Host "`n[3/7] Building Linux x64 installer..." -ForegroundColor Cyan
$linPub = Join-Path $stageRoot 'linux-x64'
Publish-Project $gameProj 'linux-x64' $linPub

$linPkg = Join-Path $stageRoot 'pkg-linux-x64'
New-Item -ItemType Directory -Path (Join-Path $linPkg 'app') -Force | Out-Null
Copy-Item -Path (Join-Path $linPub '*') -Destination (Join-Path $linPkg 'app') -Recurse -Force
Copy-Item (Join-Path $repoRoot 'installer\linux\install.sh') $linPkg -Force
Copy-Item (Join-Path $repoRoot 'installer\linux\uninstall.sh') $linPkg -Force
Copy-Item (Join-Path $repoRoot 'installer\linux\sipitung.desktop') $linPkg -Force
Copy-Item (Join-Path $repoRoot 'assets\art\gunungan_emblem.png') (Join-Path $linPkg 'sipitung.png') -Force
Copy-Item (Join-Path $repoRoot 'LICENSE') $linPkg -Force

$linTar = Join-Path $outDir "SiPitung-v$Version-linux-x64-installer.tar.gz"
Pack-TarGz $linPkg $linTar 'SiPitung;install.sh;uninstall.sh'

# --- 4. macOS Apple Silicon (osx-arm64) & Intel (osx-x64) App Bundle Installers ---
Write-Host "`n[4/7] Building macOS Apple Silicon (arm64) & Intel (x64) .app installers..." -ForegroundColor Cyan
$plistTemplate = Get-Content (Join-Path $repoRoot 'installer\macos\Info.plist.template') -Raw
foreach ($mac in @(
    @{ Rid = 'osx-arm64'; Label = 'arm64' },
    @{ Rid = 'osx-x64';   Label = 'x64' }
)) {
    $pub = Join-Path $stageRoot $mac.Rid
    Publish-Project $gameProj $mac.Rid $pub

    $pkg = Join-Path $stageRoot "pkg-macos-$($mac.Label)"
    $appMacOs = Join-Path $pkg 'Si Pitung.app\Contents\MacOS'
    $appRes = Join-Path $pkg 'Si Pitung.app\Contents\Resources'
    New-Item -ItemType Directory -Path $appMacOs, $appRes -Force | Out-Null

    Copy-Item -Path (Join-Path $pub '*') -Destination $appMacOs -Recurse -Force
    if (Test-Path (Join-Path $appMacOs 'assets')) {
        Move-Item -Path (Join-Path $appMacOs 'assets') -Destination (Join-Path $appRes 'assets') -Force
    }

    $plistOut = $plistTemplate.Replace('__VERSION__', $Version)
    [System.IO.File]::WriteAllText((Join-Path $pkg 'Si Pitung.app\Contents\Info.plist'), $plistOut, [System.Text.UTF8Encoding]::new($false))
    Copy-Item (Join-Path $repoRoot 'assets\art\SiPitung.icns') (Join-Path $appRes 'SiPitung.icns') -Force
    Copy-Item (Join-Path $repoRoot 'installer\macos\Install-SiPitung.command') $pkg -Force
    Copy-Item (Join-Path $repoRoot 'LICENSE') $pkg -Force

    $macTar = Join-Path $outDir "SiPitung-v$Version-macos-$($mac.Label)-installer.tar.gz"
    Pack-TarGz $pkg $macTar 'SiPitung;Install-SiPitung.command'
}

# --- 5. Dedicated Co-op Horde Server (Windows & Linux) ---
Write-Host "`n[5/7] Building Dedicated Co-op Horde Server packages..." -ForegroundColor Cyan
$srvWinPub = Join-Path $stageRoot 'server-win-x64'
Publish-Project $serverProj 'win-x64' $srvWinPub
Copy-Item (Join-Path $repoRoot 'LICENSE') $srvWinPub -Force
$srvWinZip = Join-Path $outDir "SiPitung-Server-v$Version-win-x64.zip"
Compress-Archive -Path (Join-Path $srvWinPub '*') -DestinationPath $srvWinZip -CompressionLevel Optimal -Force
Write-Host ("  [OK] {0} ({1:N2} MB)" -f (Split-Path -Leaf $srvWinZip), ((Get-Item $srvWinZip).Length / 1MB)) -ForegroundColor Green

$srvLinPub = Join-Path $stageRoot 'server-linux-x64'
Publish-Project $serverProj 'linux-x64' $srvLinPub
Copy-Item (Join-Path $repoRoot 'LICENSE') $srvLinPub -Force
$srvLinTar = Join-Path $outDir "SiPitung-Server-v$Version-linux-x64.tar.gz"
Pack-TarGz $srvLinPub $srvLinTar 'SiPitung.Server'

# --- 6. Generate SHA256SUMS.txt ---
Write-Host "`n[6/7] Generating SHA256SUMS.txt..." -ForegroundColor Cyan
$sumLines = @()
Get-ChildItem -Path $outDir -File | Sort-Object Name | ForEach-Object {
    $hash = (Get-FileHash -Path $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $sumLines += "$hash  $($_.Name)"
}
[System.IO.File]::WriteAllText((Join-Path $outDir 'SHA256SUMS.txt'), ($sumLines -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))

# --- 7. Summary ---
Write-Host "`n[7/7] Release artifacts ready in $outDir :" -ForegroundColor Green
Get-ChildItem -Path $outDir -File | Sort-Object Name | ForEach-Object {
    Write-Host ("  - {0,-48} {1,8:N2} MB" -f $_.Name, ($_.Length / 1MB)) -ForegroundColor White
}
