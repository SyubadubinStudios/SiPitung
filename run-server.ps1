<#
.SYNOPSIS
    Launches the Dedicated Co-op Horde SignalR Server (http://localhost:5077)
#>
$ErrorActionPreference = "Stop"
Write-Host "=== Si Pitung Dedicated Co-op Horde Server (SignalR + Virtual Actors) ===" -ForegroundColor Cyan
& dotnet run --project src/SiPitung.Server -c Release --urls "http://localhost:5077"
