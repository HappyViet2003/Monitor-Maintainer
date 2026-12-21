<#
.SYNOPSIS
    Baut Monitor-Maintainer als einzelne EXE nach dist\Monitor-Maintainer.exe.

.DESCRIPTION
    Standard: eigenständige EXE (self-contained, win-x64), läuft ohne installiertes .NET.
    -FrameworkDependent  kleine EXE, braucht die .NET 10 Desktop Runtime.
    -Test                führt vorher build\test.ps1 aus (Tests + Coverage-Gate) und bricht bei Fehlern ab.
    -Version 1.2.3       setzt die Versionsnummer der EXE (Standard: aus dem letzten Git-Tag vX.Y.Z, siehe MinVer).

.EXAMPLE
    ./build/publish.ps1
    ./build/publish.ps1 -Test
    ./build/publish.ps1 -Version 0.2.0
#>
[CmdletBinding()]
param(
    [switch]$FrameworkDependent,
    [switch]$Test,
    [string]$Output,
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $Output) { $Output = Join-Path $root 'dist' }
$exeName = 'Monitor-Maintainer.exe'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET SDK nicht gefunden. Installieren mit: winget install Microsoft.DotNet.SDK.10'
}

if ($Test) {
    Write-Host '==> Tests'
    & (Join-Path $PSScriptRoot 'test.ps1')
}

# A running copy from dist\ would lock the file.
$target = Join-Path $Output $exeName
Get-Process -Name 'Monitor-Maintainer' -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -eq $target } |
    ForEach-Object {
        Write-Host "==> Beende laufende App aus $Output"
        $_.Kill()
        $_.WaitForExit(5000) | Out-Null
    }

if (Test-Path $Output) { Remove-Item $Output -Recurse -Force }

$selfContained = if ($FrameworkDependent) { 'false' } else { 'true' }
$kind = if ($FrameworkDependent) { 'braucht .NET 10 Desktop Runtime' } else { 'eigenständig' }
Write-Host "==> Baue $exeName ($kind)"

$publishArgs = @(
    'publish', (Join-Path $root 'src/MonitorMaintainer.App/MonitorMaintainer.App.csproj'),
    '-c', 'Release',
    '-r', 'win-x64',
    '--self-contained', $selfContained,
    '-o', $Output,
    '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:DebugType=embedded',
    '-nologo'
)
if (-not $FrameworkDependent) { $publishArgs += '-p:EnableCompressionInSingleFile=true' }
if ($Version) { $publishArgs += "-p:MinVerVersionOverride=$Version" }

& dotnet @publishArgs | Out-Host
if ($LASTEXITCODE -ne 0) { throw "dotnet publish fehlgeschlagen (Exitcode $LASTEXITCODE)." }
if (-not (Test-Path $target)) { throw "$exeName wurde nicht erzeugt." }

$info = Get-Item $target
$productVersion = $info.VersionInfo.ProductVersion
Write-Host ''
Write-Host ("Fertig: {0}" -f $info.FullName)
Write-Host ("Version {0}, {1:N1} MB" -f $productVersion, ($info.Length / 1MB))
