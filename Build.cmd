@echo off
rem Monitor-Maintainer: baut dist\Monitor-Maintainer.exe neu. Optionen werden an build\publish.ps1 weitergegeben (z. B. -Test).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build\publish.ps1" %*
pause
