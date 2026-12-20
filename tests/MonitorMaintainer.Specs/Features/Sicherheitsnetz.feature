# language: de
Funktionalität: Sicherheitsnetz
  Damit ich nie vor einem schwarzen Bildschirm sitze,
  muss ich jeden Wechsel im Countdown bestätigen.
  Ohne Bestätigung, nach einem Absturz oder per Notfall-Hotkey
  kommt der vorherige Zustand zurück.

  Grundlage:
    Angenommen die Hardware entspricht der Aufnahme "rtx2080-aoc-lg-tv"
    Und das Profil "TV" mit nur "LG TV SSCR2" in 3840x2160 bei 120 Hz
    Und im Profil "TV" ist der Sound "LG TV SSCR2 (NVIDIA High Definition Audio)"

  Szenario: "Behalten" übernimmt das Profil
    Wenn ich das Profil "TV" anwende
    Und ich im Countdown "Behalten" wähle
    Dann ist nur "LG TV SSCR2" aktiv
    Und ist "LG TV SSCR2 (NVIDIA High Definition Audio)" der Standard-Sound-Ausgang
    Und es gibt keinen offenen Rücksprung
    Und die zuletzt bestätigte Konfiguration enthält nur "LG TV SSCR2"

  Szenario: Während des Countdowns kann der Wechsel rückgängig gemacht werden
    Wenn ich das Profil "TV" anwende
    Dann es gibt einen offenen Rücksprung

  Szenariogrundriss: Ohne Bestätigung kommt alles zurück
    Wenn ich das Profil "TV" anwende
    Und <Aktion>
    Dann sind genau "Q27G2SG4, LG ULTRAGEAR" aktiv
    Und "Q27G2SG4" ist der Hauptbildschirm
    Und "Q27G2SG4" läuft mit 2560x1440 bei 120 Hz
    Und ist "Lautsprecher (Realtek(R) Audio)" der Standard-Sound-Ausgang
    Und es gibt keinen offenen Rücksprung

    Beispiele:
      | Aktion                                       |
      | ich im Countdown "Zurücksetzen" wähle        |
      | der Countdown ohne Bestätigung abläuft       |
      | die App während des Countdowns abstürzt und neu startet |

  Szenario: Rücksprung funktioniert auch nach einem Neustart des PCs
    Wenn ich das Profil "TV" anwende
    Und der PC während des Countdowns neu startet
    Und der Countdown ohne Bestätigung abläuft
    Dann sind genau "Q27G2SG4, LG ULTRAGEAR" aktiv
    Und "Q27G2SG4" ist der Hauptbildschirm

  Szenario: Notfall-Hotkey stellt die zuletzt bestätigte Konfiguration her
    Angenommen die aktuelle Konfiguration wurde bestätigt
    Wenn ich das Profil "TV" anwende
    Und ich den Notfall-Hotkey drücke
    Dann sind genau "Q27G2SG4, LG ULTRAGEAR" aktiv
    Und es gibt keinen offenen Rücksprung

  Szenario: Nicht unterstützter Modus ändert nichts und hinterlässt keinen Rücksprung
    Angenommen das Profil "Zu schnell" mit nur "LG ULTRAGEAR" in 3840x2160 bei 240 Hz
    Wenn ich das Profil "Zu schnell" anwende
    Dann wurde das Profil nicht angewendet
    Und die Meldung nennt "„LG ULTRAGEAR“ unterstützt 3840x2160 @ 240 Hz nicht."
    Und sind genau "Q27G2SG4, LG ULTRAGEAR" aktiv
    Und es gibt keinen offenen Rücksprung
