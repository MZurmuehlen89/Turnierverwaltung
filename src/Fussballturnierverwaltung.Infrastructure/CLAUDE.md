# CLAUDE.md — Infrastructure

Gilt zusätzlich zur Root-`CLAUDE.md` bei Arbeit an diesem Projekt.

## Database

PostgreSQL (15+, Npgsql) since #49 – SQL Server is gone, its 55 migrations live only in git history.

- **Setup:** `pwsh build/PostgreSQL-Einrichten.ps1` once per machine: login `turnierverwaltung` (no superuser, CREATEDB
  for the GUI-test databases), database `turnierverwaltung` (ICU de-DE), password into `%APPDATA%\postgresql\pgpass.conf`.
  psql: `"C:\Program Files\PostgreSQL\18\bin\psql.exe" -h localhost -U turnierverwaltung -w -d turnierverwaltung`.
- **Connection** (`Persistenz/Verbindungseinstellung`): `ConnectionStrings:Standard` from configuration wins (only set
  by the GUI tests, via environment variable); otherwise the block `Datenbank` in `einstellungen.json` (defaults
  localhost:5432, database and user `turnierverwaltung`, no password → pgpass.conf). A password entered in the app is
  stored DPAPI-encrypted (`Kennwortschutz`, Windows only). `appsettings.json` has no connection string any more.
