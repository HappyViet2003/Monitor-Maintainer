@echo off
rem Monitor-Maintainer: startet die App; baut sie vorher, falls dist\Monitor-Maintainer.exe fehlt.
setlocal
set "DIR=%~dp0"
if not exist "%DIR%dist\Monitor-Maintainer.exe" (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%DIR%build\publish.ps1"
  if errorlevel 1 ( pause & exit /b 1 )
)
start "" "%DIR%dist\Monitor-Maintainer.exe"
