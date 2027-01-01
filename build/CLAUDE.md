# CLAUDE.md — build

Gilt zusätzlich zur Root-`CLAUDE.md` bei Arbeit an `build/`, `Directory.Build.props`, `.globalconfig`, `.editorconfig`.

## Static Analysis

`SonarAnalyzer.CSharp` and `Roslynator.Analyzers` run on every build of the projects under `src/` and `tests/`
(#498) — never as errors, the build does not fail on findings. Exception: the build of the GUI test variant
(`build/GuiTests-Ausfuehren.ps1`) runs with `-p:AnalyseAktiv=false` (#732, saves build time per CI job); the findings of
changed files are read before the review: `pwsh build/Analyse-Auswerten.ps1 -Seit main` (skill `issue-abschluss`).

| File | Purpose |
|---|---|
| `Directory.Build.props` | adds both packages, writes one SARIF file per project to `analyse/` (git-ignored) |
| `.globalconfig` | severities: which rules are on, off or downgraded to `suggestion`, each with its reason |
| `build/SonarLint.xml` | Sonar thresholds (rule parameters cannot be set in `.globalconfig`) and the exclusion of EF migrations |
| `.editorconfig` (last section) | path-specific deviations for `tests/`, the migrations and the seed data files (`Seed/Daten`: S138/S107/S3776 off, #515) |

**Warnings are the Clean Code thresholds (root `CLAUDE.md`)**: S3776 (cognitive complexity > 15), S138 (method > 40 lines),
S107 (more than 5 parameters). When an issue touches a flagged method, consider the split as described under
Clean Code — the warning is a prompt, not a mandate. Everything else that stays on is either a likely bug or
cheap to fix; fix new findings instead of suppressing them. A deliberate exception gets a scoped
`#pragma warning disable/restore` with the reason on the same line (example: S2234 where home and away are
swapped on purpose for the second leg).

**Evaluation**: after a build, `pwsh build/Analyse-Auswerten.ps1` counts warnings per rule; `-MitHinweisen`
includes `suggestion` findings, `-Regel S3776,S138` lists the locations.

**Pitfalls** (the first four are handled in the config, keep them in mind when changing it):
- The analyzer `PackageReference`s must not depend on `AnalyseAktiv` (#745): a build with `-p:AnalyseAktiv=false` and
  no own `--artifacts-path` would restore `obj/project.assets.json` without them, and every later `--no-restore` build
  (commit hook) would analyse silently without Sonar/Roslynator. `AnalyseAktiv=false` removes them only before the
  compiler; a stale restore state fails the build with `ANALYSE745` (fix: `dotnet restore`), and
  `Analyse-Auswerten.ps1` exits with 1 when a SARIF file lacks either rule group.
- Sonar ignores `generated_code = true` from `.editorconfig` — exclusions go into `sonar.exclusions` in `build/SonarLint.xml`.
- The WinUi XAML pre-compile pass (`XamlPreCompile`) runs the compiler without analyzers but with the same
  `ErrorLog`; `Directory.Build.props` blanks the `ErrorLog` around that target, otherwise an incremental build
  overwrites the WinUi SARIF file with an empty analysis.
- The SDK collects `.globalconfig` from **every** parent folder (`root = true` only stops `.editorconfig`), and the
  compiler drops keys set twice (`MultipleGlobalAnalyzerKeys`). `Directory.Build.props` therefore turns the search off
  and includes only its own file, so worktrees under `.claude/worktrees/` report the same findings (#600).
- Findings without a location (`MultipleGlobalAnalyzerKeys`, `AD0001`) usually mean the analysis is incomplete;
  `Analyse-Auswerten.ps1` lists them even with `-Seit`. S138 only accepts thresholds ≥ 2, below that it crashes (`AD0001`).

## Installer (#52)

`Installer-Bauen.ps1` baut das Paket und übersetzt `Installer.iss` (Ergebnis in `artifacts/installer/ausgabe/`, dazu `Sandbox*.wsb` für den Test auf frischem Windows; braucht Inno
Setup 6 und die installierte Visual C++ Redistributable, deren DLLs es aus System32 mitnimmt). Nur lokal: Der Installer enthält die privaten Bilder
und darf in kein Release oder Actions-Artefakt. Die PostgreSQL-Version samt Prüfsumme steht im Skript, die Hauptversion
bleibt 18. Die App findet ihre Teile an festen Plätzen neben der exe: `web\`, `pgsql\bin`, `Anleitung.html` (aus
`docs/einrichtung.md`); `AppMutex` in der `.iss` und der Mutex in `App.xaml.cs` tragen denselben Namen.
