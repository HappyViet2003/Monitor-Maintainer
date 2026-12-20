# language: de
Funktionalität: Selbsttest
  Damit ich nach einem Windows- oder Treiber-Update weiß, ob alles noch funktioniert,
  schaltet "Monitor-Maintainer.exe --selftest" jede Funktion einmal um und sofort zurück.
  Was der PC gerade nicht kann, wird übersprungen statt als Fehler gemeldet.

  Grundlage:
    Angenommen die Hardware entspricht der Aufnahme "rtx2080-aoc-lg-tv"
    Und "Q27G2SG4" unterstützt kein HDR
    Und "LG ULTRAGEAR" unterstützt kein HDR

  Szenario: Selbsttest auf dem PC mit ausgeschaltetem TV
    Wenn ich den Selbsttest starte
    Dann ist der Selbsttest bestanden
    Und die Prüfung "Konfiguration erneut anwenden" ist "bestanden"
    Und die Prüfung "Skalierung" ist "bestanden"
    Und die Prüfung "NVIDIA-Farbe" ist "bestanden"
    Und die Prüfung "Sound" ist "bestanden"
    Und die Prüfung "HDR" ist "übersprungen"
    Und die Prüfung "HDR" nennt "kein eingeschalteter Bildschirm mit HDR"

  Szenario: Nach dem Selbsttest ist alles wie vorher
    Wenn ich den Selbsttest starte
    Dann sind genau "Q27G2SG4, LG ULTRAGEAR" aktiv
    Und hat "Q27G2SG4" die Skalierung 125 %
    Und hat "Q27G2SG4" die NVIDIA-Farbe "NVIDIA-Standard (RGB, 8 bit, Voll)"
    Und ist "Lautsprecher (Realtek(R) Audio)" der Standard-Sound-Ausgang
    Und es gibt keinen offenen Rücksprung

  Szenario: HDR wird am eingeschalteten TV geprüft und wieder ausgeschaltet
    Angenommen "LG TV SSCR2" unterstützt HDR
    Und das Profil "TV" mit nur "LG TV SSCR2" in 3840x2160 bei 60 Hz
    Und ich habe das Profil "TV" angewendet und behalten
    Wenn ich den Selbsttest starte
    Dann die Prüfung "HDR" ist "bestanden"
    Und die Prüfung "HDR" nennt "„LG TV SSCR2“ aus → an → aus"
    Und ist HDR bei "LG TV SSCR2" ausgeschaltet

  Szenario: Ein Absturz mitten im Selbsttest wäre abgesichert
    Wenn ich den Selbsttest starte und dabei den offenen Rücksprung beobachte
    Dann während des Selbsttests war ein offener Rücksprung gespeichert
    Und es gibt keinen offenen Rücksprung

  Szenario: Kaputte Funktion nach einem Windows-Update wird erkannt
    Angenommen Windows übernimmt keine neue Skalierung
    Wenn ich den Selbsttest starte
    Dann ist der Selbsttest nicht bestanden
    Und die Prüfung "Skalierung" ist "fehlgeschlagen"
    Und die Prüfung "Skalierung" nennt "ist 125 % statt 150 %"
    Und die Prüfung "Sound" ist "bestanden"

  Szenario: Ohne NVIDIA-Treiber wird nur die Farbe übersprungen
    Angenommen es ist kein NVIDIA-Treiber installiert
    Wenn ich den Selbsttest starte
    Dann ist der Selbsttest bestanden
    Und die Prüfung "NVIDIA-Farbe" ist "übersprungen"