- **Aborted logins (#680):** on Windows, PostgreSQL leaves closing the socket to process exit (RST), so a rejected login
  sometimes reaches the client as `ConnectionReset` instead of the server's message. `Verbindungspruefung` retries opening
  exactly once for that; never extend this to all connections (`EnableRetryOnFailure` repeats writes, #740).
  Tests: `VerbindungsabbruchTests` with `AnmeldungsTestServer`.
- **Commands on database level** (`CREATE`/`DROP`/`ALTER DATABASE`, `DatenbankSicherungService.VerwaltenAsync`) run
  without command timeout (#787): `DROP DATABASE` marks the database invalid, then waits for a checkpoint that can take
  minutes under load; a cancel there leaves an unusable database with all its files.
- **Collation:** every text column uses the ICU collation `deutsch` (de-DE, deterministic) defined in the model
  (`TurnierverwaltungDbContext.ConfigureConventions`), so a database created by the app sorts like one from the setup
  script. Deterministic means `==` and unique indexes distinguish upper/lower case – normalise keys on save
  (`Verband.Kurzname`, `Land.FifaCode` are upper-cased).
- **DateTime:** `timestamptz`, only `DateTimeKind.Utc` (the app writes `UtcNow`). Npgsql throws on Local/Unspecified.
- **Raw SQL** (tests, tools): identifiers are mixed case → always in double quotes (`SELECT "Name" FROM "Laender"`).
- **Moving an existing SQL Server database:** `dotnet run --project tools/DatenUmzug -- [--ersetzen]` (COPY with all
  IDs, connects as superuser `postgres` for disabled FK triggers, migrates as the database owner).

```bash
# Apply migrations (creates DB if not exists)
dotnet ef database update \
  --project src/Fussballturnierverwaltung.Infrastructure \
  --startup-project src/Fussballturnierverwaltung.WinUi

# Add a new migration after model changes
dotnet ef migrations add <Name> \
  --project src/Fussballturnierverwaltung.Infrastructure \
  --startup-project src/Fussballturnierverwaltung.WinUi
```

**Pitfall `--no-build` (#586):** the solution build writes WinUi to `bin\x64\Debug`, while `dotnet ef … --startup-project src/Fussballturnierverwaltung.WinUi --no-build` reads `bin\Debug` and silently works against a stale model. With `--no-build`, use `--startup-project src/Fussballturnierverwaltung.Infrastructure` (design-time factory `TurnierverwaltungDbContextFactory`); without `--no-build` the commands above are fine.

On every startup the WinUi app calls `DatenbankWartungService.PruefenUndErgaenzenAsync()` (`Wartung/`): `MigrateAsync()` (creates the DB / applies pending migrations), then `SeedDatenService.InitialisierenAsync()` (non-destructive Nachrüsten of missing Stammdaten and Vorlagen — on an empty DB that is the whole seed; only the Verbände are created up front). The same flow is available manually on the "Datenbankwartung" page (#370). **Both run under `WartungsSperre` (#795):** a PostgreSQL advisory lock per target database on its own connection to the `postgres` database, so WinUi and the web server starting at once do not race on `CREATE DATABASE`, migrations or the seed (EF's own lock covers none of that). The lock connection must stay `Pooling=false` – a session lock on a pooled connection would outlive the run. Tests: `WartungsSperrePostgresTests` (red without the lock). EF Core 10 makes `MigrateAsync` throw on model changes without a migration — always add the migration before starting the app.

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

## Zirkuläre Referenzen im Turnierbaum

**`TurnierBaumKnoten`** has circular self-references (Eltern/LinkerKind/RechterKind) and a circular reference back to `TurnierBaum.WurzelKnotenId`. EF Core is configured with `OnDelete(DeleteBehavior.NoAction)` throughout. When deleting a `TurnierBaum`, the repository must null out all references first, then delete nodes, then delete the tree (one transaction, #740 — steps in `TurnierBaumLoeschung`, used by `TurnierBaumRepository.LoeschenMitKnotenAsync` and `TurnierInstanzRepository.LoeschenMitSpielen`).

**`AuslosungRepository`** similarly manages a two-phase save: insert all `TurnierBaumKnoten` without links first, then update with parent/child IDs.

## Gescheitertes Speichern (#559, #713, #739)

**Repositories speichern nur über `GenericRepository.SpeichernOderVerwerfenAsync(aendern, ct)` oder `InTransaktionSpeichernUndLoeschenAsync` (nächster Abschnitt), nie direkt über `Context.SaveChangesAsync`.** Scheitert die Änderung oder das Speichern, nimmt die Methode **alle** offenen Änderungen im Kontext zurück (`AenderungenVerwerfen`) und wirft die Ausnahme unverändert weiter; die Kontexte sind je Seite gemeinsam, sonst schriebe das nächste Speichern die verworfene Änderung mit. Die Abfragen laufen davor, im `aendern` steht nur die Änderung selbst.

Gelöschte Einträge gehen über `Detached` nach `Unchanged`: Beim direkten Wechsel füllt EF die Sammlung des Elternobjekts nicht wieder auf. Ausnahme: Einträge mit geladenen Abhängigen (z. B. Verband mit Ländern) gehen direkt nach `Unchanged`, denn ihr Lösen wirft „association severed“ und überdeckte die ursprüngliche Ausnahme. `ChangeTracker.Entries()` nur einmal je Rücknahme aufrufen (Änderungssuche über den ganzen Kontext, sonst quadratische Laufzeit). Kein `ChangeTracker.Clear()` – Seiten halten nachverfolgte Objekte. Nach `ExecuteDelete` die gelöschten Objekte aus dem Kontext nehmen (`SpielRepository.AusKontextNehmen`).

Tests: `GenericRepositoryRuecknahmeTests`, `RepositoryRuecknahmeTests` (eine neue speichernde Methode dort als Fall ergänzen; verglichen wird über `Objektnetz`), `TurnierLoeschenPostgresTests`.

## Gleichzeitige Eingabe (#663)

Kontexte leben lange, andere Geräte schreiben mit. Wer Spiele samt `Ergebnis` lädt, ruft davor `Context.SpieleAuffrischenAsync(…)` mit demselben Filter wie die Abfrage auf (#803: übernimmt auch Status und Mannschaften, sonst bleibt ein fremd eingetragenes Spiel „Geplant“); `SpielErgebnis`-Zeilen werden geändert, nie ersetzt. Ausnahme (#831): die Tabellenberechnung (`AlleNachRundeFuerTabelleAsync`) liest ohne Verfolgung und braucht deshalb keine Auffrischung; ihre `Ereignisse` sind nur die Karten. Tests: `GleichzeitigeEingabePostgresTests`, `TabellenLadenPostgresTests`.

Kurze Abläufe aus Lesen und Schreiben, die kein Index absichern kann, laufen unter `Context.TurnierSperrenAsync` bzw. `IAblaufsperre` (#866: Finale, Quoten); alles, was der Ablauf entscheidet, wird erst **nach** dem Erhalt gelesen. Tests: `GleichzeitigesSpeichernPostgresTests`.

**Fremde Änderungen (#656):** Wer Ergebnis, Turnierdefinition (Kopf, Runden, Übergänge, Quoten, Vorbelegung) oder
Auslosung ändert, prüft unter der Turniersperre **vor dem ersten Schreibschritt**, ob er den letzten Stand gesehen hat,
sonst `KonfliktException`. Verglichen wird beim Ergebnis der `Spielstand`, sonst `GeaendertAm` gegen das verfolgte Objekt
(`Turnierdefinition`, `Auslosungsstand`). Bewusst kein `xmin`/Concurrency-Token: Er sähe Teiländerungen und Folgespiele
nicht. Verfolgt wird deshalb nur, was die Seite anzeigt, Listen lesen unverfolgt; `…AuffrischenAsync` erst beim Anzeigen,
sonst gälte Ungesehenes als gesehen. Ungeprüft (Letzter gewinnt): Stammdaten, Regelwerke, Ranglisten,
Mengen-Zurücksetzen, Turnier löschen. Tests: `…KonfliktPostgresTests` mit zwei `Geraete`.

## Zusammengehörende Schritte (#740)

**Zuerst ein einziger Speichervorgang:** EF speichert ihn in einer Transaktion, und die Rücknahme oben reicht. Neue Objekte, die aufeinander verweisen, über die Navigation verknüpfen statt erst die Id abzuwarten (Rückspiel → `Hinspiel`); Ergebnis, Ereignisse und zurückgesetzte Rückspiele speichert `ErgebnisSetzenAsync` zusammen.

**Nur wo `ExecuteDelete` dazukommt:** `InTransaktionSpeichernUndLoeschenAsync(turnierId, aendern, loeschen, ct)`. Es speichert mit `acceptAllChangesOnSuccess: false` und ruft `AcceptAllChanges` erst nach dem Commit auf; sonst gälten die Änderungen nach einem Rollback als gespeichert und die Rücknahme ließe sie stehen. In `loeschen` nur `ExecuteDelete` (kein zweites `SaveChanges`). Gelöschte Objekte erst **nach** dem Aufruf aus dem Kontext nehmen, vor dem Commit kann noch ein Rollback kommen. Dieses Aufräumen darf nicht mehr scheitern, sonst meldet die App einen Fehler, obwohl gelöscht ist: nur `Detached` setzen (`AusKontextNehmen`; bei Kaskaden der Datenbank `KaskadeImKontext`), nie `Remove`. InMemory kennt keine Transaktionen: dort ein einziger Speichervorgang mit `RemoveRange`; `LoeschenMitSpielen` läuft nur gegen PostgreSQL.

**Bewusst nicht atomar:** der Neuaufbau des Turnierbaums (abgeleitet; ein halber Baum weicht vom Plan ab und wird beim nächsten Aufbau ersetzt).

Tests: `LoeschenAtomarPostgresTests` und `VorgaengeAtomarTests` lassen nacheinander jeden Schritt scheitern.

## Sichtbarkeit und zweites Netz unter den Diensten (#659)

Fremde Turniere filtert der DbContext aus jeder Abfrage (`SichtbarkeitEinrichten`). Entitäten mit `TurnierInstanzId`
bekommen den Filter von selbst; hängt etwas nur an einem Elternsatz, darf es nur über diesen gelesen werden.
`IgnoreQueryFilters` nur für Vorlagen. Tests: `SichtbarkeitTests`.

`Turniersperre` hängt am Kontext jedes Benutzers, der nur in einzelnen Turnieren schreiben darf: Jeder geänderte Datensatz muss
über alle Fremdschlüssel (`Turnierzugehoerigkeit`, alter und neuer Wert) zu einem Turnier mit dem nötigen Recht führen. Neuer
Entitätstyp: ohne Weg zum Turnier ist er gesperrt; ein neuer Fremdschlüssel **auf** einen Turnier-Datensatz braucht eine Zeile
in `Turnierzugehoerigkeit.Abfrage` (`TurnierzugehoerigkeitTests` schlägt an). `ExecuteDelete`/`-Update`/`-Sql` nur über
`InTransaktionSpeichernUndLoeschenAsync` mit der Turnier-Id **aus der Datenbank**, nie aus einem Parameter der Oberfläche.
Tests: `TurniersperrePostgresTests`.

## Angelegt und geändert (#660)

`Persistenz/Protokollstempel` (Interceptor aus `OnConfiguring`, läuft nach der Turniersperre) stempelt jede
`ProtokollierteEntitaet` beim `SaveChanges`; Dienste setzen die Felder nie. Ein neuer Teil eines Hauptdatensatzes
gehört in `Hauptdatensaetze`, sonst ändert er ihn nicht. Der Seed läuft mit `OhneBenutzer`. Tests:
`ProtokollstempelTests`.

## Seed-Bildmaterial (#633)

Only the flag-icons flags (MIT) are in the repo (`Seed/Bildmaterial/Flaggen/`). Crests, team images, logos and the
Chinese Taipei Olympic flag are protected: never commit them here, they belong in the private repo
`Turnierverwaltung-Bildmaterial`, cloned into the git-ignored `Seed/Bildmaterial/Privat/`. The build embeds both
(public first). CI has no `Privat` folder: tests build the seed via `SeedTestDienst` (`KeineBilder` = without images).

## Aus dem Seed gestrichene Vereine (#592)

Die Nachrüstung legt nur an, was fehlt. Streicht man einen Verein aus `VereinsmannschaftenSeedDaten`, trägt man ihn
zusätzlich in `VereinsDublettenBereinigung.Entfernte` ein (mit den früheren Seed-Werten): der Start löscht ihn in
bestehenden Datenbanken, aber nur unverändert und unverwendet. Die Verweisprüfung (`IstVerwendet`) listet alle
Fremdschlüssel auf `Mannschaften` von Hand – bei einer neuen Tabelle mit Verweis dort ergänzen.
