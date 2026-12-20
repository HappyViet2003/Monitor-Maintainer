# language: de
@ignore
Funktionalität: Profil anwenden (Bildschirme)
  Damit ich mit einem Klick zwischen meinen Setups wechseln kann,
  möchte ich, dass ein Bildschirm-Setup genau die gewünschten Bildschirme
  mit Auflösung, Hz, Anordnung und Hauptbildschirm einschaltet,
  und dass sich der vorherige Zustand exakt wiederherstellen lässt.

  Grundlage:
    Angenommen die Hardware entspricht der Aufnahme "rtx2080-aoc-lg-tv"

  Szenario: Wechsel zum TV-Setup schaltet die Monitore aus
    Angenommen ein Setup mit nur "LG TV SSCR2" in 3840x2160 bei 120 Hz
    Wenn ich das Setup anwende
    Dann ist das Ergebnis "Angewendet"
    Und ist nur "LG TV SSCR2" aktiv
    Und "LG TV SSCR2" läuft mit 3840x2160 bei 120 Hz
    Und "LG TV SSCR2" ist der Hauptbildschirm

  Szenario: Wechsel zurück zu beiden Monitoren
    Angenommen ein Setup mit nur "LG TV SSCR2" in 3840x2160 bei 120 Hz
    Und ich habe das Setup angewendet
    Und ein Setup mit diesen Bildschirmen:
      | Bildschirm   | Auflösung | Hz  | X    | Y | Hauptbildschirm |
      | Q27G2SG4     | 2560x1440 | 155 | 0    | 0 | ja              |
      | LG ULTRAGEAR | 1920x1080 | 144 | 2560 | 0 | nein            |
    Wenn ich das Setup anwende
    Dann ist das Ergebnis "Angewendet"
    Und sind genau "Q27G2SG4, LG ULTRAGEAR" aktiv
    Und "Q27G2SG4" läuft mit 2560x1440 bei 155 Hz
    Und "LG ULTRAGEAR" läuft mit 1920x1080 bei 144 Hz
    Und "LG ULTRAGEAR" steht an Position 2560, 0

  Szenariogrundriss: Auflösung und Bildwiederholrate werden gesetzt
    Angenommen ein Setup mit nur "Q27G2SG4" in <Auflösung> bei <Hz> Hz
    Wenn ich das Setup anwende
    Dann "Q27G2SG4" läuft mit <Auflösung> bei <Hz> Hz

    Beispiele:
      | Auflösung | Hz  |
      | 2560x1440 | 155 |
      | 2560x1440 | 60  |
      | 1920x1080 | 144 |

  Szenario: Der Hauptbildschirm wird auf den Ursprung verschoben
    Angenommen ein Setup mit diesen Bildschirmen:
      | Bildschirm   | Auflösung | Hz  | X    | Y | Hauptbildschirm |
      | Q27G2SG4     | 2560x1440 | 120 | 1920 | 0 | nein            |
      | LG ULTRAGEAR | 1920x1080 | 60  | 0    | 0 | ja              |
    Wenn ich das Setup anwende
    Dann "LG ULTRAGEAR" ist der Hauptbildschirm
    Und "LG ULTRAGEAR" steht an Position 0, 0
    Und "Q27G2SG4" steht an Position 1920, 0

  Szenario: Nach einem Neustart greift das Setup trotz neuer Adapter-Kennung
    Angenommen ein Setup mit nur "LG TV SSCR2" in 3840x2160 bei 60 Hz
    Und der PC wurde neu gestartet
    Wenn ich das Setup anwende
    Dann ist das Ergebnis "Angewendet"
    Und ist nur "LG TV SSCR2" aktiv

  Szenario: Ein umgesteckter Monitor wird über seine EDID-Kennung gefunden
    Angenommen ein Setup mit nur "LG ULTRAGEAR" in 1920x1080 bei 144 Hz
    Und der Monitor "LG ULTRAGEAR" ist im Setup unter einem anderen Anschluss gespeichert
    Wenn ich das Setup anwende
    Dann ist das Ergebnis "Angewendet"
    Und "LG ULTRAGEAR" läuft mit 1920x1080 bei 144 Hz

  Szenario: Zwei baugleiche Monitore erfordern eine Zuordnung
    Angenommen ein zweiter, baugleicher "LG ULTRAGEAR" ist angeschlossen
    Und ein Setup mit nur "LG ULTRAGEAR" in 1920x1080 bei 144 Hz
    Und der Monitor "LG ULTRAGEAR" ist im Setup unter einem anderen Anschluss gespeichert
    Wenn ich das Setup anwende
    Dann ist das Ergebnis "Zuordnung nötig"
    Und die Bildschirm-Konfiguration ist unverändert

  Szenario: Ein fehlender Bildschirm wird übersprungen, der Rest angewendet
    Angenommen ein Setup mit diesen Bildschirmen:
      | Bildschirm   | Auflösung | Hz  | X    | Y | Hauptbildschirm |
      | Q27G2SG4     | 2560x1440 | 144 | 0    | 0 | ja              |
      | Beamer       | 1920x1080 | 60  | 2560 | 0 | nein            |
    Wenn ich das Setup anwende
    Dann ist das Ergebnis "Teilweise angewendet"
    Und ein Hinweis nennt "Beamer"
    Und ist nur "Q27G2SG4" aktiv

  Szenario: Fehlen alle Bildschirme eines Setups, wird nichts geändert
    Angenommen ein Setup mit nur "Beamer" in 1920x1080 bei 60 Hz
    Wenn ich das Setup anwende
    Dann ist das Ergebnis "Fehlgeschlagen"
    Und die Bildschirm-Konfiguration ist unverändert

  Szenario: Ein nicht unterstützter Modus wird vor dem Umschalten abgelehnt
    Angenommen ein Setup mit nur "LG ULTRAGEAR" in 3840x2160 bei 240 Hz
    Wenn ich das Setup anwende
    Dann ist das Ergebnis "Fehlgeschlagen"
    Und ein Hinweis nennt "3840x2160 @ 240 Hz"
    Und die Bildschirm-Konfiguration ist unverändert

  Szenario: Eine Abweichung nach dem Umschalten wird gemeldet
    Angenommen ein Setup mit nur "LG ULTRAGEAR" in 1920x1080 bei 144 Hz
    Und der Treiber übernimmt keine neue Bildwiederholrate
    Wenn ich das Setup anwende
    Dann ist das Ergebnis "Teilweise angewendet"
    Und ein Hinweis nennt "60 Hz statt 144 Hz"

  Szenario: Der vorherige Zustand wird exakt wiederhergestellt
    Angenommen ein Setup mit nur "LG TV SSCR2" in 3840x2160 bei 120 Hz
    Und ich habe das Setup angewendet
    Wenn ich den vorherigen Zustand wiederherstelle
    Dann sind genau "Q27G2SG4, LG ULTRAGEAR" aktiv
    Und "Q27G2SG4" läuft mit 2560x1440 bei 120 Hz
    Und "LG ULTRAGEAR" läuft mit 1920x1080 bei 60 Hz
    Und "Q27G2SG4" ist der Hauptbildschirm

  Szenario: Scheitert das Umschalten, wird automatisch zurückgesetzt
    Angenommen ein Setup mit nur "LG TV SSCR2" in 3840x2160 bei 120 Hz
    Und Windows lehnt das Setzen der Modi ab
    Wenn ich das Setup anwende
    Dann ist das Ergebnis "Fehlgeschlagen"
    Und die Bildschirm-Konfiguration ist unverändert
