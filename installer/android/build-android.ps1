<#
.SYNOPSIS
    Builds the signed Android release of Si Pitung: Legends of Batavia:
      - SiPitung-v<Ver>-android-playstore.aab   (upload to Google Play Console)
      - SiPitung-v<Ver>-android-arm64.apk       (direct install / QA devices)
      - SHA256SUMS-android.txt
    Created by Ariana Mischa Fadhila from Syubadubin Studios.

.DESCRIPTION
    1. Builds libraylib.so with the NDK if it is missing (installer/android/build-raylib-android.ps1).
    2. Creates the Google Play *upload* keystore on first run (installer/android/keystore/, git-ignored)
       and writes signing.props, which SiPitung.Android.csproj imports for Release signing.
    3. Publishes Release (Mono full AOT) as .aab and .apk.

    NOTE: always test on devices with Release builds. Debug builds of a NativeActivity-hosted .NET app
    run the game loop on raylib's native thread under the Mono debugger/JIT and can deadlock at start-up.

.EXAMPLE
    ./installer/android/build-android.ps1
    ./installer/android/build-android.ps1 -Version 1.3.2 -VersionCode 10302 -Deploy
#>
[CmdletBinding()]
param(
    [string]$Version = '1.3.2',
    [int]$VersionCode = 0,
    [switch]$Deploy,
    [switch]$SkipAab
)

$ErrorActionPreference = 'Stop'
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent (Split-Path -Parent $scriptDir)
$proj = Join-Path $repoRoot 'src\SiPitung.Android\SiPitung.Android.csproj'
$keyDir = Join-Path $scriptDir 'keystore'
$keystore = Join-Path $keyDir 'sipitung-upload.keystore'
$propsFile = Join-Path $keyDir 'signing.props'
$outDir = Join-Path $repoRoot "dist\android\v$Version"
$stage = Join-Path $repoRoot 'dist\android\_publish'

if ($VersionCode -le 0) {
    $p = $Version.Split('.') + @('0', '0', '0')
    $VersionCode = [int]$p[0] * 10000 + [int]$p[1] * 100 + [int]$p[2]
}

Write-Host '========================================================================' -ForegroundColor Yellow
Write-Host "  SI PITUNG: LEGENDS OF BATAVIA — Android Release v$Version ($VersionCode)" -ForegroundColor Yellow
Write-Host '  Created by Ariana Mischa Fadhila from Syubadubin Studios' -ForegroundColor Cyan
Write-Host '========================================================================' -ForegroundColor Yellow

# --- 1. Native raylib ---
$so = Join-Path $repoRoot 'src\SiPitung.Android\lib\arm64-v8a\libraylib.so'
if (-not (Test-Path $so)) {
    Write-Host "`n[1/4] Building libraylib.so (NDK)..." -ForegroundColor Cyan
    & (Join-Path $scriptDir 'build-raylib-android.ps1')
} else {
    Write-Host "`n[1/4] libraylib.so present ($([int]((Get-Item $so).Length / 1KB)) KB)" -ForegroundColor Cyan
}

# --- 2. Upload keystore ---
Write-Host "`n[2/4] Upload keystore..." -ForegroundColor Cyan
if (-not (Test-Path $keystore)) {
    $keytool = Get-Command keytool -ErrorAction SilentlyContinue
    if (-not $keytool -and $env:JAVA_HOME) { $keytool = Get-Item (Join-Path $env:JAVA_HOME 'bin\keytool.exe') -ErrorAction SilentlyContinue }
    if (-not $keytool) { throw 'keytool not found (install a JDK 17+ and set JAVA_HOME).' }
    $keytoolPath = if ($keytool -is [System.Management.Automation.CommandInfo]) { $keytool.Source } else { $keytool.FullName }

    New-Item -ItemType Directory -Force -Path $keyDir | Out-Null
    $bytes = New-Object byte[] 24
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $pass = [Convert]::ToBase64String($bytes).Replace('+', 'A').Replace('/', 'B').Replace('=', '')
    & $keytoolPath -genkeypair -v -keystore $keystore -storetype PKCS12 -alias sipitung-upload -keyalg RSA -keysize 4096 -validity 10000 `
        -storepass $pass -keypass $pass -dname 'CN=Syubadubin Studios, OU=Games, O=Syubadubin Studios, L=Jakarta, C=ID' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'keytool failed.' }
    @"
<Project>
  <!-- Google Play UPLOAD key for Si Pitung. NEVER commit this file or the keystore. Back both up securely. -->
  <PropertyGroup>
    <SiPitungKeystore>$keystore</SiPitungKeystore>
    <SiPitungKeyAlias>sipitung-upload</SiPitungKeyAlias>
    <SiPitungKeyPass>$pass</SiPitungKeyPass>
    <SiPitungStorePass>$pass</SiPitungStorePass>
  </PropertyGroup>
</Project>
"@ | Set-Content -Path $propsFile -Encoding UTF8
    Write-Host "  Created $keystore" -ForegroundColor Green
    Write-Host '  !! Back up the keystore + signing.props now: losing them means requesting an upload-key reset from Google.' -ForegroundColor Yellow
} else {
    Write-Host "  Using $keystore" -ForegroundColor Gray
}

# --- 3. Publish ---
Write-Host "`n[3/4] Publishing Release (Mono AOT)..." -ForegroundColor Cyan
if (Test-Path $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $outDir, $stage | Out-Null
$formats = if ($SkipAab) { @('apk') } else { @('aab', 'apk') }
$artifacts = @()
foreach ($fmt in $formats) {
    Write-Host "  -> .$fmt" -ForegroundColor Gray
    dotnet publish $proj -c Release -f net10.0-android "-p:AndroidPackageFormats=$fmt" "-p:ApplicationDisplayVersion=$Version" "-p:ApplicationVersion=$VersionCode" -o $stage
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish ($fmt) failed." }
    # Each publish clears the other package format from the output folder: collect it right away.
    $pkg = Get-ChildItem $stage -Filter "*-Signed.$fmt" | Select-Object -First 1
    if (-not $pkg) { throw "Signed .$fmt not produced." }
    $name = if ($fmt -eq 'aab') { "SiPitung-v$Version-android-playstore.aab" } else { "SiPitung-v$Version-android-arm64.apk" }
    $dest = Join-Path $outDir $name
    Copy-Item $pkg.FullName $dest -Force
    $artifacts += $dest
}
$apkOut = Join-Path $outDir "SiPitung-v$Version-android-arm64.apk"

# --- 4. Checksums ---
Write-Host "`n[4/4] Checksums..." -ForegroundColor Cyan
$sumFile = Join-Path $outDir 'SHA256SUMS-android.txt'
$artifacts | ForEach-Object {
    $h = (Get-FileHash $_ -Algorithm SHA256).Hash.ToLowerInvariant()
    "$h  $(Split-Path -Leaf $_)"
} | Set-Content -Path $sumFile -Encoding ASCII
Get-Content $sumFile
$artifacts | ForEach-Object { Write-Host ("  {0}  ({1:N1} MB)" -f $_, ((Get-Item $_).Length / 1MB)) -ForegroundColor Green }

if ($Deploy) {
    & (Join-Path $scriptDir 'deploy-device.ps1') -Apk $apkOut
}
