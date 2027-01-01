# Eigener Datenbankserver und Web-Server (Infrastructure)

## Eigener Datenbankserver (#52)

`Datenbankserver/DatenbankEinrichtung` (`IDatenbankEinrichtung`): portables PostgreSQL unter
`Datenpfade.Datenbankserver`, nur bei `DatenbankVerbindung.EigenerServer`. Programme: `pgsql\bin` neben der App, sonst
Konfiguration `Datenbankserver:Programmordner`.

- **`pg_ctl start` nie mit umgeleiteter Ausgabe** (der Server erbt sie, der Aufruf kehrt nicht zurück); Fehler aus
  `server.log` lesen. `WerkzeugAufruf` taugt nur für `initdb`, `status`, `stop`.
- Jeder Schritt prüft zuerst, ob er erledigt ist. Ein vorhandener Ordner `daten` wird nie angefasst; `initdb` läuft in
  einen Nebenordner. Das Administrator-Kennwort steht **vor** `initdb` in `zugang.json`.
- Sperrdateien (`Dateisperre`): `instanz.sperre` hält jede Instanz gemeinsam, wer sie exklusiv bekommt, stoppt den
  Server; `start.sperre` serialisiert Einrichten und Starten.
- `pg_ctl start` wird auch bei einem Abbruch zu Ende abgewartet, sonst bliebe der Server verwaist. Ein Neustart der App
  geht über `AppNeustart` (stoppt vorher Web- und Datenbankserver; `Window.Closed` feuert dabei nicht).
- **Kennwörter gehen nie nach GitHub**, auch nicht verschlüsselt: `zugang.json`, `einstellungen.json` und `server.log`
  gehören in kein Artefakt, und keine Testmeldung gibt ein Kennwort oder eine Verbindungszeichenfolge aus
  (vergleichen mit `(a == b).Should().BeTrue()`).
- **Tests** (`Tests/Datenbankserver/EigenerServerTests`): echtes `initdb`/`pg_ctl` in einem Temp-Ordner
  (`Serverumgebung`), nur Windows. Programme aus `Datenbankserver__Programmordner` (gesetzt = sie müssen laufen, CI-Job
  `eigener-server`) oder der lokalen Installation. `Dispose` auf der Instanz stellt den Absturz nach. `initdb` dauert
  ~15 s, neue Fälle nutzen deshalb die Fixture `EingerichteterServer`.

## Web-Server neben der App (#52)

`Webzugang/WebServerProzess` (`IWebServer`) startet das
Programm aus `Web:Programm`, sonst `web\Fussballturnierverwaltung.Web.exe` neben der App; Port `Web:Port` (5080), nur localhost. Die Verbindung geht als
`ConnectionStrings__Standard` in die Umgebung des Kindprozesses, nie auf die Befehlszeile. `ProzessBindung`
(Windows-Auftragsobjekt) beendet ihn auch beim Absturz der App. Schalter, Zustände und Meldungen: `WebZugang`
(Application): Die Stellung gilt je Instanz, gespeichert wird nur, was der Nutzer schaltet – ein gescheiterter Start
speichert nichts (zweite Instanz!). Im Debug-Bau braucht F5 keinen Handgriff (#845): Die
WinUI trägt den `bin`-Ordner des Web-Projekts als Assembly-Metadatum und setzt `Web:Programm` auf den zuletzt gebauten
Stand (`EntwicklungsWebProgramm`). Gebaut wird das Web-Projekt von der Solution; baut man nur die WinUI, bleibt es alt.

- **Tests:** `Tests/Webzugang/WebServerProzessTests` (echtes Programm gegen den eigenen Datenbankserver, nur Windows),
  GUI `WebZugangTests` (Beenden und Absturz der App).
- **Freigabe im Netz (#843)**, Netzerkennung und Firewall-Regel: `src/Fussballturnierverwaltung.Application/Webzugang/CLAUDE.md`.
