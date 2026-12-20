@echo off
rem Monitor-Maintainer: entfernt die installierte App. Profile bleiben erhalten.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build\install.ps1" -Uninstall
pause
