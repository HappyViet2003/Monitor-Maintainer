<#
.SYNOPSIS
    Installiert Monitor-Maintainer für den aktuellen Benutzer oder entfernt ihn wieder.

.DESCRIPTION
    Kopiert dist\Monitor-Maintainer.exe nach %LOCALAPPDATA%\Programs\Monitor-Maintainer
    und legt eine Verknüpfung im Startmenü an. Keine Administratorrechte nötig.
    Baut die EXE vorher, falls sie fehlt (oder immer mit -Rebuild).

    -Uninstall  entfernt EXE, Startmenü-Verknüpfung und den Autostart-Eintrag.
                Profile und Einstellungen in %APPDATA%\Monitor-Maintainer bleiben erhalten.

.EXAMPLE
    ./build/install.ps1
    ./build/install.ps1 -Uninstall
#>
[CmdletBinding()]
param(
    [switch]$Uninstall,
    [switch]$Rebuild,
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\Monitor-Maintainer'),
    [string]$ShortcutDir = [Environment]::GetFolderPath('Programs'),
    [string]$RunKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exeName = 'Monitor-Maintainer.exe'
$installedExe = Join-Path $InstallDir $exeName
$shortcut = Join-Path $ShortcutDir 'Monitor Maintainer.lnk'
# Same value name the app uses for its autostart setting.
$runValue = 'Monitor-Maintainer'

function Stop-InstalledApp {
    Get-Process -Name 'Monitor-Maintainer' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -eq $installedExe } |
        ForEach-Object {
            Write-Host '==> Beende laufende App'
            $_.Kill()
            $_.WaitForExit(5000) | Out-Null
        }
}

if ($Uninstall) {
    Stop-InstalledApp
    if (Test-Path $InstallDir) { Remove-Item $InstallDir -Recurse -Force }
    if (Test-Path $shortcut) { Remove-Item $shortcut -Force }
    if (Get-ItemProperty -Path $RunKey -Name $runValue -ErrorAction SilentlyContinue) {
        Remove-ItemProperty -Path $RunKey -Name $runValue
    }
    Write-Host 'Monitor-Maintainer wurde entfernt.'
    Write-Host 'Profile und Einstellungen in %APPDATA%\Monitor-Maintainer bleiben erhalten.'
    return
}

$built = Join-Path $root "dist\$exeName"
if ($Rebuild -or -not (Test-Path $built)) {
    & (Join-Path $PSScriptRoot 'publish.ps1')
}

Stop-InstalledApp
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
Copy-Item $built $installedExe -Force

New-Item -ItemType Directory -Force -Path $ShortcutDir | Out-Null
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($shortcut)
$link.TargetPath = $installedExe
$link.WorkingDirectory = $InstallDir
$link.Description = 'Bildschirm- und Sound-Profile umschalten'
$link.Save()

Write-Host ''
Write-Host "Installiert: $installedExe"
Write-Host "Startmenü:   $shortcut"
