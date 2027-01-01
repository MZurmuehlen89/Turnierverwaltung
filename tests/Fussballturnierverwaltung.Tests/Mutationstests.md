# Mutationstests (Stryker)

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
- **When to run** (reduced 28.12.2026, cost/benefit in #541): only (a) a **targeted** run (`-Mutieren`) on files with
  new or substantially changed logic, not for renames, moves, texts or small edits; (b) the **full** run before a larger
  refactoring inside the scope and after a Stryker update. No run at the end of a phase, no routine `-Seit` per issue
  (changed test files blow it up, #805). Raising the score is not a goal of its own.
- **Local**: `pwsh build/Mutation-Ausfuehren.ps1` (`-Seit`, `-Mutieren "<glob>"` keeps the config's exclusions, several
  globs only from within PowerShell). A span narrows a glob:
  `"**/X.cs{5914..5981}"` = **character positions** as checked out (CRLF locally, LF on GitHub, #755), not lines. Fixed cost ~11 min/job. Report: `artifacts/stryker/<timestamp>/reports/`.
- Limit: a condition with a pattern variable (`x is { } wert && …`) gives CS0165; Stryker then drops *all* mutants of
  that method ("Safe Mode", CompileError); accepted.
- `Timeout` counts as detected (endless loop).
- `ignore-methods` (`stryker-config.json`) skips log calls and exception constructors; other texts stay in.
- Baseline (25.12.2026, GitHub run 51784881219, Stryker 5.2.0): score 92.33 %.
- **Verify results — the MTP runner is still "preview"**. Stryker issue #3871: a test that exceeds the timeout during
  per-test coverage capture is marked `Dubious` and attached to almost every mutant; a surviving mutant then runs into
  the timeout (or stays `Pending`) and is not reported as survived. Signs: 0 Survived, many Timeouts, `Dubious` in the log.
- Countermeasures: `additional-timeout` 120 s in `stryker-config.json`, and tests skip themselves via
  `Mutationslauf.Aktiv` (the script sets `TURNIERVERWALTUNG_MUTATIONSLAUF=1`; `[Fact(Skip = …, SkipWhen =
  nameof(Mutationslauf.Aktiv), SkipType = typeof(Mutationslauf))]`): tests too slow under instrumentation, all of
  `SimulationsRealismusTests`, and **every `Explicit` test** (`Skip = Mutationslauf.MESSWERKZEUG`, enforced by
  `MutationslaufTests`) — Stryker runs them during coverage capture, which made runs worthless (#753). Clock asserts
  skip too, not the test (`ManuelleZiehungTests.DauerPruefen`): kills differed by machine.
