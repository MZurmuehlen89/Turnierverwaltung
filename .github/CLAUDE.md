# CLAUDE.md — .github

Gilt zusätzlich zur Root-`CLAUDE.md` bei Arbeit an Workflows und CI.

## CI (GitHub Actions, #525)

| Workflow | Runner | Trigger | Runs |
|---|---|---|---|
| `.github/workflows/unit-tests.yml` | `ubuntu-latest`; job `eigener-server`: `windows-2025` | push to `main`/`ci/**`, pull request, manual; not for changes only to `*.md`/`docs/` | `Fussballturnierverwaltung.Tests` (incl. architecture tests); the Windows job runs only the namespace `Datenbankserver` (#52) against the runner's `initdb`/`pg_ctl` (`$env:PGBIN`) and uploads nothing |
| `.github/workflows/web-tests.yml` | `ubuntu-latest` + `postgres:17` | same as the unit tests | `Fussballturnierverwaltung.WebTests` (Playwright, real Web server process, headless Chromium, #796); evidence (trace, screenshot, server log) as artifact `web-tests-belege` **only on failure** |
| `.github/workflows/gui-tests.yml` | `windows-2025` | same as the unit tests; manual with a filter (`gh workflow run gui-tests.yml --ref <branch>`) | `GuiTest.Framework.Tests` + GUI tests via `build/GuiTests-Ausfuehren.ps1` against the runner's PostgreSQL |
| `.github/workflows/mutation-tests.yml` | `ubuntu-latest` | manual only | Stryker run in 8 jobs or targeted (see above) |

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

- **Fixed part per GUI job (#781, measured):** checkout 5–7 s, PostgreSQL 4–22 s, resolution 4–11 s, `dotnet restore` of
  the WinUi variant 46–59 s, build 43–87 s (csc ~30 s, XAML compiler ~20 s), test project 9–13 s. The GUI job has **no
  `setup-dotnet`** (the image brings SDK 8–11; `dotnet` picks 11.0.100 with and without it; saved 24–36 s) and **no
  NuGet cache** (restoring ~1 GB took 28–37 s and saved 38 s of restore: net ≤ 10 s, not worth it). Do not re-add
  either without a new measurement; `-bl` and `-clp:PerformanceSummary` on the `dotnet build` in
  `GuiTests-Ausfuehren.ps1` show where build time goes. Build once and distribute as an artifact: option after #609.

### No self-hosted runner (#609 dropped in #636)

**Do not register a self-hosted runner for this public repo:** a pull request from a fork can change a workflow to
`runs-on: self-hosted` and run its own code on that machine. History and the scripts `build/GuiRunner-VM*`: #609.
