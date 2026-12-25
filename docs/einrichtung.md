# Turnierverwaltung einrichten

Die Turnierverwaltung läuft auf einem PC: Programm, Datenbank und Weboberfläche. Nötig ist Windows 10 (ab 1809) oder
Windows 11 mit 64 Bit. Adminrechte, eine Internetverbindung oder weitere Programme braucht es nicht.

## Installieren

1. `Turnierverwaltung-Setup-….exe` starten.
2. Windows warnt beim ersten Start („Der Computer wurde durch Windows geschützt“), weil das Programm nicht signiert
   ist: **Weitere Informationen** und dann **Trotzdem ausführen**.
3. Dem Assistenten folgen. Das Programm landet im Benutzerprofil und steht danach im Startmenü.

## Erster Start

Die App fragt, wo die Turniere gespeichert werden sollen. **Auf diesem PC (empfohlen)** wählen: Die mitgelieferte
Datenbank wird eingerichtet und mit den Grunddaten gefüllt, danach öffnet sich das Hauptfenster. Die Datenbank läuft
nur, solange die App geöffnet ist, und ist nur von diesem PC aus erreichbar.

Bricht die Einrichtung ab, **Erneut versuchen** wählen. Sie macht dort weiter, wo es gescheitert ist.

## Weboberfläche

Unter **Wartung → Web-Zugang** den Schalter einschalten, dann **Im Browser öffnen**. Der Zugang gilt nur auf diesem PC.
Eine Anmeldung gibt es noch nicht: Solange er eingeschaltet ist, kann jeder Benutzer dieses PCs die Oberfläche öffnen.

Meldet die Seite, dass der Port belegt ist, in PowerShell einen anderen festlegen und die App neu starten:

```powershell
setx Web__Port 5090
```

## Sichern und Umzug auf einen anderen PC

Unter **Wartung → Datenbankwartung** legt **Sichern** eine Sicherung an. Gesichert wird nur auf Knopfdruck.
**Ordner öffnen** zeigt die Dateien (`%APPDATA%\Turnierverwaltung\sicherungen`); eine Kopie auf einem Stick oder einem
anderen Laufwerk schützt auch bei einem Defekt des PCs.

Umzug:

1. Auf dem alten PC sichern und die Datei mit der Endung `.dump` kopieren.
2. Auf dem neuen PC installieren und „Auf diesem PC“ einrichten.
3. Unter **Datenbankwartung** auf **Ordner öffnen**, die Datei dort ablegen und die Seite neu öffnen.
4. Die Sicherung auswählen und **Wiederherstellen**. Die App startet danach neu.

Nur die Sicherung umziehen, nie den Ordner der Datenbank: Sein Zugang gilt nur für den Windows-Benutzer, der ihn
angelegt hat.

## Aktualisieren und Entfernen

Zum **Aktualisieren** die App schließen und das neue Setup ausführen. Turniere und Einstellungen bleiben.

Beim **Entfernen** (Windows-Einstellungen → Apps) bleiben Datenbank, Sicherungen und Einstellungen liegen. Wer alles
löschen will, entfernt danach diese beiden Ordner von Hand. Damit sind alle Turniere weg.

- `%LOCALAPPDATA%\Turnierverwaltung` (Datenbank)
- `%APPDATA%\Turnierverwaltung` (Einstellungen, Sicherungen, Protokolle)

## Einrichtung von Hand mit einem eigenen PostgreSQL-Server

Nur nötig, wenn ein vorhandener oder selbst betriebener Server genutzt werden soll.

1. PostgreSQL (ab Version 15) von <https://www.postgresql.org/download/windows/> installieren. Dafür braucht es
   Adminrechte; der Installer fragt nach einem Kennwort für den Administrator `postgres`.
2. Die **SQL Shell (psql)** aus dem Startmenü öffnen, die Fragen mit der Eingabetaste bestätigen und das Kennwort aus
   Schritt 1 eingeben.
3. Anmeldung und Datenbank anlegen. Die zweite Zeile fragt nach dem neuen Kennwort.

   ```sql
   CREATE ROLE turnierverwaltung LOGIN CREATEDB;
   \password turnierverwaltung
   CREATE DATABASE turnierverwaltung OWNER turnierverwaltung TEMPLATE template0 ENCODING 'UTF8' LOCALE_PROVIDER icu ICU_LOCALE 'de-DE' LOCALE 'C';
   ```

4. Die App starten, **Vorhandener PostgreSQL-Server** wählen, Server `localhost`, Port `5432`, Datenbank und Benutzer
   `turnierverwaltung` und das Kennwort eintragen, dann **Verbinden**. Die Tabellen und Grunddaten legt die App an.

## Hilfe bei verlorenem Zugang

**Die App zeigt das Startfenster, obwohl schon Turniere da waren.** Die Einstellungen fehlen oder passen nicht mehr.
**Auf diesem PC** wählen, oder **Erneut versuchen**, wenn das Fenster diesen Knopf zeigt. Steht dort ein Formular,
zuerst **Zurück**. Die vorhandene Datenbank wird wieder angeschlossen, mit allen Turnieren.

**Meldung: „… ihr Zugang (zugang.json) fehlt oder ist für diesen Windows-Benutzer nicht lesbar.“** Die Datenbank ist
unversehrt, nur ihr Kennwort ist nicht mehr lesbar. Mit einer Sicherung: den Ordner
`%LOCALAPPDATA%\Turnierverwaltung\datenbankserver` umbenennen, die App neu starten, neu einrichten und wiederherstellen.

Ohne Sicherung lässt sich eine holen. Die App vorher schließen.

1. In `%LOCALAPPDATA%\Turnierverwaltung\datenbankserver\daten\pg_hba.conf` in allen Zeilen ohne `#` am Anfang
   `scram-sha-256` durch `trust` ersetzen und speichern. Damit fragt der Server kurzzeitig nach keinem Kennwort.
2. In PowerShell nacheinander ausführen:

   ```powershell
   $pg = "$env:LOCALAPPDATA\Programs\Turnierverwaltung\pgsql\bin"
   $daten = "$env:LOCALAPPDATA\Turnierverwaltung\datenbankserver\daten"
   & "$pg\pg_ctl.exe" start -D $daten -o "-p 5499" -l "$env:TEMP\turnierverwaltung-rettung.log"
   New-Item -ItemType Directory -Force "$env:APPDATA\Turnierverwaltung\sicherungen" | Out-Null
   & "$pg\pg_dump.exe" -h localhost -p 5499 -U postgres -Fc -f "$env:APPDATA\Turnierverwaltung\sicherungen\gerettet.dump" turnierverwaltung
   & "$pg\pg_ctl.exe" stop -D $daten
   ```

3. Den Ordner `datenbankserver` umbenennen, die App starten, neu einrichten und die Sicherung `gerettet`
   wiederherstellen.
