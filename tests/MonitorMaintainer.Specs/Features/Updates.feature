# language: de
Funktionalität: Updates in der App
  Wie bei EasyKitchen erkennt die App neue Releases auf GitHub beim Start und danach stündlich
  und bietet sie an. Ein Klick lädt die neue Version, prüft die Prüfsumme, tauscht die EXE aus
  und startet neu. Profile und Einstellungen bleiben erhalten.

  Grundlage:
    Angenommen installiert ist Version "0.1.1"

  Szenario: Beim Start ein neues Release finden und per Klick aktualisieren
    Angenommen auf GitHub ist Version "0.2.0" mit den Notizen "Updates in der App" veröffentlicht
    Wenn die App startet und 5 Sekunden vergehen
    Dann öffnet sich der Update-Dialog für "0.2.0" mit den Notizen "Updates in der App"
    Und das Update wird im Fenster und im Tray angeboten
    Wenn ich auf "Jetzt aktualisieren" klicke
    Dann liegt Version "0.2.0" an der Stelle der EXE
    Und die bisherige EXE liegt als ".old" daneben

  Szenario: Ein Release während der Nutzung meldet sich nur mit einer Benachrichtigung
    Angenommen auf GitHub ist noch kein Release veröffentlicht
    Wenn die App startet und 5 Sekunden vergehen
    Dann wird kein Update angeboten
    Wenn auf GitHub Version "0.2.0" veröffentlicht wird
    Und 1 Stunde vergeht
    Dann erscheint eine Benachrichtigung für "0.2.0"
    Und es öffnet sich kein Dialog
    Und das Update wird im Fenster und im Tray angeboten

  Szenario: Eine Version überspringen
    Angenommen auf GitHub ist Version "0.2.0" veröffentlicht
    Wenn die App startet und 5 Sekunden vergehen
    Und ich "Version überspringen" wähle
    Dann wird kein Update angeboten
    Wenn die App neu startet und 5 Sekunden vergehen
    Dann wird kein Update angeboten
    Und es öffnet sich kein Dialog
    Wenn ich nach Updates suche
    Dann wird das Update im Fenster und im Tray angeboten

  Szenario: Ohne Internet später erneut versuchen
    Angenommen das Internet ist weg
    Und auf GitHub ist Version "0.2.0" veröffentlicht
    Wenn die App startet und 5 Sekunden vergehen
    Dann zeigt die App "GitHub ist gerade nicht erreichbar (z. B. offline)."
    Und es wird kein Update angeboten
    Wenn das Internet wieder da ist und 5 Minuten vergehen
    Dann erscheint eine Benachrichtigung für "0.2.0"

  Szenario: Eine veränderte Datei wird nicht installiert
    Angenommen auf GitHub ist Version "0.2.0" mit falscher Prüfsumme veröffentlicht
    Wenn die App startet und 5 Sekunden vergehen
    Und ich auf "Jetzt aktualisieren" klicke
    Dann zeigt die App "Die Prüfsumme der heruntergeladenen Datei stimmt nicht. Das Update wurde verworfen."
    Und die EXE ist unverändert
