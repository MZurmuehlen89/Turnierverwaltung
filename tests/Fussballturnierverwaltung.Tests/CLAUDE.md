# CLAUDE.md — Tests

## Testing

- No mocking framework; generators and validators are instantiated directly. Integration tests use EF Core InMemory.
- What only PostgreSQL shows (collation, umlaut search, connection errors) goes to `Persistenz/`, one database per class
  (`PostgresDatenbank`, `Testdatenbanken` #49/#787): CI uses a service container (`TURNIERVERWALTUNG_TEST_POSTGRES` set =
  must run), locally the one from `build/PostgreSQL-Einrichten.ps1`, otherwise skipped. Own database server (#52):
  `src/Fussballturnierverwaltung.Infrastructure/Datenbankserver.md`.
- **Runner:** xunit.v3 on Microsoft Testing Platform v2 (`global.json`, #497; every test project must use MTP). Project via
  `--project`, filters `--filter-class`/`--filter-method`, coverage `--coverage --coverage-output-format cobertura`
  (no coverlet). Results in `TestResults\`.

**ViewModel tests (#610):** `Praesentation/` tests ViewModels, `NavigationService` and helpers without UI. "Later" code goes through `OberflaechenTakt`; collect it with `SammelKontext`, never call `OberflaechenTakt.Hinterlegen` (static, classes run in parallel). Dialogs are hand-written fakes of `IDialogService`.

**ViewModel environment (#782):** `Praesentation/ViewModelUmgebung` builds the app's object graph on EF InMemory with `DialogAttrappe` and `TestZufall.Folge()`; `Erzeugen<T>()` returns a ViewModel, `Vorbereiten(ctx => …)` seeds in its own scope. Each test builds its own small data. **A GUI test is cut or dropped only if** its ViewModel part is a ViewModel test here **and** the same binding/dialog/jump is covered by a remaining scenario (`grep` the page-object method); otherwise shorten it and give the reason in the closing comment. What only PostgreSQL shows stays in the GUI round trip.

**bUnit tests (`Web/`, #823):** never fire an event from the test thread on an element found before (a re-render in between throws `UnknownEventHandlerIdException` under load): use `AusloesenAsync(…)` or search and fire in one `InvokeAsync`, never inside `WaitForAssertion`. Assertions on async ViewModel work wait; on JS calls use `AbwartenAsync`.

**Spielplan-Dienste:** Dienste über `Spielplan/SpielplanDienste`, Turniere über `Spielplan/SpielplanTestdaten`.

**Zufall (#755):** `TestZufall.Folge()`, nie `new Zufallsquelle()` (Ausnahme `ZufallsquelleTests`). Breite Zufallssuche gehört in ein `Explicit`-Messwerkzeug.

**Architecture tests** (`Architektur/`, #540): `SchichtabhaengigkeitenTests` (dependency direction), `KonventionenTests` (placement and naming). A new rule goes through `Schichten.SollteErfuelltSein()` (fails on an empty selection) and uses `Genau()`/`Darunter()`, not `ResideInNamespace`; add it only when the codebase already follows it, name exceptions in the test. Red means: fix the code, not the rule.

## Weitere Themen (vor Arbeit daran lesen)

- `Mutationstests.md`: Stryker – wann ein Lauf fällig ist (**„When to run“**), Aufrufe, Auswertung, Fallstricke.
- `Realismustests.md`: Verteilungstests der Simulation, Rauschzuschlag. **Nach einer Simulationsänderung nie Bänder oder Seed von Hand verschieben**, sondern die Messreihe laufen lassen (Skill `realismus-messreihe`); eine verfehlte Kennzahl bekommt `Skip` mit Messwert und Issue.
- GUI-Tests: `tests/Fussballturnierverwaltung.GuiTests/CLAUDE.md`. CI: `.github/CLAUDE.md`.
