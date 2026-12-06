# CLAUDE.md — Tests

Gilt zusätzlich zur Root-`CLAUDE.md` bei Arbeit an diesem Projekt.

## Testing

No mocking framework is used — generators and validators are instantiated directly. Integration tests use the EF Core InMemory provider. What only a real
PostgreSQL shows (German collation, umlaut search, connection errors) is tested in `Persistenz/` against a database of
its own per class (`PostgresDatenbank`, #49): in CI a `postgres:17` service container (`TURNIERVERWALTUNG_TEST_POSTGRES`
set = the tests must run), locally the PostgreSQL set up by `build/PostgreSQL-Einrichten.ps1`; without one they are skipped.

**Runner:** xunit.v3 on the Microsoft Testing Platform (MTP v2), fixed repo-wide in `global.json` (#497). Every test project in this repo must use MTP too — `dotnet test` cannot mix runners. MTP syntax differs from VSTest: the project is passed with `--project`, filters use `--filter-class`/`--filter-method` (xunit options) instead of `--filter`, coverage is `--coverage --coverage-output-format cobertura` (`Microsoft.Testing.Extensions.CodeCoverage`; coverlet does not run under MTP). Results land in `TestResults\` of the current directory (git-ignored).

Die Tests der Spielplan-Dienste bauen ihre Dienste über `Spielplan/SpielplanDienste` (ein Objektgraph wie in der App) und ihre Turniere über `Spielplan/SpielplanTestdaten` auf.

**Architecture tests** (`Architektur/`, #540, NetArchTest.eNhancedEdition): `SchichtabhaengigkeitenTests` enforce the
dependency direction of the root `CLAUDE.md` (Domain without other layers, EF Core or `Microsoft.Extensions`;
Application without Infrastructure and EF Core; nothing on WinUi, which the test project cannot load).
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
- **Full run on GitHub** (#753): `gh workflow run mutation-tests.yml --ref main`: manual, no threshold, 8 jobs
  (`build/Mutation-Aufteilen.ps1`, files from the config; count: matrix *and* `TEILE`), balanced by test
  executions per file (`build/mutation-gewichte.json`; unknown files estimated from code lines). Refresh after a full
  run: `gh run download <id> -p 'mutation-teil-*' -D <dir>`, then `-Aktualisieren <dir>`. Job `Zusammenfassung`
  (`build/Mutation-Zusammenfassen.ps1`, also for local reports) writes status/score per area and the warning signs below
  and fails on a missing part or a file mutated twice; an unmatched pattern only shows up under
  „ohne Mutanten“. Reports: artifacts `mutation-teil-<n>`, 30 days. Wall clock ~2.5 h; the job holding only
  `Spielablauf.cs` sets it, so more jobs do not help. The 5 GB heap cap there turns some local `Timeout`s into
  `Killed` (both count as detected). `RuntimeError` („test host crashed“, not scored) happens locally just the same.
  Compared mutant by mutant against a local full run of the same code (#753, K5): same mutants, 99.3 % same status,
  score within 0.2 points; a local full run (9 h) is no longer needed.
- **When to run** (user decision, #753): `-Seit main` locally for every issue that changes files in the scope
  above; the full run on GitHub at the end of every phase, after updates of Stryker, the test framework or the
  runtime, after changes to `stryker-config.json`, after larger refactorings and before targeted work on test gaps.
- **Local** for `-Seit main` and small selections: `pwsh build/Mutation-Ausfuehren.ps1` (`-Mutieren "<glob>"` keeps the
  config's exclusions; several globs only from within PowerShell; `-Ausgabe`, `-Nebenlaeufigkeit <n>`, `-Oeffnen`).
  A glob can be narrowed to a span, `"**/Tabelle/GruppenRechner.cs{5914..5981}"` — **character positions** in the
  file, not lines (line numbers silently select nothing); ~22 min, nearly all build and coverage capture.
  Report: `artifacts/stryker/<timestamp>/reports/mutation-report.html` (+ `.json`). A full run takes hours and loads
  the CPU. Coverage capture of all tests is a fixed cost per run (and per job): ~8 min.
- Limit: conditions with pattern variables (`x is { } wert && …`) cannot be mutated without CS0165 (unassigned
  variable); Stryker then drops *all* mutants of that method ("Safe Mode", status CompileError). Those methods stay
  unchecked — code is not rewritten for this.
- `Timeout` counts as detected (typically an endless loop).
- `ignore-methods` in `stryker-config.json` skips mutants inside log calls (`LogInformation` …, `Vorgang`) and
  exception constructors — noise. Other user-visible texts (event texts, rule names)
  stay in and are judged case by case.
- Baseline (02.12.2026, GitHub run 46960479470, Stryker 5.2.0): score 86.15 %, 409 Survived / 141 NoCoverage /
  26 Timeout / 14 RuntimeError, 0 Dubious — Auslosungen 80.3 %, Spielplan 92.7 %, Tabelle 85.0 %, Simulation 89.9 %.
- **Verify results — the MTP runner is still "preview"**. Stryker issue #3871: a test that exceeds the timeout during
  per-test coverage capture is marked `Dubious` and attached to almost every mutant; a surviving mutant then runs into
  the timeout (or stays `Pending`) and is not reported as survived. Warning signs: 0 Survived, many Timeouts, `Dubious` in the console output. Counter-check one Timeout mutant by hand.
- Countermeasures: `additional-timeout` 120 s in `stryker-config.json`, and tests skip themselves via
  `Mutationslauf.Aktiv` (the script sets `TURNIERVERWALTUNG_MUTATIONSLAUF=1`; `[Fact(Skip = …, SkipWhen =
  nameof(Mutationslauf.Aktiv), SkipType = typeof(Mutationslauf))]`): tests too slow under instrumentation, all of
  `SimulationsRealismusTests`, and **every `Explicit` test** (`Skip = Mutationslauf.MESSWERKZEUG`, enforced by
  `MutationslaufTests`) — Stryker runs them during coverage capture, which made runs worthless (#753). A wall-clock
  assertion (`Stopwatch`) is skipped there too, the rest of the test stays (`ManuelleZiehungTests.DauerPruefen`):
  under instrumentation and parallel load the clock decides, and kills differed between machines. Stryker's own
  `test-case-filter` is not passed on to MTP in 5.0.0.

**Realism tests** (#678, `Simulation/SimulationsRealismusTests`, helpers in `Simulation/Realismus/`): distribution tests
of the detailed simulation against real target values (result distribution, Dixon-Coles, goal minutes, protecting a
lead, draw rate per favourite class, red cards). One shared Monte-Carlo sample per class fixture (100 Bundesliga
seasons, seed 678, ~3 s); targets and their sources are in the class comment and in `tools/Realismus-Zielwerte/`. They
are not meant to kill mutants. **Noise margin (#683):** every band lives once in the catalog `Realismus/Realismuskennzahlen`
(name, band, target text, measurement); a test estimates the Monte-Carlo noise of each metric from its own sample
(`Rauschschaetzung`, jackknife leaving out one of the 100 seasons at a time — with 10 blocks the SE estimate itself
scattered ±24 % and turned a seed red) and turns red only when the metric exceeds the band by more than 2 standard
errors (`Bandpruefung`). Exception: the draw rate per favourite class is a maximum over classes, which the jackknife
cannot estimate (it overstated the noise by 1.7×); it is checked against its band without margin (`MitRauschzuschlag: false`).
**Block choice per metric (#685):** a metric that measures only half B (`Realismuskennzahl.NurHaelfteB`) leaves out only
the 50 blocks of half B (k = 50), because a block of half A leaves θᵢ unchanged; all others use all 100 blocks.
The jackknife runs only for a metric outside its band (for all metrics it would add ~8 s); the report line shows
value ± SE where one was estimated.
Reason: the noise is small (SD over seeds ≈ 0.2 points), a test went red because its mean sat *on* the band edge — more
games or a mean over seeds would only make that deterministic. **Measurement series** (`Realismus/RealismusMessreihe`, `Explicit`): call and interpretation are in the skill `realismus-messreihe` (`.claude/skills/`). **Design rules that stay here:** a metric the simulation misses is **not** loosened — its test carries an unconditional `Skip` naming the measured value and the fixing issue; a class built from a noisy per-pairing estimate (half A) must not use it as the prediction as well (group by A, measure in B; draw-rate classes use cross estimation, #679); never move bands or the seed by hand after a simulation change — run the series.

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
`dotnet run`. The tests take over mouse and keyboard — do not run them while the user is working without asking.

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
- `Wait` retries on `COMException`, `ElementNotAvailableException` and UIA `TimeoutException` (#741); triggering actions go through `ElementQueries.TriggerOnce` (never repeated). Failed app start: `app-start-*.png` in `fehlschlaege/`.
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

| Workflow | Runner | Trigger | Runs |
|---|---|---|---|
| `.github/workflows/unit-tests.yml` | `ubuntu-latest` | push to `main`/`ci/**`, pull request, manual; not for changes only to `*.md`/`docs/` | `Fussballturnierverwaltung.Tests` (incl. architecture tests) |
| `.github/workflows/gui-tests.yml` | `windows-2025` | same as the unit tests; manual with a filter (`gh workflow run gui-tests.yml --ref <branch>`) | `GuiTest.Framework.Tests` + GUI tests via `build/GuiTests-Ausfuehren.ps1` against the runner's PostgreSQL |
| `.github/workflows/mutation-tests.yml` | `ubuntu-latest` | manual only | full Stryker run in 8 jobs (see Mutation testing above) |

- The repo is public, so Actions minutes are free (#636). The unit tests stay on Linux: faster feedback, and it
  catches Windows assumptions (next point).
- Pull requests from forks run with a read-only token and no secrets (the repo has none); every run of an outside
  contributor needs the owner's approval (repo setting, #636).
- Because unit tests run on **Linux**, test code must not assume Windows: no fixed paths like `C:\…` (build them from
  `Path.GetTempPath()`/`Path.Combine`), mind case-sensitive file names, use `/` in MSBuild paths. The job runs with
  `LANG=de_DE.UTF-8` and `TZ=Europe/Berlin` like the development machine.
- Both jobs write TRX (artifact) and a Markdown summary (job summary) via xunit's own reporters
  (`--report-xunit-trx/-markdown` under MTP, `-result-trx/-result-markdown` for the GUI tests' in-process runner).
- Running a GUI scenario in CI: push the work to a branch `ci/<issue>` (unit tests and the full GUI run start there
  automatically, `main` stays untouched until everything is green); a targeted run on top:
  `gh workflow run gui-tests.yml --ref ci/<issue> -f xunit_argumente="-class Fussballturnierverwaltung.GuiTests.<Klasse>"`.
  Follow a run with `gh run watch <id> --exit-status`, download evidence with `gh run download <id> -n gui-tests-belege-<Teil>`.
  `concurrency` groups by ref and event: a new push cancels the previous push run, a manual run cancels only an
  earlier manual run on the same ref — start the second of two manual runs only after the first has finished.
- **Parallel full run (#732):** without a filter the workflow runs the classes in **6 jobs** (matrix `teil`; split by
  the measured seconds in `build/gui-laufzeiten.json`, refresh it with `GuiTests-Aufteilen.ps1 -Aktualisieren`). Job
  `Abgleich` fails when a class ran in no job or in two. A red job is re-run alone; with a manual filter only job 1
  runs. Number of parts: matrix list *and* script default `-Teile 6`.
- GUI job: starts the pre-installed but disabled service `postgresql-x64-17` and runs `build/PostgreSQL-Einrichten.ps1`
  (admin password `root` from the image readme); on failure `artifacts/guitest/laeufe/` is
  uploaded as artifact `gui-tests-belege-<Teil>` (screenshots, log tails, app log). The job logs the screen resolution and
  tries to raise it to 1920×1080.

### No self-hosted runner (#609 dropped in #636)

**Do not register a self-hosted runner for this public repo:** a pull request from a fork can change a workflow to
`runs-on: self-hosted` and run its own code on that machine. History and the scripts `build/GuiRunner-VM*`: #609.
