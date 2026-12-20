<#
.SYNOPSIS
    Builds the solution, runs all test suites with coverage and enforces the coverage gate.

.DESCRIPTION
    Default run (also used by CI): unit tests, Gherkin specs and read-only integration tests.
    Coverage gate (line AND branch) applies to Core, Simulation and the App view models.

    -Full    additionally runs the invasive hardware tests (MM_INVASIVE=1, changes and reverts
             the real display/audio configuration) and adds the Native adapters to the gate.
    -E2E     additionally runs the FlaUI end-to-end tests against the real app executable.
    Tv tests only run when the environment variable MM_TV=1 is set explicitly.
    -NoCoverage runs the tests without instrumentation and without the gate. Use it on machines
             where Smart App Control blocks freshly instrumented, unsigned assemblies; CI enforces the gate.

.EXAMPLE
    ./build/test.ps1
    ./build/test.ps1 -Full
#>
[CmdletBinding()]
param(
    [switch]$Full,
    [switch]$E2E,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [ValidateRange(0, 100)]
    [double]$Threshold = 90,
    [switch]$NoBuild,
    [switch]$NoCoverage
)

$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

$root = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $root 'Monitor-Maintainer.slnx'
$artifacts = Join-Path $root 'artifacts'
$results = Join-Path $artifacts 'test-results'
$coverageDir = Join-Path $artifacts 'coverage'

function Invoke-Checked {
    param([string]$Description, [scriptblock]$Command)
    Write-Host "==> $Description" -ForegroundColor Cyan
    & $Command | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw "$Description fehlgeschlagen (Exitcode $LASTEXITCODE)."
    }
}

Push-Location $root
try {
    if (Test-Path $artifacts) { Remove-Item $artifacts -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $results | Out-Null

    Invoke-Checked 'Tools wiederherstellen' { dotnet tool restore }
    if (-not $NoBuild) {
        Invoke-Checked "Build ($Configuration)" { dotnet build $solution -c $Configuration }
    }

    if ($Full) { $env:MM_INVASIVE = '1' } else { Remove-Item Env:MM_INVASIVE -ErrorAction SilentlyContinue }

    $includes = @(
        '[MonitorMaintainer.Core]*',
        '[MonitorMaintainer.Simulation]*',
        '[Monitor-Maintainer]MonitorMaintainer.App.ViewModels.*'
    )
    if ($Full) { $includes += '[MonitorMaintainer.Native]*' }

    $projects = @(
        'tests/MonitorMaintainer.Core.Tests',
        'tests/MonitorMaintainer.App.Tests',
        'tests/MonitorMaintainer.Specs',
        'tests/MonitorMaintainer.IntegrationTests'
    )
    if ($E2E) { $projects += 'tests/MonitorMaintainer.E2ETests' }

    $traitFilters = @()
    if (-not $Full) { $traitFilters += @('--filter-not-trait', 'Category=Invasive') }
    if ($env:MM_TV -ne '1') { $traitFilters += @('--filter-not-trait', 'Category=Tv') }

    foreach ($project in $projects) {
        $name = Split-Path -Leaf $project
        $coverletArgs = @('--coverlet', '--coverlet-output-format', 'cobertura', '--coverlet-file-prefix', $name,
            '--coverlet-exclude-by-attribute', 'GeneratedCodeAttribute',
            '--coverlet-exclude-by-attribute', 'ExcludeFromCodeCoverageAttribute',
            '--coverlet-exclude-by-attribute', 'CompilerGeneratedAttribute')
        foreach ($include in $includes) { $coverletArgs += @('--coverlet-include', $include) }
        if ($NoCoverage) { $coverletArgs = @() }

        Invoke-Checked "Tests: $name" {
            dotnet test --project $project -c $Configuration --no-build --results-directory $results `
                --report-trx --report-trx-filename "$name.trx" @coverletArgs @traitFilters
        }
    }

    if ($NoCoverage) {
        Write-Host 'Tests bestanden (ohne Coverage-Messung, Gate übersprungen).' -ForegroundColor Yellow
        return
    }

    Invoke-Checked 'Coverage-Report erstellen' {
        dotnet reportgenerator "-reports:$results/**/*.cobertura.xml" "-targetdir:$coverageDir" `
            '-reporttypes:Html;Cobertura;TextSummary;MarkdownSummaryGithub' '-verbosity:Warning'
    }

    [xml]$cobertura = Get-Content (Join-Path $coverageDir 'Cobertura.xml')
    $culture = [Globalization.CultureInfo]::InvariantCulture
    $line = [double]::Parse($cobertura.coverage.'line-rate', $culture) * 100
    $branch = [double]::Parse($cobertura.coverage.'branch-rate', $culture) * 100

    Write-Host ''
    Get-Content (Join-Path $coverageDir 'Summary.txt') | Select-Object -First 20 | Write-Host
    Write-Host ''
    Write-Host ("Coverage: Zeilen {0:N1} %, Branches {1:N1} % (Gate {2} %)" -f $line, $branch, $Threshold)

    if ($line -lt $Threshold -or $branch -lt $Threshold) {
        throw ("Coverage-Gate verfehlt: Zeilen {0:N1} %, Branches {1:N1} %, benötigt {2} %." -f $line, $branch, $Threshold)
    }
    Write-Host 'Coverage-Gate bestanden.' -ForegroundColor Green
}
finally {
    Remove-Item Env:MM_INVASIVE -ErrorAction SilentlyContinue
    Pop-Location
}
