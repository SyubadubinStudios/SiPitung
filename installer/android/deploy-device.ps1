<#
.SYNOPSIS
    Installs a Si Pitung APK on a USB-connected Android device and launches it, auto-approving the
    vendor "install via USB" confirmation dialogs (Huawei/EMUI, Xiaomi/MIUI, OPPO/ColorOS, vivo, Samsung...).
    Created by Ariana Mischa Fadhila from Syubadubin Studios.

.EXAMPLE
    ./installer/android/deploy-device.ps1                     # newest APK under dist/android or bin/
    ./installer/android/deploy-device.ps1 -Apk path\to.apk -Serial 32RBB25123201242
    ./installer/android/deploy-device.ps1 -NoLaunch
#>
[CmdletBinding()]
param(
    [string]$Apk = '',
    [string]$Serial = '',
    [string]$Package = 'com.syubadubin.sipitung',
    [int]$TimeoutSeconds = 180,
    [switch]$NoLaunch,
    # Uninstall first when the installed copy was signed with a different key (wipes that copy's saves).
    [switch]$ReplaceIncompatible
)

$ErrorActionPreference = 'Stop'
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent (Split-Path -Parent $scriptDir)

function Find-Adb {
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'),
        $(if ($env:ANDROID_HOME) { Join-Path $env:ANDROID_HOME 'platform-tools\adb.exe' }),
        $(if ($env:ANDROID_SDK_ROOT) { Join-Path $env:ANDROID_SDK_ROOT 'platform-tools\adb.exe' }),
        'C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe'
    ) | Where-Object { $_ -and (Test-Path $_) }
    if ($candidates) { return @($candidates)[0] }
    $cmd = Get-Command adb -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw 'adb not found. Install Android SDK Platform-Tools.'
}

$adb = Find-Adb
$adbArgs = @()
if ($Serial) { $adbArgs += @('-s', $Serial) }

if (-not $Apk) {
    $found = @(Get-ChildItem -Path (Join-Path $repoRoot 'dist\android'), (Join-Path $repoRoot 'src\SiPitung.Android\bin') -Recurse -Filter '*-Signed.apk' -ErrorAction SilentlyContinue) +
             @(Get-ChildItem -Path (Join-Path $repoRoot 'dist\android') -Recurse -Filter 'SiPitung-*.apk' -ErrorAction SilentlyContinue)
    $latest = $found | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $latest) { throw 'No APK found. Build one with installer/android/build-android.ps1 first.' }
    $Apk = $latest.FullName
}
Write-Host "APK    : $Apk" -ForegroundColor Cyan

$devices = & $adb @adbArgs devices | Select-String -Pattern "`tdevice$"
if (-not $devices) { throw 'No authorized Android device connected (check USB debugging).' }
Write-Host "Device : $((& $adb @adbArgs shell getprop ro.product.model).Trim()) / Android $((& $adb @adbArgs shell getprop ro.build.version.release).Trim())" -ForegroundColor Cyan

# Buttons that confirm a USB/ADB install on common Android skins (EN + ID + other common UI languages).
$approveLabels = @(
    'LANJUTKAN', 'Lanjutkan', 'PASANG', 'Pasang', 'INSTAL', 'Instal', 'TETAP PASANG', 'Tetap pasang', 'IZINKAN', 'Izinkan',
    'CONTINUE', 'Continue', 'INSTALL', 'Install', 'INSTALL ANYWAY', 'Install anyway', 'ALLOW', 'Allow', 'OK',
    'Continue installation', 'Install via USB', 'Accept', 'ACCEPT'
)

