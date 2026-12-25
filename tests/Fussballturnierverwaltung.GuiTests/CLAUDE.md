# CLAUDE.md — GUI-Tests

Gilt zusätzlich zur Root-`CLAUDE.md` bei Arbeit an diesem Projekt.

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
