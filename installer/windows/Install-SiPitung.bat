@echo off
title Si Pitung: Legends of Batavia — Windows Installer
echo ========================================================================
echo   SI PITUNG: LEGENDS OF BATAVIA — Windows Installer
echo   Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios
echo ========================================================================
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install-windows.ps1" %*
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo [ERROR] Installation failed with exit code %ERRORLEVEL%.
    pause
    exit /b %ERRORLEVEL%
)
echo.
pause
