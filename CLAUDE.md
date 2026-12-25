# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

**Where things go:** this root file holds only what applies in every session across all layers. Feature knowledge goes
into the `CLAUDE.md` next to the core logic (at most one line of core rule plus a pointer here); measurement series stay
in the issue; recurring procedures are skills in `.claude/skills/`. Limits (15 KB per file, hook warning) and the procedure for shortening: skill `claude-md-pflege`. A sub-`CLAUDE.md` is created only for a folder with
≥ ~1 KB of non-obvious rules, not in reserve.

## Database

See `src/Fussballturnierverwaltung.Infrastructure/CLAUDE.md` (connection string, EF-Migrationsbefehle, Seed) — loaded automatically once a file in that project is touched. If you need the migration commands without having touched Infrastructure yet (e.g. right after a Domain entity change), read that file directly.

## Architecture

**Clean Architecture**, **dependency direction:** `Domain ← Application ← Praesentation ← WinUi`/`Web`, `Infrastructure` beside `Praesentation` (WinUi and Web reference both)

Domain has no external dependencies. Two startup projects: `WinUi` (desktop) and `Web` (#611/#794: Blazor Server without prerendering, MudBlazor, runs on its own; one DI scope per browser session, the WinUI singletons become session services — `Web/Sitzung/SitzungsDienste.cs`). Both reference `Infrastructure`, `Praesentation` and all Application-layer services. **Both UIs are maintained in parallel** (#611): every UI change goes into both (comparison: `docs/web-vergleich.md`; web-only features like #613 excepted); a WinUI part split off for size gets its own issue with label `thema: winui-nachzug` and a plan. `Praesentation` (#610, net10.0, no Windows/UI/Infrastructure dependency, enforced by `SchichtabhaengigkeitenTests`) holds the ViewModels, `Navigation`, `Ribbon` and `IDialogService`, so ViewModel logic is unit-testable on Linux; four host ViewModels (Datenbankwartung, Sicherung, Verbindungsformular, Ladeanzeige) stay in WinUi.

Note: Console, WPF, and an Avalonia feasibility spike previously existed alongside WinUi (see Issue #326 for their archived architecture/status before removal). WPF was the original desktop GUI but was retired because native WPF controls (`DataGrid`, `TextBox`, `ComboBox`) bind directly to `SystemColors` keys instead of inheritable styles, making a clean Dark Mode structurally unworkable — this drove the WinUI3 rebuild (#279ff.). Console was the original UI before any graphical one existed. Avalonia was a side-by-side feasibility spike (#278) evaluated against WinUI3 and not pursued further.

## Key Patterns

**Adding a new feature** typically requires touching all four layers:
1. **Domain**: entity in `Entitaeten/`, enum in `Enums/`
2. **Application**: repository interface + service class; validator if user input is involved
3. **Infrastructure**: EF Core configuration in `Persistenz/Konfigurationen/`, repository implementation, migration
4. **Praesentation + WinUi**: ViewModel (Praesentation) + View (WinUi), registered in DI, wired into navigation — see `src/Fussballturnierverwaltung.WinUi/CLAUDE.md` for the exact pattern and its pitfalls

**DI registration** lives in `FachdienstRegistrierung.cs` (Application, `AddFachdienste`), `PraesentationsRegistrierung.cs` (Praesentation, `AddPraesentation` = the ViewModels, #782), `DienstRegistrierung.cs` (WinUi: host ViewModels and UI services; started from `App.HostErstellen`, #512; see `src/Fussballturnierverwaltung.WinUi/CLAUDE.md`) and `InfrastrukturErweiterungen.cs` (Infrastructure; `AddRepositories` is the part without Npgsql). All services are `Scoped` except `EinstellungenService` (reads/writes a JSON file, holds no DbContext) and
`Verbindungseinstellung` (#49: caches the connection string for the whole run; the start window switches it via
`GespeicherteUebernehmen`), which are `Singleton` – both registered in `AddInfrastruktur`. Also `Singleton`, because they live as long as the program
(#52): `IDatenbankEinrichtung`, `IWebServer`, `WebZugang` and WinUi's `BeendenRueckfrage`.

**Data folder**: settings (`einstellungen.json`) and logs (`logs\`) live under `%APPDATA%\Turnierverwaltung`. The environment variable `TURNIERVERWALTUNG_DATENPFAD` redirects that folder (meant for automated GUI tests, #518/#494). Always get these paths from `Datenpfade` (Application/Einstellungen), never build them from `SpecialFolder.ApplicationData` yourself.

## WinUi Patterns

See `src/Fussballturnierverwaltung.WinUi/CLAUDE.md` (ViewModelTemplateSelector/IDialogService/ObservableProperty-Fallstrick/CommandBar/Theme-Fallstricke) — loaded automatically once a file in that project is touched.

## Naming Conventions

All domain types, properties, methods, and enums are in **German**. English is used only where established in German IT/football context (Rating, Repository, Service, DbContext, Seed, Import, Export, ViewModel, View).

| Pattern | Usage |
|---|---|
| `_camelCase` | Private/static fields |
| `camelCase` | Local variables |
| `ALL_UPPER` | Constants |
| `PascalCase` | Everything else (properties, methods, types, public members) |

`_camelCase` for private/static fields is mandatory for source-generated `[ObservableProperty]` fields (CommunityToolkit.Mvvm generates the PascalCase property from the `_camelCase` field name). Binding for new code only — no retroactive rename of existing code (see Issue #143).

## Formatting Conventions

Enforced machine-readably by the repo-root `.editorconfig` (naming rules + indentation/brace/using-directive settings, all at `suggestion` severity — visible as IDE hints, does not fail the build) — follow it. Not covered there:

- **Section-divider comments**: for logically distinct regions inside a larger file, use `// ── Section name ────────────────────────`.
- **XAML**: wrapped attributes align to the column of the first attribute on the opening tag; self-closing tags get a space before `/>`.

Binding for new code only — no big-bang reformat of the existing codebase. When a file is opened for an issue anyway, bring the touched parts in line with these conventions as part of that change (opportunistic cleanup, not a separate pass).

## Clean Code

New code and every refactoring follow this fixed selection from Clean Code Development
(clean-code-developer.de, grade in brackets):

| Principle | What it means here |
|---|---|
| **SRP / SoC** (orange) | One reason to change per class. A ViewModel/service that combines several independent responsibilities gets split (child ViewModels, builders, helper classes). |
| **IOSP + SLA** (red/orange) | A method either coordinates other methods (integration) or contains logic (operation) — not both, and it stays on one level of abstraction. |
| **DRY** (red) | The same logic exists once. |
| **KISS / YAGNI** (red/blue) | No interfaces, base classes or options in reserve — only what the current issue needs. |
| **FCoI** (red) | Composition over inheritance: child ViewModels are composed, no new inheritance hierarchies. |
| **Information Hiding / Tell, don't ask** (yellow/green) | Child ViewModels expose state read-only; the parent calls methods instead of writing into their fields. |
| **Boy Scout Rule** (red) | Touched code is brought in line with these principles as part of the change (same rule as for formatting). |
| **Automated unit tests** (yellow) | Logic that becomes pure/stateless through a split gets tests — as far as the test project can reach it (it references `Praesentation`, not `WinUi`). |

**Thresholds** (project convention, not part of CCD) at which a split must be considered — and the reason stated
if it is not done: method > ~40 lines, class > ~400 lines, more than ~5 constructor dependencies. These are
guidelines, not limits: what decides is whether the class is one coherent responsibility. A class above the
threshold that belongs together stays together; a split that only serves the line count is not made.

**Deliberate deviations:**

- **Comments stay** where they record the *why* that the code cannot show (WinUI pitfalls, issue references such
  as `#406`). Clean Code's "as few comments as possible" applies only to comments that restate the code.
- **Law of Demeter does not apply to XAML binding paths** (`Ziehung.AnimationLaeuft`): pass-through properties on
  the parent ViewModel would recreate exactly the bulk a split removes.
- **No big bang**: existing code is only restructured when an issue opens the file anyway, or through dedicated
  refactoring issues (label `thema: code-qualitaet`).

**Refactoring procedure:** two commits per cut — first move the code unchanged, then clean up inside the new
class — so a behaviour change can be traced to one of the two. No behaviour change in either.

## Static Analysis

`SonarAnalyzer.CSharp` und `Roslynator.Analyzers` laufen bei jedem Build unter `src/` und `tests/` (#498), nie als Fehler. Neue Befunde beheben statt unterdrücken; eine bewusste Ausnahme bekommt ein begrenztes `#pragma warning disable/restore` mit Begründung in derselben Zeile. Die Clean-Code-Schwellen sind S3776 (Komplexität > 15), S138 (Methode > 40 Zeilen), S107 (> 5 Parameter). Auswertung: `pwsh build/Analyse-Auswerten.ps1 -Seit main` (Skill `issue-abschluss`). Konfiguration, Dateien und Fallstricke (`AnalyseAktiv=false`, `.globalconfig`, SARIF, Stryker-Spannen): `build/CLAUDE.md`.

## Model recommendation at every issue start (user rule 18.11.2026, binding)

**Before reading code or editing anything for an issue** — whenever the user names an issue ("#682", "mach #…",
"weiter mit …") — the **first message** states, unasked: (1) the recommended model with a one-line reason, taken from
the issue's `## Grobplan`; (2) the switch instruction. Then wait. Details and the full procedure: skill `issue-start`.
**Effort:** default **Medium**; **High** only for `aufwand: hard` or a red measurement that needs interpreting.

## Working Principles

- **Plan abweichend → stoppen:** Läuft die Umsetzung anders als der Grobplan (neue Erkenntnis, unerwarteter Umfang), nicht weiterbauen, sondern anhalten und den Plan neu fassen.
- **Bugfix = Ursache belegen:** Die Ursache wird vollständig belegt (DB-Werte, Log, Repro-Test), bevor ein Fix entsteht. Keine Kandidaten-Fixes, keine temporären Workarounds.
- **Bugs: erst Erreichbarkeit** (Maus **und** Tastatur) prüfen, beim Anlegen und beim Start – Skill `issue-start`.

## Definition of Done (#665)

Zwei Ebenen: die **Issue-Kriterien** (`## Kriterien` im Issue-Body, K1, K2 …, je Issue-Typ anders, vor dem Code geschrieben – Tabelle im Skill `issue-start`) sagen, ob das Problem gelöst ist; die **allgemeine DoD** (9 Punkte: Kriterien, Build/Tests, Code-Review, GUI-Tests, manuelle Lücken, Code-Qualität, Doku, Folge-Issues, Schlusskommentar) sagt, ob die Arbeit sauber fertig ist – Ablauf und Kommentar-Vorlage im Skill `issue-abschluss`. Geschlossen wird erst, wenn beide Ebenen erfüllt sind.

## Claude Code Hooks (#586)

Hooks in `.claude/settings.json` check every `git commit` (build, migrations, unit tests) and `git push` (clean tree).
**Don't build and test by hand before committing** — the hook does it. Commit and push in separate calls
(a combined call is blocked). The hook reads the command *text*: a script or note that merely contains `git commit`/`git push` is blocked too — put it in a file. A blocked call (exit code 2) returns findings: fix them, don't work around.
Technical details (pre-filter, run times, worktree rules): `.claude/hooks/CLAUDE.md`.

## Dependency Updates (Dependabot, #542)

Minor/patch groups: Claude merges when unit and GUI tests are green; **major updates: the user decides**. Procedure
(including the WinUi-csproj check): skill `dependabot-prs`.

## Important Domain Concepts

**K.-o.-Rundenart (#571):** ask "is this a K.-o. round?" only via `Rundenart.IstKoRunde()` / `IstEndspiel()` / `IstEndspielGeschwister()` in `Domain/Enums/RundenartErweiterungen.cs` (EF queries: the list `KoRundenarten`) – never as a new `is Rundenart.KoRunde or …` list. A deliberately narrower check (only `KoRunde`) gets a comment with the reason. `RundenartErweiterungenTests` fails when a new `Rundenart` is not classified.

**`TurnierRunde.AuswaertstorRegelAktiv`** is a Boolean flag active only when `MitRueckspiel = true`. The away-goals rule is evaluated *before* `EntscheidungsVerfahren` when checking aggregate scores (AD-001).

**`TurnierRunde.RegelwerkId`** stores a per-round Regelwerk. Runden override the tournament-level default Regelwerk set on `TurnierInstanz` (AD-026).

**K.-o.-Runde braucht ein Entscheidungsverfahren (#624):** a K.-o. round needs an *effective* Regelwerk (`runde.Regelwerk ?? TurnierInstanz.StandardRegelwerk`) with at least one Entscheidungsverfahren, checked at **configuration** time (`KoRegelwerk`, `KoRegelwerkPruefung`), not later. Check points and details: `src/Fussballturnierverwaltung.Application/Turniere/CLAUDE.md`.

**`Mannschaft.GesamtRating`** is a computed C# property `(O+M+D)/3m`, not stored in the database (AD-002).

**Simulation (#431, #667–#694, #359, #176, #677, #669, #679):** details, constants and calibration rules live in `src/Fussballturnierverwaltung.Application/Simulation/CLAUDE.md` (Mannschaftsfaktoren #677/#669/#679/#359 und Tabellenbedarf #176 in den Dateien daneben). Cross-cutting hard rules: new factors must compute **bit-identically to before when inactive and draw no extra random number**; changing any constant re-rolls the random streams → run the realism measurement series (skill `realismus-messreihe`); Elo (#359) must not read the Turnierstärke (#679). **Wiederholungsspiel (#547/#691):** part of the `SpielErgebnis`, not a separate game; a Verfahrenskette must not end with `Wiederholungsspiel`. **Punkteübernahme (#355):** `src/Fussballturnierverwaltung.Application/Tabelle/CLAUDE.md`. **Übergangsvorschlag (#167):** `src/Fussballturnierverwaltung.Application/Turniere/CLAUDE.md`.

**`Zufallsquelle`** (Application/Zufall, singleton) is the only source of randomness for draws, fixtures and simulation (#519): get a `Random` per operation via `Erzeugen()`, never use `Random.Shared` or `new Random()` directly (exceptions: `GruppenZiehung`'s deliberately fixed `new Random(0)`; the `Spielablauf` branches a stream for the `Spielkontrolle` off the match's `Random` via `new Random(rng.Next(…))` – derived, reproducible with the seed, #674). The configuration value `Zufall:Seed` (environment variable `Zufall__Seed`) fixes the seed for GUI tests — every operation then starts with the same sequence; the app logs a warning at startup when it is set.

**`TurnierBaumKnoten`** has circular self-references — deleting/saving trees needs a multi-phase save; see `src/Fussballturnierverwaltung.Infrastructure/CLAUDE.md`.

## Testing

See `tests/Fussballturnierverwaltung.Tests/CLAUDE.md` — loaded automatically once a file in that project is touched.

Web UI end-to-end (Playwright, own server process, headless Chromium): `tests/Fussballturnierverwaltung.WebTests/CLAUDE.md` (#796).
