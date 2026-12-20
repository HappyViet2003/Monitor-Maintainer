# Monitor Maintainer

[![CI](../../actions/workflows/ci.yml/badge.svg)](../../actions/workflows/ci.yml)

Eine Windows-Tray-App, mit der du **Bildschirm- und Sound-Profile** anlegst und per **einem Klick** zwischen ihnen wechselst, z. B. von „zwei Monitore" zu „nur Fernseher".

> Status: in Entwicklung. Der Fortschritt ist an den Checkpoint-Tags `cp-01` … `cp-09` ablesbar.

## Was ein Profil festlegt

- welche Bildschirme an oder aus sind
- Auflösung und Bildwiederholrate (Hz)
- Hauptbildschirm und Anordnung
- HDR an/aus
- Windows-Skalierung (100 %, 125 %, …)
- NVIDIA-Farbeinstellungen (Farbtiefe, Dynamikbereich, Farbformat)
- Standard-Audioausgang

Nach jedem Wechsel fragt ein **Sicherheits-Countdown**, ob die neue Einstellung behalten werden soll. Ohne Antwort stellt die App den vorherigen Zustand exakt wieder her.

## Voraussetzungen

- Windows 10/11 (x64)
- Zum Ausführen der fertigen EXE: nichts weiter (sie bringt .NET mit)
- Zum Bauen: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`winget install Microsoft.DotNet.SDK.10`)

## Mit einem Klick bauen, starten, installieren

Im Projektordner per Doppelklick:

| Datei | Wirkung |
|---|---|
| `Start-Windows.cmd` | startet die App; baut sie vorher, falls `dist\Monitor-Maintainer.exe` fehlt |
| `Build.cmd` | baut `dist\Monitor-Maintainer.exe` neu (eine eigenständige EXE, ~60 MB) |
| `Install.cmd` | baut neu und installiert nach `%LOCALAPPDATA%\Programs\Monitor-Maintainer` mit Startmenü-Eintrag (ohne Adminrechte) |
| `Uninstall.cmd` | entfernt EXE, Startmenü-Eintrag und Autostart; Profile bleiben erhalten |

Dahinter stehen `build/publish.ps1` und `build/install.ps1`. Aus der Konsole z. B. `./build/publish.ps1 -Test` (erst alle Tests, dann bauen) oder `-FrameworkDependent` (kleine EXE, braucht die .NET 10 Desktop Runtime). Jeder CI-Lauf stellt die EXE zusätzlich als Artefakt `Monitor-Maintainer-exe` bereit.

## Diagnose und Hardware-Aufnahmen

```powershell
Monitor-Maintainer.exe --diag                 # erkannte Bildschirme, Modi, HDR und Funktionen
Monitor-Maintainer.exe --diag --out diag.txt  # dasselbe in eine Datei
Monitor-Maintainer.exe --export hw.json       # bereinigte Aufnahme der rohen Hardware-Daten
Monitor-Maintainer.exe --simulate             # App mit simulierter Hardware starten
```

Aufnahmen (`--export`) sind bereinigt: Adapter-IDs werden neu nummeriert und PnP-Instanz-IDs aus den Gerätepfaden entfernt. Die Simulation spielt eine solche Aufnahme ab (`src/MonitorMaintainer.Simulation/Fixtures`). Dieselben Contract-Tests laufen gegen Simulation und echte Hardware.

## Bauen und testen

```powershell
dotnet build Monitor-Maintainer.slnx
./build/test.ps1
```

`build/test.ps1` führt alle Testebenen aus, misst die Coverage und bricht unter **90 % Zeilen- oder Branch-Coverage** ab. Der HTML-Report liegt danach in `artifacts/coverage/index.html`.

| Schalter | Wirkung |
|---|---|
| *(keiner)* | Unit-Tests, Gherkin-Specs, ReadOnly-Integrationstests, Coverage-Gate (wie in der CI) |
| `-Full` | zusätzlich **invasive** Hardware-Tests (ändern Anzeige/Audio und setzen sie zurück) und die Native-Adapter im Gate |
| `-E2E` | zusätzlich die FlaUI-Oberflächentests gegen die echte App |
| `-NoCoverage` | Tests ohne Instrumentierung und ohne Gate |
| `MM_TV=1` (Umgebungsvariable) | aktiviert die Tests mit dem Fernseher (nur mit Person am PC) |

### Hinweis zu Smart App Control

Ist unter Windows 11 **Smart App Control** aktiv, kann es frisch gebaute oder für die Coverage-Messung umgeschriebene, unsignierte DLLs blockieren („Eine Anwendungssteuerungsrichtlinie hat diese Datei blockiert"). Dann lokal `-NoCoverage` verwenden. Das verbindliche Coverage-Gate und die E2E-Tests laufen in der GitHub-CI.

## Teststrategie

| Ebene | Projekt | Läuft in CI |
|---|---|---|
| Unit-Tests | `tests/MonitorMaintainer.Core.Tests`, `tests/MonitorMaintainer.App.Tests` | ja |
| Gherkin-Specs (Reqnroll, Deutsch) | `tests/MonitorMaintainer.Specs/Features/*.feature` | ja |
| Integration `ReadOnly` | `tests/MonitorMaintainer.IntegrationTests` | ja |
| Integration `Invasive` / `Tv` | `tests/MonitorMaintainer.IntegrationTests` | nein, nur lokal |
| E2E (FlaUI) | `tests/MonitorMaintainer.E2ETests` | ja |

**Coverage-Umfang:** Das CI-Gate misst `MonitorMaintainer.Core`, `MonitorMaintainer.Simulation` und die ViewModels der App. Der lokale `-Full`-Lauf nimmt die Native-Adapter dazu. Ausgenommen sind nur reine `extern`-Signaturen und Struct-Layouts der Windows-APIs sowie generierter Code; Views enthalten keine Logik.

## Projektstruktur

```
src/MonitorMaintainer.Core        Logik und Abstraktionen (keine Windows-Aufrufe)
src/MonitorMaintainer.Native      dünne Adapter für Windows-APIs (CCD, GDI, NVAPI, Core Audio)
src/MonitorMaintainer.Simulation  simulierte Hardware für Specs, E2E und --simulate
src/MonitorMaintainer.App         WPF-Tray-App (Fluent-Design)
tests/                            alle Testprojekte
build/test.ps1                    Tests + Coverage-Gate
```

## Lizenz

[MIT](LICENSE)
