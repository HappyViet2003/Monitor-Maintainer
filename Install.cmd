@echo off
rem Monitor-Maintainer: baut die App neu und installiert sie fuer den aktuellen Benutzer (Startmenue, keine Adminrechte).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build\install.ps1" -Rebuild %*
pause
