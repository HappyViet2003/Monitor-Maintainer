# language: de
Funktionalität: Bildschirm anlassen
  Damit der Bildschirm bei einem Film oder einer Präsentation nicht ausgeht,
  lässt "Bildschirm anlassen" im Tray-Menü Bildschirm und PC für eine gewählte Zeit
  oder unbegrenzt an, wie Amphetamine unter macOS.

  Grundlage:
    Angenommen es ist 14:00 Uhr

  Szenario: Das Menü bietet die üblichen Zeiten an
    Dann bietet "Bildschirm anlassen" "30 Minuten, 1 Stunde, 2 Stunden, 4 Stunden, Unbegrenzt" an
    Und der Bildschirm darf ausgehen

  Szenario: Für eine Stunde anlassen
    Wenn ich "Bildschirm anlassen" für "1 Stunde" wähle
    Dann bleibt der Bildschirm an
    Und "1 Stunde" ist abgehakt
    Und der Hinweis lautet "Bildschirm bleibt an bis 15:00"
    Wenn 59 Minuten vergehen
    Dann bleibt der Bildschirm an
    Wenn 1 Minute vergeht
    Dann darf der Bildschirm ausgehen
    Und die App meldet, dass die Zeit abgelaufen ist

  Szenario: Unbegrenzt anlassen und selbst ausschalten
    Wenn ich "Bildschirm anlassen" für "Unbegrenzt" wähle
    Und 3 Tage vergehen
    Dann bleibt der Bildschirm an
    Und der Hinweis lautet "Bildschirm bleibt an (unbegrenzt)"
    Wenn ich "Bildschirm anlassen" ausschalte
    Dann darf der Bildschirm ausgehen
    Und die App meldet keinen Ablauf

  Szenario: Eine neue Wahl ersetzt die laufende
    Wenn ich "Bildschirm anlassen" für "30 Minuten" wähle
    Und 20 Minuten vergehen
    Und ich "Bildschirm anlassen" für "2 Stunden" wähle
    Dann "2 Stunden" ist abgehakt
    Und "30 Minuten" ist nicht abgehakt
    Und der Hinweis lautet "Bildschirm bleibt an bis 16:20"
    Wenn 30 Minuten vergehen
    Dann bleibt der Bildschirm an

  Szenario: Windows verweigert das Anlassen
    Angenommen Windows verweigert das Anlassen des Bildschirms
    Wenn ich "Bildschirm anlassen" für "1 Stunde" wähle
    Dann sehe ich den Fehler "Windows verweigert den Power-Request"
    Und der Bildschirm darf ausgehen
