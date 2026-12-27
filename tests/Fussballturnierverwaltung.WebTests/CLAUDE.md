# CLAUDE.md — Web-Tests

Gilt zusätzlich zur Root-`CLAUDE.md` bei Arbeit an diesem Projekt (Playwright für .NET, #796, #611). Was die Web-Oberfläche
selbst betrifft: `src/Fussballturnierverwaltung.Web/CLAUDE.md`. Arbeitsteilung (E3): Logik prüfen Unit- und ViewModel-Tests,
Playwright prüft Verdrahtung und wichtige Abläufe; welches FlaUI-Szenario wo wiederkehrt, steht in `ZUORDNUNG.md`.

## Aufbau

- **`WebServer`** (Assembly-Fixture): startet die gebaute `Web.dll` als **echten Prozess** (`dotnet <dll>`, Arbeitsordner
  Temp), also mit den Startprüfungen, Migration und Seed (~9 s) aus #795. Freier Port auf `127.0.0.1` (der Server erlaubt nur
  localhost), eigene Datenbank `turnierverwaltung_webtest_<Zeit>_<Kürzel>` je Lauf (`TestDatenbank` aus
  `Fussballturnierverwaltung.Testdaten`, wird am Ende gelöscht), `ASPNETCORE_ENVIRONMENT=Development` (nur dann liest der
  Server im Build-Ausgabeordner das Static-Web-Assets-Manifest, sonst fehlen `blazor.web.js` und MudBlazor), `Zufall__Seed=4711`.
- **`ChromiumBrowser`** (Assembly-Fixture): ein headless Chromium je Lauf. Immer headless: in verdeckten Fenstern drosselt der
  Browser Timer (Messfallstrick aus #789).
- **`BrowserSitzung`** (Komposition, keine Basisklasse): je Test ein eigener Kontext (`de-DE`, `Europe/Berlin`, 1280×800),
  öffnet die Startseite und wartet auf `Hauptfenster`. Die Testklasse implementiert `IAsyncLifetime` und gibt die Sitzung frei.
  Zwei Sitzungen in einem Test: `OeffnenAsync(…, kennung: "b")`.
- Nie zwei Läufe gleichzeitig: `WebServer` löscht beim Start `TestResults/webtest` (Belege und Messberichte).
- Tests laufen nacheinander (`parallelizeTestCollections: false`): alle teilen Server und Datenbank. Daten je Test mit
  eindeutigem Namen anlegen (`Guid`-Kürzel); der Seed bleibt, Anzahlen relativ zum Wert davor prüfen.

## Lokal ausführen

```powershell
dotnet build tests/Fussballturnierverwaltung.WebTests
pwsh tests/Fussballturnierverwaltung.WebTests/bin/Debug/net10.0/playwright.ps1 install chromium   # einmalig
dotnet test --project tests/Fussballturnierverwaltung.WebTests
```

Gebaut wird die Web-Anwendung über den Projektverweis mit (`ReferenceOutputAssembly=false`: die Testassembly lädt die
ASP.NET-Abhängigkeiten nicht). **Der Vorschau-Server (`.claude/launch.json`, Port 5099) sperrt `src/…Web/bin`: vor dem Bauen
stoppen.** PostgreSQL wie bei den GUI-Tests (`build/PostgreSQL-Einrichten.ps1`, Kennwort aus `pgpass.conf`).

Umgebungsvariablen: `TURNIERVERWALTUNG_WEBTEST_VERBINDUNG` (Standard `Host=localhost;Port=5432;Username=turnierverwaltung`; in
CI mit Kennwort des Wegwerf-Containers), `TURNIERVERWALTUNG_WEBTEST_APP` (Pfad zu einer anderen `Web.dll`, z. B. veröffentlicht).

## Belege

Bei einem **fehlgeschlagenen** Test liegen unter `TestResults/webtest/<Test>/` `trace.zip` (lesen mit
`pwsh bin/Debug/net10.0/playwright.ps1 show-trace trace.zip`) und `seite.png`; `TestResults/webtest/server/` hat die
Konsolenausgabe (`konsole.log`) und den Datenordner des Servers mit Log. Ein grüner Test hinterlässt nichts außer `server/`.
Der Workflow `web-tests.yml` lädt den Ordner nur bei einem roten Lauf hoch (Artefakt `web-tests-belege`).

## Regeln für Tests

- Bedienelemente zuerst über Rolle und sichtbare Beschriftung suchen (`GetByRole`, `GetByLabel`); `GetByTestId`
  (`data-testid` = AutomationId-Name, `View.Element`) nur für Elemente ohne eindeutige Rolle.
- Warten **nur** über `Expect(...)` (automatische Wiederholung), nie `WaitForTimeoutAsync`/`Task.Delay`. Einzige Ausnahme:
  `LangsameVerbindung.AbwartenAsync` wartet auf Ruhe auf der Leitung, wenn eine späte Antwort etwas zerstören könnte, das
  `Expect` vorher schon erfüllt sieht (#829).
- „Hat sich geändert“ (`Not.ToHaveTextAsync(vorher)`): den alten Stand mit `TextContentAsync` lesen, nicht `InnerTextAsync`.
  `innerText` wendet `text-transform` an, `ToHaveText` vergleicht `textContent`: Bei CSS-Großbuchstaben ist die Prüfung sofort
  erfüllt und wartet nie (#828).
- Wackelt ein Test nur in CI, die Antworten mit `LangsameVerbindung` verzögern (`vorbereitung` von `BrowserSitzung.OeffnenAsync`).
- Nach einer Änderung an einem **bestehenden** Eintrag mit `SpeichernAsync()` speichern (`Befehlsleiste`): Liste und
  gesperrter Knopf zeigen „fertig“, bevor die Datenbank geschrieben ist (#799, mit Tabellensperre belegt).
- `beforeunload` zeigt Chromium nur nach einer Nutzeraktion auf der Seite; den Dialog über `page.Dialog` mit
  `DialogType.BeforeUnload` abfangen und ausdrücklich `DismissAsync`/`AcceptAsync` aufrufen.
- Die Sitzungsnummer steht in `.menue-sitzung` („Sitzung <Kennung>“, kurze Hex-Zeichenfolge): der direkteste Nachweis getrennter Sitzungen.
- Zeitbudget je Szenario 30 s (wie bei den GUI-Tests).
- Lange Teamlisten der Auslosung bauen nur die sichtbaren Zeilen: erst über das Filterfeld eingrenzen, Anzahlen über
  `aria-rowcount` lesen (`AuslosungMessungTests`). Die Champions-League-Vorlage des Seeds ist mit dem Test-Seed und der
  UEFA-Rangliste nicht auslosbar („Keine gültige Topf-Zuordnung“); Ligaphasen-Szenarien nehmen die Conference League.
- Messungen (`WEBTESTS_MESSUNG=1`, Release): `MannschaftenMessungTests`, `AuslosungMessungTests`, `TurnierbaumMessungTests` (#804), `ZiehungMessungTests` (#802:
  Ziehung bei 1920×1080, prüft zusätzlich, ob das Vollbild ohne Rollen auskommt, und legt Bildschirmfotos ab), `StatistikMessungTests` (#806).
- Ziele in einem SVG liegen übereinander: per Koordinate klicken und mit `elementFromPoint` bestimmen, was oben liegt (`StatistikSeite`).

**Anmeldung (#658):** Alle Sitzungen teilen die eine gemerkte Administrator-Anmeldung. Wer im Test als Administrator
„Abmelden“ drückt, beendet sie für alle: danach `browser.AdministratorVergessen()`.
