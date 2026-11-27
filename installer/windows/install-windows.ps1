[CmdletBinding()]
param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'SyubadubinStudios\SiPitung'),
    [switch]$Silent,
    [switch]$NoDesktopShortcut,
    [switch]$LaunchAfterInstall
)

$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$payloadDir = Join-Path $scriptDir 'app'
if (-not (Test-Path (Join-Path $payloadDir 'SiPitung.exe'))) {
    throw "Installer payload not found at '$payloadDir'. Please extract the full installer archive before running."
}

$appName = 'Si Pitung: Legends of Batavia'
$publisher = 'Syubadubin Studios (Ariana Mischa Fadhila)'
$version = '1.3.1'
if (Test-Path (Join-Path $scriptDir 'VERSION.txt')) {
    $version = (Get-Content (Join-Path $scriptDir 'VERSION.txt') -Raw).Trim()
}

Write-Host "Installing $appName v$version" -ForegroundColor Yellow
Write-Host "Target directory: $InstallDir" -ForegroundColor Cyan

New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null

Write-Host "Copying game binaries and Nusantara assets..." -ForegroundColor Gray
Copy-Item -Path (Join-Path $payloadDir '*') -Destination $InstallDir -Recurse -Force

foreach ($extra in @('Uninstall-SiPitung.ps1', 'LICENSE', 'SiPitung.ico')) {
    $srcFile = Join-Path $scriptDir $extra
    if (Test-Path $srcFile) {
        Copy-Item -LiteralPath $srcFile -Destination (Join-Path $InstallDir $extra) -Force
    }
}

$exePath = Join-Path $InstallDir 'SiPitung.exe'
$icoPath = Join-Path $InstallDir 'SiPitung.ico'
$uninstScript = Join-Path $InstallDir 'Uninstall-SiPitung.ps1'

# Create Start Menu & Desktop shortcuts
$wsh = New-Object -ComObject WScript.Shell

$startMenuDir = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Syubadubin Studios'
New-Item -ItemType Directory -Path $startMenuDir -Force | Out-Null

$smShortcut = $wsh.CreateShortcut((Join-Path $startMenuDir 'Si Pitung - Legends of Batavia.lnk'))
$smShortcut.TargetPath = $exePath
$smShortcut.WorkingDirectory = $InstallDir
if (Test-Path $icoPath) { $smShortcut.IconLocation = "$icoPath,0" }
$smShortcut.Description = "$appName — $publisher"
$smShortcut.Save()

$uninstShortcut = $wsh.CreateShortcut((Join-Path $startMenuDir 'Uninstall Si Pitung.lnk'))
$uninstShortcut.TargetPath = 'powershell.exe'
$uninstShortcut.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$uninstScript`""
$uninstShortcut.WorkingDirectory = $InstallDir
$uninstShortcut.Description = "Uninstall $appName"
$uninstShortcut.Save()

if (-not $NoDesktopShortcut) {
    $desktopPath = [Environment]::GetFolderPath('Desktop')
    if (-not [string]::IsNullOrWhiteSpace($desktopPath) -and (Test-Path $desktopPath)) {
        $deskShortcut = $wsh.CreateShortcut((Join-Path $desktopPath 'Si Pitung - Legends of Batavia.lnk'))
        $deskShortcut.TargetPath = $exePath
        $deskShortcut.WorkingDirectory = $InstallDir
        if (Test-Path $icoPath) { $deskShortcut.IconLocation = "$icoPath,0" }
        $deskShortcut.Description = "$appName — $publisher"
        $deskShortcut.Save()
    }
}

# Register in Windows Installed Apps (per-user HKCU, no UAC admin prompt required)
$regKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SiPitung'
New-Item -Path $regKey -Force | Out-Null
$sizeKB = [int]([math]::Round(((Get-ChildItem -Path $InstallDir -Recurse -File | Measure-Object Length -Sum).Sum / 1KB)))
Set-ItemProperty -Path $regKey -Name 'DisplayName' -Value $appName
Set-ItemProperty -Path $regKey -Name 'DisplayVersion' -Value $version
Set-ItemProperty -Path $regKey -Name 'Publisher' -Value $publisher
Set-ItemProperty -Path $regKey -Name 'InstallLocation' -Value $InstallDir
Set-ItemProperty -Path $regKey -Name 'DisplayIcon' -Value $(if (Test-Path $icoPath) { $icoPath } else { $exePath })
Set-ItemProperty -Path $regKey -Name 'UninstallString' -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$uninstScript`""
Set-ItemProperty -Path $regKey -Name 'URLInfoAbout' -Value 'https://github.com/SyubadubinStudios/SiPitung'
Set-ItemProperty -Path $regKey -Name 'NoModify' -Value 1 -Type DWord
Set-ItemProperty -Path $regKey -Name 'NoRepair' -Value 1 -Type DWord
Set-ItemProperty -Path $regKey -Name 'EstimatedSize' -Value $sizeKB -Type DWord

Write-Host ""
Write-Host "[OK] $appName v$version installed successfully!" -ForegroundColor Green
Write-Host "     Location   : $InstallDir" -ForegroundColor White
Write-Host "     Start Menu : Syubadubin Studios -> Si Pitung - Legends of Batavia" -ForegroundColor White
if (-not $NoDesktopShortcut) {
    Write-Host "     Desktop    : Si Pitung - Legends of Batavia shortcut created" -ForegroundColor White
}

if ($LaunchAfterInstall) {
    Start-Process -FilePath $exePath -WorkingDirectory $InstallDir
}
elseif (-not $Silent) {
    $ans = Read-Host 'Launch Si Pitung: Legends of Batavia now? (Y/n)'
    if ([string]::IsNullOrWhiteSpace($ans) -or $ans -match '^[Yy]') {
        Start-Process -FilePath $exePath -WorkingDirectory $InstallDir
    }
}
