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

Unter **Administration → Web-Zugang** den Schalter einschalten, dann **Im Browser öffnen**. Der Zugang gilt nur auf diesem PC.

Die Oberfläche verlangt eine Anmeldung. **Im Browser öffnen** meldet als Administrator an; die Anmeldung endet, wenn der
Browser geschlossen wird oder der Web-Zugang neu startet. **Abmelden** beendet sie in allen Tabs und Browsern. Wer die Adresse selbst eintippt, sieht nur die Anmeldeseite.
Läuft der Web-Server ohne die App, gibt dieser Befehl auf demselben Rechner und mit denselben Einstellungen wie beim
Server einen Link für die Anmeldung aus. Er gilt einmal und zwei Minuten:

```powershell
Fussballturnierverwaltung.Web.exe --administrator-link
```

Meldet die Seite, dass der Port belegt ist, in PowerShell einen anderen festlegen und die App neu starten:

```powershell
setx Web__Port 5090
```

## Benutzer und Turnierteam

An der Weboberfläche melden sich Benutzer mit QR-Code oder PIN an, ein Kennwort haben sie nicht. Verwalten kann sie
nur ein App-Administrator:

1. Unter **Administration → Benutzer** **Neu**, den Namen eintragen und **Speichern**. Die Frist (**Gültig bis**) ist
   freiwillig. Wer alles darf, auch Turniere anlegen und Stammdaten pflegen, bekommt den Haken **App-Administrator**.
2. **QR-Code und PIN zeigen**: Der Benutzer scannt den QR-Code oder tippt auf der Anmeldeseite die PIN ein. Den QR-Code
   gibt es nur, solange der Web-Zugang eingeschaltet ist.

Zugeordnet wird beim Benutzer (Abschnitt **Turniere**) oder am Turnier (Reiter **Turnierteam**, bei Vorlagen gesperrt);
beide zeigen dieselben Daten. Mehrere lassen sich auf einmal mit einer Rolle hinzufügen, je Turnier eine. Hinzufügen, Entfernen und eine geänderte Rolle
gelten erst mit **Speichern** in der Befehlsleiste; **Abbrechen** verwirft sie.

- **Zuschauer** sehen das Turnier und ändern nichts.
- **Turnierhelfer** tragen außerdem Ergebnisse ein und ändern sie.
- **Turnierleitung** führt das Turnier (Turnierkopf, Status, Runden, Auslosung, Spielplan, Ergebnisse, Simulation,
  Export) und ordnet im Reiter **Turnierteam** Zuschauer und Turnierhelfer zu.

Nur der App-Administrator legt Turniere an, klont und löscht sie, pflegt Vorlagen, Stammdaten, Regelwerke, Ranglisten
und Benutzer und vergibt die Turnierleitung. Die Einzelheiten zeigt die Tabelle **Was darf welche Rolle?** unter der
Zuordnungsliste. Wer kein App-Administrator ist, sieht nur die Turniere, denen er zugeordnet ist, und die, bei denen im
Turnierkopf **Für alle Zuschauer sichtbar** gesetzt ist.

Eine Anmeldung gilt für ein Gerät. Für ein anderes meldet sich der Benutzer erst ab, oder der Administrator erzeugt mit
**Neuer Code** einen neuen. Eine Frist, die früher als in 24 Stunden endet, wird dabei bis 24 Stunden ab jetzt
verlängert.

- **Deaktivieren** sperrt den Benutzer, **Aktivieren** lässt denselben Code wieder gelten. Die Liste zeigt anfangs nur
  die Aktiven.
- **Löschen** geht, solange er keinem Turnier zugeordnet ist, und ist endgültig. Sonst nennt das Formular den Grund.
- **Anonymisieren** entfernt Name, Code und Turniere endgültig, nur die Nummer bleibt.

Deaktivieren, Löschen, Anonymisieren, ein neuer Code und der Ablauf der Frist melden den Benutzer innerhalb von
30 Sekunden ab. Nach fünf falschen PINs ist die PIN-Anmeldung für fünf Minuten gesperrt; der QR-Code geht weiter.

Helfer-Zugänge aus früheren Versionen stehen als Benutzer in der Liste: mit demselben Code, als Zuschauer ihres
Turniers.

Solange der Web-Zugang nur auf diesem PC erreichbar ist, kommen Telefone noch nicht an die Oberfläche.

## Sichern und Umzug auf einen anderen PC

Unter **Administration → Datenbankwartung** legt **Sichern** eine Sicherung an. Gesichert wird nur auf Knopfdruck.
**Ordner öffnen** zeigt die Dateien (`%APPDATA%\Turnierverwaltung\sicherungen`); eine Kopie auf einem Stick oder einem
anderen Laufwerk schützt auch bei einem Defekt des PCs.

Umzug:

1. Auf dem alten PC sichern und die Datei mit der Endung `.dump` kopieren.
2. Auf dem neuen PC installieren und „Auf diesem PC“ einrichten.
3. Unter **Datenbankwartung** auf **Ordner öffnen**, die Datei dort ablegen und die Seite neu öffnen.
4. Die Sicherung auswählen und **Wiederherstellen**. Die App startet danach neu.

Nur die Sicherung umziehen, nie den Ordner der Datenbank: Sein Zugang gilt nur für den Windows-Benutzer, der ihn
angelegt hat.

Für die Benutzer heißt das:

- Eine Sicherung bringt sie auf dem damaligen Stand zurück: auch inzwischen deaktivierte oder gelöschte, und
  anonymisierte wieder mit Namen. Nach dem Wiederherstellen die Seite **Benutzer** prüfen.
- Auf einem anderen PC oder unter einem anderen Windows-Benutzer sind die alten Codes nicht lesbar. Für jeden Benutzer
  mit **Neuer Code** einen neuen erzeugen.

## Aktualisieren und Entfernen

Zum **Aktualisieren** die App schließen und das neue Setup ausführen. Turniere und Einstellungen bleiben.

Beim **Entfernen** (Windows-Einstellungen → Apps) bleiben Datenbank, Sicherungen und Einstellungen liegen. Wer alles
löschen will, entfernt danach diese beiden Ordner von Hand. Damit sind alle Turniere weg.

- `%LOCALAPPDATA%\Turnierverwaltung` (Datenbank)
- `%APPDATA%\Turnierverwaltung` (Einstellungen, Sicherungen, Protokolle, Schlüssel der Anmeldung)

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
