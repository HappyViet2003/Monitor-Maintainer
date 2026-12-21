# Monitor Maintainer

[![CI](../../actions/workflows/ci.yml/badge.svg)](../../actions/workflows/ci.yml)

Eine Windows-Tray-App, mit der du **Bildschirm- und Sound-Profile** anlegst und per **einem Klick** zwischen ihnen wechselst, z. B. von „zwei Monitore" zu „nur Fernseher".

> Status: Alle Funktionen sind eingebaut (Tray, Editor, Countdown, Notfall-Hotkey, Autostart, HDR, Skalierung, NVIDIA-Farbe, Sound, Bildschirm anlassen). Alle Testebenen sind abgedeckt, das 90-%-Coverage-Gate (Zeilen und Branches) ist in der CI aktiv. Der Fortschritt ist an den Checkpoint-Tags `cp-01` … `cp-09` ablesbar.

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

## Bedienung

1. **App starten.** Es öffnet sich das Fenster „Monitor Maintainer“, und im Infobereich der Taskleiste erscheint das Symbol. Schließen versteckt das Fenster nur, die App läuft im Infobereich weiter. „Beenden“ im Rechtsklick-Menü beendet sie.
2. **Profil anlegen.** Zwei Wege:
   - *Aktuellen Zustand als Profil speichern…*: Bildschirme, Hz, Sound usw. erst in Windows einstellen und dann speichern.
   - *Neues Profil zusammenstellen…*: der Editor. Hier schaltest du Bildschirme an oder aus, wählst Auflösung, Hz, Skalierung, HDR und NVIDIA-Farbe, verschiebst die Bildschirme in der Anordnung und wählst den Sound-Ausgang. Ein ausgeschalteter TV und sein Sound-Gerät lassen sich auch wählen, ohne vorher umzuschalten. „Testen“ wendet das Profil probeweise an.
3. **Umschalten.** Linksklick auf das Tray-Symbol zeigt die Profile als Kacheln, ein Klick wechselt. Alternativ über den Rechtsklick oder „Anwenden“ im Fenster.
4. **Bestätigen.** Der Countdown fragt „behalten?“. Ohne Klick auf *Behalten* (oder mit `Esc`) stellt die App nach 15 Sekunden alles wieder her.
5. **Profil ansehen.** Im Fenster zeigt ein Profil seine Anordnung als Kacheln und pro Bildschirm eine Karte mit Auflösung, Hz, Skalierung, HDR, NVIDIA-Farbe und Position, wie im Editor. Jeder Wert lässt sich markieren und mit `Strg+C` kopieren, „Kopieren“ legt das ganze Profil als Text in die Zwischenablage.

**Bildschirm anlassen:** Im Rechtsklick-Menü des Tray-Symbols hält „Bildschirm anlassen“ Bildschirm und PC für 30 Minuten, 1, 2 oder 4 Stunden oder unbegrenzt wach, ähnlich wie Amphetamine unter macOS. Die laufende Wahl ist abgehakt, der Tooltip zeigt, bis wann. „Aus“ beendet es vorzeitig, mit `Win+L` sperren geht weiterhin. Die Wahl gilt bis zum Beenden der App und wird nicht gespeichert. `powercfg /requests` (als Administrator) listet sie als „Monitor Maintainer: Bildschirm anlassen“.

**Notfall:** `Strg+Alt+Umschalt+R` stellt jederzeit die zuletzt bestätigte Konfiguration wieder her (der Hotkey ist in den Einstellungen änderbar). Bleibt der Bildschirm trotzdem schwarz, ist `Win+P` der letzte Ausweg: Windows öffnet dann sein eigenes Projektionsmenü. Mit erneutem `Win+P` wechselst du blind die Einträge („Nur PC-Bildschirm“, „Duplizieren“, „Erweitern“, „Nur zweiter Bildschirm“), `Enter` bestätigt. Das funktioniert auch, wenn die App gar nicht läuft.

„Unverändert“ im Editor bedeutet, dass das Profil diesen Wert nicht anfasst. Einstellungen, Profile und das Log liegen in `%APPDATA%\Monitor-Maintainer`.

## Diagnose und Hardware-Aufnahmen

```powershell
Monitor-Maintainer.exe --diag                 # erkannte Bildschirme, Modi, HDR und Funktionen
Monitor-Maintainer.exe --diag --out diag.txt  # dasselbe in eine Datei
Monitor-Maintainer.exe --export hw.json       # bereinigte Aufnahme der rohen Hardware-Daten
Monitor-Maintainer.exe --selftest             # prüft Skalierung, HDR, NVIDIA-Farbe und Sound am echten PC
Monitor-Maintainer.exe --simulate             # App mit simulierter Hardware starten
```

### Selbsttest nach Windows- oder Treiber-Updates

Skalierung und der Sound-Wechsel nutzen inoffizielle Windows-Schnittstellen, die NVIDIA-Farbe hängt am Treiber. `--selftest` schaltet jede dieser Funktionen einmal über denselben Weg wie die App um, liest das Ergebnis zurück und stellt sofort alles wieder her. Bildschirme können dabei kurz flackern. Was gerade nicht geht (z. B. HDR, solange der TV aus ist), wird als `[--]` übersprungen, echte Fehler erscheinen als `[FEHLER]`. Der Exitcode ist 0, wenn nichts fehlgeschlagen ist. Vorher sichert der Test den Zustand wie vor jedem Profilwechsel: Stürzt er mittendrin ab, setzt die App beim nächsten Start alles zurück.

```text
  [OK]     Skalierung: „Q27G2SG4“ 125 % → 150 % → 125 %
  [--]     HDR: kein eingeschalteter Bildschirm mit HDR
  [OK]     NVIDIA-Farbe: „Q27G2SG4“ NVIDIA-Standard (RGB, 8 bit, Voll) → RGB, 8 bit, Begrenzt → NVIDIA-Standard (RGB, 8 bit, Voll)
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

### Neue Version veröffentlichen

```powershell
git tag v0.2.0
git push origin v0.2.0
```

Der Workflow `.github/workflows/release.yml` läuft nur für solche Tags. Er führt alle Tests mit Coverage-Gate, den E2E-Test und den Selbsttest im Simulationsmodus aus. Danach baut er die EXE mit der Version aus dem Tag und legt ein GitHub-Release mit `Monitor-Maintainer.exe` und der SHA256-Prüfsumme an. Lokal setzt `./build/publish.ps1 -Version 0.2.0` dieselbe Versionsnummer.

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

© 2026 HappyViet2003. Veröffentlicht unter der [MIT-Lizenz](LICENSE).
