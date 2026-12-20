# language: de
Funktionalität: Datenablage
  Damit meine Profile und Einstellungen erhalten bleiben,
  möchte ich, dass die App alle Daten an einem festen Ort pro Benutzer speichert.

  Szenario: Standardablage im Benutzerprofil
    Angenommen der Ordner für Anwendungsdaten ist "C:\Users\Test\AppData\Roaming"
    Und es ist kein eigener Datenordner gesetzt
    Wenn die App ihre Ablage bestimmt
    Dann liegen die Daten in "C:\Users\Test\AppData\Roaming\Monitor-Maintainer"
    Und die Profile liegen in "profiles.json" in diesem Ordner

  Szenario: Eigener Datenordner für Tests oder portable Nutzung
    Angenommen der Ordner für Anwendungsdaten ist "C:\Users\Test\AppData\Roaming"
    Und der eigene Datenordner ist "D:\Portable\MM"
    Wenn die App ihre Ablage bestimmt
    Dann liegen die Daten in "D:\Portable\MM"

  Szenariogrundriss: Alle Dateien der App liegen im Datenordner
    Angenommen der eigene Datenordner ist "D:\MM"
    Wenn die App ihre Ablage bestimmt
    Dann liegt "<Zweck>" unter "<Pfad>"

    Beispiele:
      | Zweck                         | Pfad                        |
      | Profile                       | D:\MM\profiles.json         |
      | Einstellungen                 | D:\MM\settings.json         |
      | Rücksprung-Snapshot           | D:\MM\pending-revert.json   |
      | Letzte bestätigte Konfig      | D:\MM\last-confirmed.json   |
      | Protokolle                    | D:\MM\logs                  |
