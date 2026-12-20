# language: de
Funktionalität: Sound-Ausgang wechseln
  Damit der Ton dort herauskommt, wo ich hinschaue,
  setzt ein Profil den Standard-Sound-Ausgang von Windows.
  Der Sound des TV gibt es erst, wenn der TV als Bildschirm an ist,
  deshalb wartet die App eine Weile auf das Gerät.

  Grundlage:
    Angenommen die Hardware entspricht der Aufnahme "rtx2080-aoc-lg-tv"
    Und der Sound wartet höchstens 15 Sekunden auf ein Gerät

  Szenario: Vorhandenes Gerät wird sofort Standard
    Angenommen das Profil "Monitore" mit den aktiven Bildschirmen
    Und im Profil "Monitore" ist der Sound "Q27G2SG4 (NVIDIA High Definition Audio)"
    Wenn ich das Profil "Monitore" anwende
    Dann wurde das Profil vollständig angewendet
    Und ist "Q27G2SG4 (NVIDIA High Definition Audio)" der Standard-Sound-Ausgang

  Szenariogrundriss: TV-Sound erscheint erst nach dem Einschalten des TV
    Angenommen das Profil "TV" mit nur "LG TV SSCR2" in 3840x2160 bei 120 Hz
    Und im Profil "TV" ist der Sound "LG TV SSCR2 (NVIDIA High Definition Audio)"
    Und der TV-Sound erscheint erst <Sekunden> Sekunden nach dem Einschalten
    Wenn ich das Profil "TV" anwende
    Dann wurde das Profil vollständig angewendet
    Und ist "LG TV SSCR2 (NVIDIA High Definition Audio)" der Standard-Sound-Ausgang

    Beispiele:
      | Sekunden |
      | 0        |
      | 5        |
      | 14       |

  Szenario: Gerät erscheint nicht rechtzeitig, das Bild wird trotzdem gewechselt
    Angenommen das Profil "TV" mit nur "LG TV SSCR2" in 3840x2160 bei 120 Hz
    Und im Profil "TV" ist der Sound "LG TV SSCR2 (NVIDIA High Definition Audio)"
    Und der TV-Sound erscheint erst 30 Sekunden nach dem Einschalten
    Wenn ich das Profil "TV" anwende
    Dann wurde das Profil teilweise angewendet
    Und die Meldung nennt "wurde nicht gefunden (nach 15 s gewartet)"
    Und ist nur "LG TV SSCR2" aktiv
    Und ist "Lautsprecher (Realtek(R) Audio)" der Standard-Sound-Ausgang

  Szenario: Gerät, das es nicht mehr gibt, wird gemeldet
    Angenommen das Profil "Kopfhörer" mit den aktiven Bildschirmen
    Und im Profil "Kopfhörer" ist der Sound "USB-Kopfhörer"
    Wenn ich das Profil "Kopfhörer" anwende
    Dann wurde das Profil teilweise angewendet
    Und die Meldung nennt "Sound-Gerät „USB-Kopfhörer“ wurde nicht gefunden"

  Szenario: Windows übernimmt den Wechsel nicht
    Angenommen das Profil "Monitore" mit den aktiven Bildschirmen
    Und im Profil "Monitore" ist der Sound "LG ULTRAGEAR (NVIDIA High Definition Audio)"
    Und Windows übernimmt den neuen Sound-Ausgang nicht
    Wenn ich das Profil "Monitore" anwende
    Dann wurde das Profil teilweise angewendet
    Und die Meldung nennt "Sound-Ausgang ist „Lautsprecher (Realtek(R) Audio)“ statt „LG ULTRAGEAR (NVIDIA High Definition Audio)“."
