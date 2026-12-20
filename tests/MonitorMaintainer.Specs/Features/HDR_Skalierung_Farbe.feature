# language: de
Funktionalität: HDR, Skalierung und NVIDIA-Farbe
  Damit Filme am TV in HDR und gut lesbar laufen,
  setzt ein Profil pro Bildschirm HDR, die Windows-Skalierung und die NVIDIA-Farbeinstellungen.
  Was ein Bildschirm nicht kann, wird abgelehnt und gemeldet, statt es einfach zu versuchen.

  Grundlage:
    Angenommen die Hardware entspricht der Aufnahme "rtx2080-aoc-lg-tv"
    Und "LG TV SSCR2" unterstützt HDR

  Szenario: HDR und 200 % Skalierung am TV
    Angenommen das Profil "TV" mit nur "LG TV SSCR2" in 3840x2160 bei 60 Hz
    Und im Profil "TV" hat "LG TV SSCR2" HDR "an"
    Und im Profil "TV" hat "LG TV SSCR2" die Skalierung 200 %
    Wenn ich das Profil "TV" anwende
    Dann wurde das Profil vollständig angewendet
    Und ist HDR bei "LG TV SSCR2" eingeschaltet
    Und hat "LG TV SSCR2" die Skalierung 200 %

  Szenario: HDR an einem Monitor ohne HDR wird gemeldet
    Angenommen "LG ULTRAGEAR" unterstützt kein HDR
    Und das Profil "Monitore" mit den aktiven Bildschirmen
    Und im Profil "Monitore" hat "LG ULTRAGEAR" HDR "an"
    Wenn ich das Profil "Monitore" anwende
    Dann wurde das Profil teilweise angewendet
    Und die Meldung nennt "„LG ULTRAGEAR“ unterstützt kein HDR."
    Und ist HDR bei "LG ULTRAGEAR" ausgeschaltet

  Szenariogrundriss: Skalierung nur im erlaubten Bereich
    Angenommen das Profil "Monitore" mit den aktiven Bildschirmen
    Und im Profil "Monitore" hat "Q27G2SG4" die Skalierung <Wunsch> %
    Wenn ich das Profil "Monitore" anwende
    Dann hat "Q27G2SG4" die Skalierung <Ergebnis> %

    Beispiele:
      | Wunsch | Ergebnis |
      | 100    | 100      |
      | 175    | 175      |
      | 300    | 125      |

  Szenario: Zu große Skalierung wird mit dem erlaubten Bereich gemeldet
    Angenommen das Profil "Monitore" mit den aktiven Bildschirmen
    Und im Profil "Monitore" hat "Q27G2SG4" die Skalierung 300 %
    Wenn ich das Profil "Monitore" anwende
    Dann wurde das Profil teilweise angewendet
    Und die Meldung nennt "Skalierung 300 % ist für „Q27G2SG4“ nicht möglich (erlaubt 100–175 %)."

  Szenario: 10 bit RGB am Monitor
    Angenommen das Profil "Monitore" mit den aktiven Bildschirmen
    Und im Profil "Monitore" hat "Q27G2SG4" die NVIDIA-Farbe "RGB, 10 bit, Voll"
    Wenn ich das Profil "Monitore" anwende
    Dann wurde das Profil vollständig angewendet
    Und hat "Q27G2SG4" die NVIDIA-Farbe "RGB, 10 bit, Voll"

  Szenario: Nicht unterstützte Farbkombination am TV wird abgelehnt
    Angenommen das Profil "TV" mit nur "LG TV SSCR2" in 3840x2160 bei 120 Hz
    Und im Profil "TV" hat "LG TV SSCR2" die NVIDIA-Farbe "RGB, 10 bit, Voll"
    Wenn ich das Profil "TV" anwende
    Dann wurde das Profil teilweise angewendet
    Und die Meldung nennt "„LG TV SSCR2“ unterstützt RGB, 10 bit, Voll bei 3840x2160 @ 120 Hz nicht."
    Und ist nur "LG TV SSCR2" aktiv
    Und hat "LG TV SSCR2" die NVIDIA-Farbe "NVIDIA-Standard (RGB, 8 bit, Voll)"

  Szenario: 4K bei 120 Hz am TV mit YCbCr 4:2:0
    Angenommen das Profil "TV" mit nur "LG TV SSCR2" in 3840x2160 bei 120 Hz
    Und im Profil "TV" hat "LG TV SSCR2" die NVIDIA-Farbe "YCbCr 4:2:0, 8 bit, Begrenzt"
    Wenn ich das Profil "TV" anwende
    Dann wurde das Profil vollständig angewendet
    Und hat "LG TV SSCR2" die NVIDIA-Farbe "YCbCr 4:2:0, 8 bit, Begrenzt"

  Szenario: Ohne NVIDIA-Treiber wird nur die Farbe übersprungen
    Angenommen es ist kein NVIDIA-Treiber installiert
    Und das Profil "TV" mit nur "LG TV SSCR2" in 3840x2160 bei 60 Hz
    Und im Profil "TV" hat "LG TV SSCR2" die NVIDIA-Farbe "RGB, 10 bit, Voll"
    Wenn ich das Profil "TV" anwende
    Dann wurde das Profil teilweise angewendet
    Und die Meldung nennt "NVIDIA-Farbe übersprungen: kein NVIDIA-Treiber gefunden."
    Und ist nur "LG TV SSCR2" aktiv
