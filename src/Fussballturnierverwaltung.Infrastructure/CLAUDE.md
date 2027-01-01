# CLAUDE.md — Infrastructure

## Database

PostgreSQL (15+, Npgsql) since #49; the SQL Server migrations live only in git history.

- **Setup:** `pwsh build/PostgreSQL-Einrichten.ps1` once per machine: login `turnierverwaltung` (no superuser, CREATEDB
  for the GUI-test databases), database `turnierverwaltung` (ICU de-DE), password into `%APPDATA%\postgresql\pgpass.conf`.
  psql: `"C:\Program Files\PostgreSQL\18\bin\psql.exe" -h localhost -U turnierverwaltung -w -d turnierverwaltung`.
- **Connection** (`Persistenz/Verbindungseinstellung`): `ConnectionStrings:Standard` from configuration wins (GUI tests);
  otherwise the block `Datenbank` in `einstellungen.json` (no password → pgpass.conf; one entered in the app is stored
  DPAPI-encrypted, `Kennwortschutz`).
- **Aborted logins (#680):** on Windows a rejected login sometimes arrives as `ConnectionReset`. `Verbindungspruefung`
  retries opening exactly once; never extend this to all connections (`EnableRetryOnFailure` repeats writes, #740).
  Tests: `VerbindungsabbruchTests`.
- **`CREATE`/`DROP`/`ALTER DATABASE`** (`DatenbankSicherungService.VerwaltenAsync`) run without command timeout (#787):
  a cancelled `DROP` leaves an unusable database.
- **Collation:** every text column uses the ICU collation `deutsch` (`ConfigureConventions`). It is deterministic, so
  `==` and unique indexes are case-sensitive – normalise keys on save (`Verband.Kurzname`, `Land.FifaCode` upper-case).
- **DateTime:** `timestamptz`, only `DateTimeKind.Utc`; Npgsql throws otherwise.
- **Raw SQL:** identifiers are mixed case → always double-quoted (`SELECT "Name" FROM "Laender"`).
- **Moving an existing SQL Server database:** `dotnet run --project tools/DatenUmzug -- [--ersetzen]`.

```bash
# Apply migrations (creates DB if not exists)
dotnet ef database update --project src/Fussballturnierverwaltung.Infrastructure --startup-project src/Fussballturnierverwaltung.WinUi

# Add a new migration after model changes
dotnet ef migrations add <Name> --project src/Fussballturnierverwaltung.Infrastructure --startup-project src/Fussballturnierverwaltung.WinUi
```

**Pitfall `--no-build` (#586):** the solution build writes WinUi to `bin\x64\Debug`, `dotnet ef --no-build` reads
`bin\Debug` and silently uses a stale model. With `--no-build`, use `--startup-project …Infrastructure`.

**Startup:** `DatenbankWartungService.PruefenUndErgaenzenAsync()` (`Wartung/`, also page „Datenbankwartung“, #370) runs
`MigrateAsync()` and then the non-destructive seed Nachrüsten. Both run under `WartungsSperre` (#795, PostgreSQL advisory
lock on its own `Pooling=false` connection to database `postgres`), so WinUi and web server do not race. EF Core 10 makes
`MigrateAsync` throw on model changes without a migration – add it before starting the app.

## Zusatzthemen (vor Änderungen lesen)

- `Datenbankserver.md`: eigener PostgreSQL-Server (`Datenbankserver/DatenbankEinrichtung`, `pg_ctl`, Sperrdateien) und
  Start des Web-Servers aus der App (`Webzugang/WebServerProzess`).
- `Seed.md`: Bildmaterial und aus dem Seed gestrichene Vereine.
- **Kennwörter gehen nie nach GitHub**, auch nicht verschlüsselt: `zugang.json`, `einstellungen.json` und `server.log`
  gehören in kein Artefakt, und keine Testmeldung gibt ein Kennwort oder eine Verbindungszeichenfolge aus.
- **Geschützte Bilder** (Wappen, Teambilder, Logos) nie in dieses Repo committen (`Seed.md`).

## Turnierbaum (zirkuläre Referenzen)

`TurnierBaumKnoten` verweist auf Eltern/Kinder, `TurnierBaum.WurzelKnotenId` zurück; überall `DeleteBehavior.NoAction`.
Löschen: erst Referenzen nullen, dann Knoten, dann Baum, in einer Transaktion (`TurnierBaumLoeschung`, #740). Speichern
(`AuslosungRepository`): erst alle Knoten ohne Verknüpfung einfügen, dann die Eltern-/Kind-Ids setzen.

## Gescheitertes Speichern (#559, #713, #739)

**Repositories speichern nur über `GenericRepository.SpeichernOderVerwerfenAsync` oder `InTransaktionSpeichernUndLoeschenAsync`, nie direkt über `SaveChangesAsync`.** Scheitert es, nimmt die Methode alle offenen Änderungen zurück (`AenderungenVerwerfen`), weil Seiten sich den Kontext teilen. Abfragen laufen davor, in `aendern` steht nur die Änderung.

In der Rücknahme: gelöschte Einträge über `Detached` nach `Unchanged` (sonst füllt EF die Sammlung des Elternobjekts nicht); Einträge mit geladenen Abhängigen direkt nach `Unchanged` („association severed“). `ChangeTracker.Entries()` nur einmal je Rücknahme, kein `ChangeTracker.Clear()` (Seiten halten Objekte). Nach `ExecuteDelete` die Objekte aus dem Kontext nehmen (`SpielRepository.AusKontextNehmen`).

Tests: `GenericRepositoryRuecknahmeTests`, `RepositoryRuecknahmeTests` (neue speichernde Methode dort als Fall ergänzen), `TurnierLoeschenPostgresTests`.

## Zusammengehörende Schritte (#740)

**Zuerst ein einziger Speichervorgang** (EF-Transaktion, Rücknahme reicht): neue Objekte über die Navigation verknüpfen statt erst die Id abzuwarten.

**Nur wo `ExecuteDelete` dazukommt:** `InTransaktionSpeichernUndLoeschenAsync(turnierId, aendern, loeschen, ct)`; in `loeschen` nur `ExecuteDelete`, kein zweites `SaveChanges`. Gelöschte Objekte erst **nach** dem Aufruf aus dem Kontext nehmen und dabei nur `Detached` setzen (`AusKontextNehmen`, bei DB-Kaskaden `KaskadeImKontext`), nie `Remove` – das Aufräumen darf nicht mehr scheitern. InMemory kennt keine Transaktionen: dort ein Speichervorgang mit `RemoveRange`; `LoeschenMitSpielen` läuft nur gegen PostgreSQL.

**Bewusst nicht atomar:** der Neuaufbau des Turnierbaums (abgeleitet, wird beim nächsten Aufbau ersetzt). Tests: `LoeschenAtomarPostgresTests`, `VorgaengeAtomarTests`.

## Gleichzeitige Eingabe (#663, #656)

- Kontexte leben lange, andere Geräte schreiben mit. Wer Spiele samt `Ergebnis` lädt, ruft davor `Context.SpieleAuffrischenAsync(…)` mit demselben Filter auf (#803); `SpielErgebnis`-Zeilen werden geändert, nie ersetzt. Ausnahme (#831): `AlleNachRundeFuerTabelleAsync` liest unverfolgt; ihre `Ereignisse` sind nur die Karten. Tests: `GleichzeitigeEingabePostgresTests`, `TabellenLadenPostgresTests`.
- Abläufe aus Lesen und Schreiben, die kein Index absichern kann, laufen unter `Context.TurnierSperrenAsync` bzw. `IAblaufsperre` (#866); alles Entscheidende wird erst **nach** dem Erhalt gelesen. Tests: `GleichzeitigesSpeichernPostgresTests`.
- **Fremde Änderungen:** Wer Ergebnis, Turnierdefinition (Kopf, Runden, Übergänge, Quoten, Vorbelegung) oder Auslosung ändert, prüft unter der Turniersperre **vor dem ersten Schreibschritt** den letzten Stand, sonst `KonfliktException` (Ergebnis: `Spielstand`; sonst `GeaendertAm`, siehe `Turnierdefinition`, `Auslosungsstand`). Bewusst kein `xmin`: Er sähe Teiländerungen und Folgespiele nicht. Verfolgt wird nur, was die Seite anzeigt (Listen unverfolgt), `…AuffrischenAsync` erst beim Anzeigen. Ungeprüft: Stammdaten, Regelwerke, Ranglisten, Mengen-Zurücksetzen, Turnier löschen. Tests: `…KonfliktPostgresTests`.

## Sichtbarkeit und zweites Netz unter den Diensten (#659)

- Fremde Turniere filtert der DbContext (`SichtbarkeitEinrichten`). Entitäten mit `TurnierInstanzId` bekommen den Filter von selbst; was nur an einem Elternsatz hängt, darf nur über diesen gelesen werden. `IgnoreQueryFilters` nur für Vorlagen. Tests: `SichtbarkeitTests`.
- `Turniersperre`: Jeder geänderte Datensatz muss über alle Fremdschlüssel (`Turnierzugehoerigkeit`, alter und neuer Wert) zu einem Turnier mit dem nötigen Recht führen. Ein Entitätstyp ohne Weg zum Turnier ist gesperrt; ein neuer Fremdschlüssel **auf** einen Turnier-Datensatz braucht eine Zeile in `Turnierzugehoerigkeit.Abfrage`. `ExecuteDelete`/`-Update`/`-Sql` nur über `InTransaktionSpeichernUndLoeschenAsync` mit der Turnier-Id **aus der Datenbank**, nie aus der Oberfläche. Tests: `TurniersperrePostgresTests`, `TurnierzugehoerigkeitTests`.

## Angelegt und geändert (#660)

`Persistenz/Protokollstempel` (Interceptor, nach der Turniersperre) stempelt jede `ProtokollierteEntitaet` beim `SaveChanges`; Dienste setzen die Felder nie. Ein neuer Teil eines Hauptdatensatzes gehört in `Hauptdatensaetze`, sonst ändert er ihn nicht. Der Seed läuft mit `OhneBenutzer`. Tests: `ProtokollstempelTests`.
