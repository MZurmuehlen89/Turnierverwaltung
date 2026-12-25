# CLAUDE.md — Tests

Gilt zusätzlich zur Root-`CLAUDE.md` bei Arbeit an diesem Projekt.

## Testing

No mocking framework is used — generators and validators are instantiated directly. Integration tests use the EF Core InMemory provider. What only a real
PostgreSQL shows (German collation, umlaut search, connection errors) is tested in `Persistenz/` against a database of
its own per class (`PostgresDatenbank`, #49): in CI a `postgres:17` service container (`TURNIERVERWALTUNG_TEST_POSTGRES`
set = the tests must run), locally the PostgreSQL set up by `build/PostgreSQL-Einrichten.ps1`; without one they are skipped. Own databases: `Testdatenbanken` (#787).

**Own database server (#52):** `Datenbankserver/EigenerServerTests` run real `initdb`/`pg_ctl` in a temp folder
(`Serverumgebung`): Windows only, programs from `Datenbankserver__Programmordner` (set = they must run, CI job
`eigener-server`) or the local PostgreSQL installation. An aborted app is simulated with `Dispose` on the instance.
`initdb` takes ~15 s, so new cases use the class fixture `EingerichteterServer`. Assertions never print a password or a
connection string (public CI log): compare with `(a == b).Should().BeTrue()`.

**Runner:** xunit.v3 on the Microsoft Testing Platform (MTP v2), fixed repo-wide in `global.json` (#497). Every test project in this repo must use MTP too — `dotnet test` cannot mix runners. MTP syntax differs from VSTest: the project is passed with `--project`, filters use `--filter-class`/`--filter-method` (xunit options) instead of `--filter`, coverage is `--coverage --coverage-output-format cobertura` (`Microsoft.Testing.Extensions.CodeCoverage`; coverlet does not run under MTP). Results land in `TestResults\` of the current directory (git-ignored).

**ViewModel tests (#610):** `Praesentation/` tests ViewModels, `NavigationService` and helpers without a UI. Code that must run "later" goes through `OberflaechenTakt`; tests collect it with `SammelKontext` (own `SynchronizationContext`, restored on dispose) and never call `OberflaechenTakt.Hinterlegen` (static, test classes run in parallel). Dialogs are hand-written fakes of `IDialogService`.

**ViewModel environment (#782):** `Praesentation/ViewModelUmgebung` builds the app's object graph (`AddRepositories`, `AddFachdienste`, `AddPraesentation`, same registrations as the app) on EF InMemory with `DialogAttrappe` (fixed answers, records questions) and `TestZufall.Folge()`; `Erzeugen<T>()` returns a ViewModel from one scope per environment, `Vorbereiten(ctx => …)` seeds data in its own scope so the ViewModel has to load it. Each test builds its small data itself, no seed. `ViewModelUmgebungTests` resolves every ViewModel registered in `AddPraesentation` (DI smoke test). **A GUI test is cut or dropped only if** its ViewModel part is a ViewModel test here **and** the same binding/dialog/jump is covered by a remaining scenario (check: `grep` the page-object method in the other scenarios); otherwise it is shortened and the reason goes into the closing comment. What only PostgreSQL shows (save + reload, cascades, sorting) stays in the GUI round trip.

**bUnit tests (`Web/`, #823):** never fire an event from the test thread on an element found before (a re-render in
between throws `UnknownEventHandlerIdException` under load): use `AusloesenAsync(selector | Func<IElement>, e => …)` or
search and fire in one `InvokeAsync`, never inside `WaitForAssertion`. Assertions on async ViewModel work wait;
on JS calls with `AbwartenAsync` (`WaitForAssertion` checks before `OnAfterRender`).

Die Tests der Spielplan-Dienste bauen ihre Dienste über `Spielplan/SpielplanDienste` (ein Objektgraph wie in der App) und ihre Turniere über `Spielplan/SpielplanTestdaten` auf.

**Zufall (#755):** Tests ziehen über `TestZufall.Folge()` (feste Seed-Folge: jeder Vorgang anders, jeder Lauf gleich),
nie `new Zufallsquelle()` (Ausnahme `ZufallsquelleTests`): ungesäter Zufall machte Ausgang und Stryker-Abdeckung vom
Lauf abhängig. Breite Zufallssuche gehört in ein `Explicit`-Messwerkzeug, nicht in Unit-Tests.

**Architecture tests** (`Architektur/`, #540, NetArchTest.eNhancedEdition): `SchichtabhaengigkeitenTests` enforce the
dependency direction of the root `CLAUDE.md` (Domain without other layers, EF Core or `Microsoft.Extensions`;
Application without Infrastructure and EF Core; Praesentation (#610) without Infrastructure, `Microsoft.UI`/`Windows`/WinRT and with `net10.0` and only Domain/Application as project references; nothing on Praesentation or WinUi; WinUi itself the test project cannot load).
`KonventionenTests` enforce placement and naming: repository interfaces in Application, classes in
`Infrastructure.Repositories`; EF configurations end on `Konfiguration` under `Persistenz.Konfigurationen`; entities
(`BasisEntitaet`) under `Domain.Entitaeten`, Domain enums in `Domain.Enums`; `…Validator` in `Application.Validierung`;
interfaces start with `I`. A new rule goes through `Schichten.SollteErfuelltSein()` (fails on an empty selection, so a
rename cannot silently disable it) and uses `Genau()`/`Darunter()` for namespaces — `ResideInNamespace` leaves open
whether sub-namespaces count. A rule is only added when the codebase already follows it throughout; exceptions are
named in the test, not defined away. A red test means: fix the code, not the rule — unless the rule itself changes.

**Mutation testing** (#541, Stryker.NET 5 as local tool in `.config/dotnet-tools.json`, `--test-runner mtp`).
Scope in `stryker-config.json` next to this file: Auslosungen, Spielplan, Tabelle, Simulation in Application, without
`*Service` classes.
- **Full run on GitHub** (#753): `gh workflow run mutation-tests.yml --ref main`, manual, no threshold, ~2.5 h, 8 jobs
  (split, weights and summary: `build/Mutation-Aufteilen.ps1`/`-Zusammenfassen.ps1`, workflow comments). Artifacts
  `mutation-teil-<n>`. 5 GB heap cap: some `Timeout`s become `Killed`.
- **False kills (#755)**: the test host is reused across mutants. If a new host initializes a `static readonly` field
  (Regex, array) under a mutant, it stays active until the next restart: mutants tested there meanwhile are
  `Killed` (test state `error`). Recheck with a targeted run.
- **Targeted run** (#758): `gh workflow run mutation-tests.yml --ref <branch> -f mutieren="**/Tabelle/X.cs"`: 1 job, ~15 min, for test gaps.
- **When to run**: `-Seit origin/main` locally for every issue that changes files in the scope; the full run at the
  end of every phase, after Stryker/test framework/runtime/config updates, larger refactorings, before test-gap work.
- **Local**: `pwsh build/Mutation-Ausfuehren.ps1` (`-Seit`, `-Mutieren "<glob>"` keeps the config's exclusions, several
  globs only from within PowerShell). A span narrows a glob:
  `"**/X.cs{5914..5981}"` = **character positions** as checked out (CRLF locally, LF on GitHub, #755), not lines. Fixed cost ~11 min/job. Report: `artifacts/stryker/<timestamp>/reports/`.
- Limit: a condition with a pattern variable (`x is { } wert && …`) gives CS0165; Stryker then drops *all* mutants of
  that method ("Safe Mode", CompileError); accepted.
- `Timeout` counts as detected (endless loop).
- `ignore-methods` (`stryker-config.json`) skips log calls and exception constructors; other texts stay in.
- Baseline (02.12.2026, GitHub run 46960479470, Stryker 5.2.0): score 86.15 %.
- **Verify results — the MTP runner is still "preview"**. Stryker issue #3871: a test that exceeds the timeout during
  per-test coverage capture is marked `Dubious` and attached to almost every mutant; a surviving mutant then runs into
  the timeout (or stays `Pending`) and is not reported as survived. Signs: 0 Survived, many Timeouts, `Dubious` in the log.
- Countermeasures: `additional-timeout` 120 s in `stryker-config.json`, and tests skip themselves via
  `Mutationslauf.Aktiv` (the script sets `TURNIERVERWALTUNG_MUTATIONSLAUF=1`; `[Fact(Skip = …, SkipWhen =
  nameof(Mutationslauf.Aktiv), SkipType = typeof(Mutationslauf))]`): tests too slow under instrumentation, all of
  `SimulationsRealismusTests`, and **every `Explicit` test** (`Skip = Mutationslauf.MESSWERKZEUG`, enforced by
  `MutationslaufTests`) — Stryker runs them during coverage capture, which made runs worthless (#753). Clock asserts
  skip too, not the test (`ManuelleZiehungTests.DauerPruefen`): kills differed by machine.

**Realism tests** (#678, `Simulation/SimulationsRealismusTests`, helpers in `Simulation/Realismus/`): distribution tests
of the detailed simulation against real target values (result distribution, Dixon-Coles, goal minutes, protecting a
lead, draw rate per favourite class, red cards). One shared Monte-Carlo sample per class fixture (100 Bundesliga
seasons, seed 678, ~3 s); targets and their sources are in the class comment and in `tools/Realismus-Zielwerte/`. They
are not meant to kill mutants. **Noise margin (#683):** every band lives once in the catalog `Realismus/Realismuskennzahlen`
(name, band, target text, measurement); a test estimates the Monte-Carlo noise of each metric from its own sample
(`Rauschschaetzung`, jackknife leaving out one of the 100 seasons at a time) and turns red only when the metric exceeds the band by more than 2 standard
errors (`Bandpruefung`). Exception: the draw rate per favourite class is a maximum over classes, which the jackknife
cannot estimate (it overstated the noise by 1.7×); it is checked against its band without margin (`MitRauschzuschlag: false`).
**Block choice per metric (#685):** a metric that measures only half B (`Realismuskennzahl.NurHaelfteB`) leaves out only
the 50 blocks of half B (k = 50), because a block of half A leaves θᵢ unchanged; all others use all 100 blocks.
The jackknife runs only for a metric outside its band; the report line shows
value ± SE where one was estimated.
**Measurement series** (`Realismus/RealismusMessreihe`, `Explicit`): call and interpretation are in the skill `realismus-messreihe` (`.claude/skills/`). **Design rules that stay here:** a metric the simulation misses is **not** loosened — its test carries an unconditional `Skip` naming the measured value and the fixing issue; a class built from a noisy per-pairing estimate (half A) must not use it as the prediction as well (group by A, measure in B; draw-rate classes use cross estimation, #679); never move bands or the seed by hand after a simulation change — run the series.

## GUI tests (#494, #521)

Three more projects live under `tests/`:

| Project | Role |
|---|---|
| `GuiTest.Framework` | general FlaUI/UIA3 framework, **English API**, must not reference anything of the Turnierverwaltung (to be extracted as a package, #524) |
| `GuiTest.Framework.Tests` | unit tests of its stateless parts; runs in the normal `dotnet test` |
| `Fussballturnierverwaltung.GuiTests` | page objects (`Seiten/`) and scenarios against the real app, German |

**Running:** `pwsh build/GuiTests-Ausfuehren.ps1` (add `-OhneBau` to skip rebuilding the app, further args go to the
xunit runner, e.g. `-class …`). The script builds an **unpackaged, self-contained test variant** of the app into
`artifacts/guitest` (the MSIX/F5 build cannot be started with environment variables) and starts the tests with
`dotnet run`.

- **Scenario set-up via services (#780):** `app.Aufbau` (`Szenarioaufbau`, GuiTests) builds a scenario's starting state
  without clicks against the run's test database: tournament from template (`TurnierAusVorlage`), from hand
  (`TurnierVonHand`), draw prepared/run (`AuslosungVorbereiten`, `Auslosen`, `VorbelegungAbschliessen`), simulate
  (`RundeSimulieren`); `MiniTurnier.Aufbauen(…, Stand)` and `HandTurnier.*PerDienstAufbauen` compose it. It uses its own
  DI container with `AddFachdienste()` (Application) and the fixed seed 4711, so it yields the same tournament as the
  click path (`TurnierAblaufTests` compares both). Clicks stay where the click path itself is the subject (template,
  tournament from hand, draw creation/execution, simulation: `TurnierAblauf`, `TurnierVonHandAblauf`, `AuslosungsAnzeige`,
  `AuslosungsNebenwege`, `Teilnehmerpool`, `PunktevortragTabelle`, `DfbPokal`, `KlubWm`, `TopfLiga`, `Liga`, `NachSetzliste`,
  `SimulierenVarianten` for the simulation click). **After building, open the tournament via
  `Hauptfenster.TurnierdurchfuehrungOeffnenFuer(name)`** (the page shows the tournament selected in the list, and it waits
  until the tabs have loaded – leaving the page earlier made the app unreachable in CI). The draw page keeps the last
  chosen ranking: prepare K.-o. draws with the same ranking. Logic that the ViewModels hold (draw type, pot filling)
  is rebuilt in `Szenarioaufbau` – when a ViewModel changes there, `TurnierAblaufTests` turns red.
- `Fussballturnierverwaltung.GuiTests` is deliberately **not** run by `dotnet test` or the Test Explorer:
  `IsTestingPlatformApplication=false` (under MTP `IsTestProject=false` alone is not enough), so it runs on xunit's
  in-process runner.
- Each run gets its own PostgreSQL database `turnierverwaltung_guitest_<timestamp>` (assembly fixture `TestDatenbank`, login from
  `build/PostgreSQL-Einrichten.ps1` with the password from pgpass.conf, overridable via `TURNIERVERWALTUNG_GUITEST_VERBINDUNG`;
  the app creates it with migrations and seed on first start, ~9 s, and the fixture drops it at the end), its own
  data path (#518) and the fixed random seed 4711 (#519). The user's database, settings and logs are never touched.
- The app restarts per test class (class fixture `TurnierverwaltungApp`); tests do not run in parallel. A test that
  aborts with half-done state the app asks about later (an unfinished Vorbelegung → „Vorbelegung verwerfen?“ on the
  next save) leaves a modal dialog that breaks every later test of the same class, and UIA invokes past the dialog
  can open a second one, which crashes the app. Scenarios that can leave such state get a class of their own (#531).
- Drag & drop cannot be driven reliably over UIA. Use the app's alternatives with real mouse clicks instead
  (`DoubleClick`/`RightClick` — the Vorbelegung places a team by double-click and removes it via a right-click menu, #531).
- On failure, screenshot and log tail land in `artifacts/guitest/laeufe/<run>/fehlschlaege/`.
- `Wait` retries on `COMException`, `ElementNotAvailableException`, UIA `TimeoutException` (#741) and FlaUI's `Win32Exception` for ERROR_TIMEOUT, recognisable only by `0x800705B4` in its message (#788); triggering actions go through `ElementQueries.TriggerOnce` (never repeated). Failed app start: `app-start-*.png` in `fehlschlaege/`.
- "Page loaded" = page title and `Hauptfenster.Befehlsleiste` ItemStatus `Bereit` stable 300 ms — no `Sleep`. That
  misses the bar rebuild (120 ms): wait for its buttons (#704).
  AutomationId convention: see `src/Fussballturnierverwaltung.WinUi/CLAUDE.md`.

**Where to run** (user decision 27.10.2026): GUI test runs go to **GitHub Actions by default** (see CI below) — they
do not block the user's machine and need no prior announcement. Local runs (`build/GuiTests-Ausfuehren.ps1`) only
when the user asks for one; those take over mouse and keyboard and must be announced first.

**How often to run** (user decision 25.10.2026, adapted 11.11.2026 in #636): every push to `ci/**` or `main` runs
the full GUI suite automatically. A new or changed scenario gets **one targeted run** (`-class`) on top, so it runs
**2×** in total, plus a counter-check (the test fails without the change; targeted run only, #732). A single red run is investigated, not
simply re-run.

## CI (GitHub Actions, #525)

Workflows, Jobs, Wiederholung roter Jobs und Laufzeiten: `.github/CLAUDE.md` (wird beim Anfassen von `.github/` geladen – bei CI-Fragen direkt lesen).
