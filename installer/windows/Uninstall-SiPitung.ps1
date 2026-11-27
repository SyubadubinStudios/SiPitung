[CmdletBinding()]
param(
    [switch]$RemoveSaves,
    [switch]$Silent
)

$ErrorActionPreference = 'SilentlyContinue'
$appName = 'Si Pitung: Legends of Batavia'
$regKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SiPitung'
$installDir = Join-Path $env:LOCALAPPDATA 'SyubadubinStudios\SiPitung'
if (Test-Path $regKey) {
    $loc = (Get-ItemProperty -Path $regKey -Name 'InstallLocation').InstallLocation
    if (-not [string]::IsNullOrWhiteSpace($loc)) { $installDir = $loc }
}

if (-not $Silent) {
    Write-Host "Uninstalling $appName from $installDir..." -ForegroundColor Yellow
}

# Remove shortcuts
$desktopShortcut = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Si Pitung - Legends of Batavia.lnk'
if (Test-Path $desktopShortcut) { Remove-Item -LiteralPath $desktopShortcut -Force }

$startMenuDir = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Syubadubin Studios'
if (Test-Path $startMenuDir) { Remove-Item -LiteralPath $startMenuDir -Recurse -Force }

# Remove Uninstall registry key
if (Test-Path $regKey) { Remove-Item -Path $regKey -Recurse -Force }

# Remove installed files (preserve saves unless -RemoveSaves)
if (Test-Path $installDir) {
    if ($RemoveSaves) {
        Remove-Item -LiteralPath $installDir -Recurse -Force
    }
    else {
        Get-ChildItem -Path $installDir -Force | Where-Object { $_.Name -notin @('saves') } | Remove-Item -Recurse -Force
        if ((Get-ChildItem -Path $installDir -Force | Measure-Object).Count -eq 0) {
            Remove-Item -LiteralPath $installDir -Force
        }
    }
}

Write-Host "[OK] $appName has been uninstalled." -ForegroundColor Green
if (-not $Silent) { Read-Host 'Press Enter to close' | Out-Null }
