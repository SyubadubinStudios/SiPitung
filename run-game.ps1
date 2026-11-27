<#
.SYNOPSIS
    Launches Si Pitung: Legends of Batavia (Created by Ariana Mischa Fadhila — Syubadubin Studios)
#>
param(
    [switch]$English
)
$ErrorActionPreference = "Stop"
Write-Host "=== Si Pitung: Legends of Batavia (Syubadubin Studios) ===" -ForegroundColor Yellow
$argsList = @("run", "--project", "src/SiPitung.Game", "-c", "Release")
if ($English) { $argsList += @("--", "--en") }
& dotnet @argsList