$logFile = [IO.Path]::GetTempFileName()
$errFile = [IO.Path]::GetTempFileName()
$installArgs = @($adbArgs + @('install', '-r', '-g', $Apk))
$proc = Start-Process -FilePath $adb -ArgumentList $installArgs -NoNewWindow -PassThru -RedirectStandardOutput $logFile -RedirectStandardError $errFile

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$env:MSYS_NO_PATHCONV = '1'
$pendingKey = ''
$lastTapKey = ''
$lastTapAt = [datetime]::MinValue
while (-not $proc.HasExited -and (Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 700
    try {
        & $adb @adbArgs shell uiautomator dump /sdcard/sipitung_ui.xml 2>$null | Out-Null
        $raw = (& $adb @adbArgs shell cat /sdcard/sipitung_ui.xml 2>$null) -join ''
        if (-not $raw -or -not $raw.StartsWith('<?xml')) { continue }
        [xml]$ui = $raw

        # Pick the approval button: enabled, outside the game, label in the allow-list. Prefer real Buttons;
        # some skins render the label as a TextView inside a clickable container, so TextViews are a fallback.
        $candidate = $null
        foreach ($n in $ui.SelectNodes('//node[@text!="" or @content-desc!=""]')) {
            $label = $n.text
            if (-not $label) { $label = $n.'content-desc' }
            if (-not $label -or ($approveLabels -notcontains $label.Trim())) { continue }
            if ($n.package -eq $Package -or $n.enabled -ne 'true') { continue }
            if (-not $candidate -or ($n.class -eq 'android.widget.Button' -and $candidate.class -ne 'android.widget.Button')) { $candidate = $n }
        }
        if (-not $candidate) { $pendingKey = ''; continue }

        # Security-scan screens re-layout while they load: only tap once the button has stayed put for two dumps.
        $key = "$($candidate.package)|$($candidate.text)|$($candidate.bounds)"
        if ($key -ne $pendingKey) { $pendingKey = $key; continue }
        if ($key -eq $lastTapKey -and ((Get-Date) - $lastTapAt).TotalSeconds -lt 4) { continue }

        if ($candidate.bounds -match '\[(\d+),(\d+)\]\[(\d+),(\d+)\]') {
            $x = [int](([int]$Matches[1] + [int]$Matches[3]) / 2)
            $y = [int](([int]$Matches[2] + [int]$Matches[4]) / 2)
            Write-Host "  auto-approve: tapping '$($candidate.text)$($candidate.'content-desc')' at ($x,$y) [$($candidate.package)]" -ForegroundColor Yellow
            & $adb @adbArgs shell input tap $x $y | Out-Null
            $lastTapKey = $key
            $lastTapAt = Get-Date
            $pendingKey = ''
        }
    } catch {
        # UI dumps can fail during screen transitions; just retry.
    }
}
if (-not $proc.HasExited) { $proc.Kill(); throw "Install timed out after $TimeoutSeconds s." }
$proc.WaitForExit()
$out = (Get-Content $logFile -Raw) + (Get-Content $errFile -Raw)
Remove-Item $logFile, $errFile -ErrorAction SilentlyContinue
Write-Host $out.Trim()
if ($out -match 'INSTALL_FAILED_UPDATE_INCOMPATIBLE' -and $ReplaceIncompatible) {
    Write-Host 'Installed copy has a different signature: uninstalling and retrying...' -ForegroundColor Yellow
    & $adb @adbArgs uninstall $Package | Out-Null
    $retry = @{ Apk = $Apk; Package = $Package; TimeoutSeconds = $TimeoutSeconds }
    if ($Serial) { $retry.Serial = $Serial }
    if ($NoLaunch) { $retry.NoLaunch = $true }
    & $MyInvocation.MyCommand.Path @retry
    return
}
if ($out -notmatch 'Success') { throw 'adb install failed (use -ReplaceIncompatible if the signing key changed).' }

if (-not $NoLaunch) {
    $ErrorActionPreference = 'Continue' # monkey prints its arguments to stderr
    & $adb @adbArgs shell input keyevent KEYCODE_WAKEUP | Out-Null
    & $adb @adbArgs shell am start -n "$Package/crc64272fc52d886c296b.MainActivity" 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) { & $adb @adbArgs shell monkey -p $Package -c android.intent.category.LAUNCHER 1 2>&1 | Out-Null }
    Write-Host "Launched $Package" -ForegroundColor Green
}
