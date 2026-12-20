# language: de
Funktionalität: Profilverwaltung
  Damit ich beliebig viele Setups mit einem Klick wechseln kann,
  speichere ich Profile aus dem aktuellen Zustand und kann sie umbenennen, sortieren und löschen.
  Die App erkennt, welches Profil gerade aktiv ist, und verliert keine Daten bei einer beschädigten Datei.

  Grundlage:
    Angenommen die Hardware entspricht der Aufnahme "rtx2080-aoc-lg-tv"

  Szenario: Aktuellen Zustand als Profil speichern
    Wenn ich den aktuellen Zustand als Profil "Monitore" speichere
    Dann gibt es die Profile "Monitore"
    Und das Profil "Monitore" enthält "Q27G2SG4" mit 2560x1440 bei 120 Hz als Hauptbildschirm
    Und das Profil "Monitore" enthält für "Q27G2SG4" die Skalierung 125 %
    Und das Profil "Monitore" nutzt den Sound "Lautsprecher (Realtek(R) Audio)"
    Und ist das aktive Profil "Monitore"

  Szenario: Umbenennen, Sortieren und Löschen bleiben nach einem Neustart erhalten
    Angenommen die gespeicherten Profile "Monitore, TV, Kino"
    Wenn ich das Profil "Kino" in "Film" umbenenne
    Und ich das Profil "Film" nach oben schiebe
    Und ich das Profil "Monitore" lösche
    Und die App neu startet
    Dann gibt es die Profile "Film, TV"

  Szenario: Doppelte Namen werden abgelehnt
    Angenommen die gespeicherten Profile "Monitore, TV"
    Wenn ich das Profil "TV" in "monitore" umbenenne
    Dann wird das abgelehnt mit "gibt es schon"
    Und gibt es die Profile "Monitore, TV"

  Szenario: Neue Profile bekommen einen freien Namen
    Angenommen die gespeicherten Profile "Monitore, Monitore 2"
    Dann der nächste freie Name für "Monitore" ist "Monitore 3"
    Und der nächste freie Name für "TV" ist "TV"

  Szenario: Das aktive Profil wird nach einem Wechsel erkannt
    Angenommen das Profil "Monitore" mit den aktiven Bildschirmen
    Und das Profil "TV" mit nur "LG TV SSCR2" in 3840x2160 bei 120 Hz
    Dann ist das aktive Profil "Monitore"
    Wenn ich das Profil "TV" anwende
    Dann ist das aktive Profil "TV"

  Szenario: Beschädigte Profil-Datei wird gesichert statt überschrieben
    Angenommen die Profil-Datei ist beschädigt
    Wenn die App neu startet
    Dann gibt es keine Profile
    Und die Warnung nennt "wurde nach profiles.json.defekt-"
    Und die beschädigte Datei liegt als Sicherung im Datenordner
