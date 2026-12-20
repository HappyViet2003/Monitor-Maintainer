# language: de
@ignore
Funktionalität: Bildschirme erkennen
  Damit ich Profile für mein Setup anlegen kann,
  möchte ich, dass die App alle angeschlossenen Bildschirme mit ihren Fähigkeiten erkennt,
  auch solche, die gerade ausgeschaltet sind.

  Grundlage:
    Angenommen die Hardware entspricht der Aufnahme "rtx2080-aoc-lg-tv"

  Szenario: Alle angeschlossenen Geräte werden erkannt
    Wenn die App die Bildschirme einliest
    Dann werden 3 Bildschirme erkannt
    Und "Q27G2SG4" ist aktiv mit 2560x1440 bei 120 Hz
    Und "LG ULTRAGEAR" ist aktiv mit 1920x1080 bei 60 Hz
    Und "Q27G2SG4" ist der Hauptbildschirm

  Szenario: Ein ausgeschalteter Fernseher wird als verfügbar gelistet
    Wenn die App die Bildschirme einliest
    Dann ist "LG TV SSCR2" verfügbar, aber nicht aktiv
    Und "LG TV SSCR2" ist über HDMI angeschlossen

  Szenario: Bildschirme haben eine stabile Kennung aus EDID und Anschluss
    Wenn die App die Bildschirme einliest
    Dann hat "Q27G2SG4" die EDID-Kennung "AOC2702"
    Und hat "LG ULTRAGEAR" die EDID-Kennung "GSM5B73"
    Und hat "LG TV SSCR2" die EDID-Kennung "GSMC0C0"

  Szenario: Unterstützte Modi werden für aktive Bildschirme gelistet
    Wenn die App die Bildschirme einliest
    Dann unterstützt "Q27G2SG4" den Modus 2560x1440 bei 155 Hz
    Und unterstützt "LG ULTRAGEAR" den Modus 1920x1080 bei 144 Hz

  Szenario: HDR-Fähigkeit wird erkannt
    Wenn die App die Bildschirme einliest
    Dann ist HDR bei "Q27G2SG4" möglich, aber ausgeschaltet
    Und ist HDR bei "LG ULTRAGEAR" möglich, aber ausgeschaltet

  Szenario: Nach einem Neustart bleiben die Kennungen gleich
    Angenommen der PC wurde neu gestartet und die Grafikkarte hat eine neue Adapter-Kennung
    Wenn die App die Bildschirme einliest
    Dann hat "Q27G2SG4" die EDID-Kennung "AOC2702"
    Und die Gerätepfade sind dieselben wie vor dem Neustart

  Szenario: Der Fähigkeits-Check meldet verfügbare Funktionen
    Wenn die App ihre Fähigkeiten prüft
    Dann ist die Funktion "Bildschirm-Topologie" verfügbar
    Und ist die Funktion "HDR" verfügbar

  Szenario: Nicht lesbare HDR-Informationen grauen die HDR-Funktion aus
    Angenommen Windows liefert keine HDR-Informationen
    Wenn die App ihre Fähigkeiten prüft
    Dann ist die Funktion "HDR" nicht verfügbar
    Und der Grund nennt "HDR-Informationen"
    Und ist die Funktion "Bildschirm-Topologie" verfügbar

  Szenario: Ohne Zugriff auf die Bildschirm-Konfiguration ist nichts verfügbar
    Angenommen Windows verweigert das Abfragen der Bildschirm-Konfiguration
    Wenn die App ihre Fähigkeiten prüft
    Dann ist die Funktion "Bildschirm-Topologie" nicht verfügbar
    Und ist die Funktion "HDR" nicht verfügbar
