# CLAUDE.md

This root file holds only what applies in every session across all layers; anything else goes next to the code or into a
skill (placement, 15 KB limit, shortening: skill `claude-md-pflege`).

## Architecture

**Clean Architecture**, **dependency direction:** `Domain ← Application ← Praesentation ← WinUi`/`Web`, `Infrastructure` beside `Praesentation` (WinUi and Web reference both). Domain has no external dependencies.

- Two startup projects: `WinUi` (desktop) and `Web` (#611/#794: Blazor Server without prerendering, MudBlazor, runs on its own; one DI scope per browser session, the WinUI singletons become session services — `Web/Sitzung/SitzungsDienste.cs`).
- **Both UIs are maintained in parallel** (#611): every UI change goes into both (comparison: `docs/web-vergleich.md`; web-only features like #613 excepted). A WinUI part split off for size gets its own issue with label `thema: winui-nachzug` and a plan.
- `Praesentation` (#610, no Windows/UI/Infrastructure dependency, enforced by `SchichtabhaengigkeitenTests`) holds the ViewModels, `Navigation`, `Ribbon` and `IDialogService`; four host ViewModels (Datenbankwartung, Sicherung, Verbindungsformular, Ladeanzeige) stay in WinUi.
- Earlier UIs (Console, WPF, Avalonia spike) are removed, reasons: #326.

**New feature** usually touches all layers: entity/enum (Domain) → repository interface + service, validator for user input (Application) → EF configuration, repository, migration (Infrastructure) → ViewModel (Praesentation) + View (both UIs), DI, navigation.

**DI registration:** `FachdienstRegistrierung` (`AddFachdienste`), `PraesentationsRegistrierung` (`AddPraesentation`), `InfrastrukturErweiterungen`, and per host `DienstRegistrierung` (WinUi) / `WebDienste` (Web). Services are `Scoped`; `Singleton` only for what lives as long as the program.

**Anmeldung und Rechte (#658, #659):** every UI registers `IAktuellerBenutzer` – without it no DbContext. Services check the right (`Rechtetabelle`); a new public service method goes into `Dienstaufrufe` (tests). Details: `src/Fussballturnierverwaltung.Web/CLAUDE.md`.

**Fehlertexte (#843 K10):** throw `FachlicheException` for a message the user should read; any other exception text never reaches the screen. ViewModels use `Fehlertext.Fuer` (already logged: `BereitsProtokolliert`), allow-list: `Nutzermeldung`.

**Data folder:** settings and logs live under `%APPDATA%\Turnierverwaltung` (redirect: `TURNIERVERWALTUNG_DATENPFAD`). Always get the paths from `Datenpfade`, never from `SpecialFolder.ApplicationData`.

**Database** (connection string, migration commands, seed): `src/Fussballturnierverwaltung.Infrastructure/CLAUDE.md` – after a Domain entity change read it directly.

## Conventions

- Types, members and enums are **German**; English only where established (Rating, Repository, Service, Seed, ViewModel, View …).
- `_camelCase` private/static fields (required for `[ObservableProperty]`), `camelCase` locals, `ALL_UPPER` constants, `PascalCase` everything else.
- Follow the root `.editorconfig`. Additionally: section dividers `// ── Section name ────`; wrapped XAML attributes align with the first attribute, space before `/>`.
- New code only; touched parts of existing code are brought in line with the change (no big-bang reformat or rename, #143).

## Clean Code

Applies to new code, touched code (Boy Scout Rule) and refactorings:

- **SRP:** one reason to change per class; combined responsibilities get split (child ViewModels, builders, helpers).
- **IOSP + SLA:** a method either coordinates or contains logic, on one level of abstraction.
- **DRY, KISS/YAGNI:** no duplicated logic; no interfaces, base classes or options in reserve.
- **Composition over inheritance:** no new inheritance hierarchies.
- **Tell, don't ask:** child ViewModels expose state read-only; the parent calls methods.
- **Unit tests** for logic that becomes pure through a split, as far as the test project reaches (`Praesentation`, not `WinUi`).

**Thresholds** that require considering a split (or stating why not): method > ~40 lines, class > ~400 lines, > ~5 constructor dependencies. Coherence decides; no split just for the line count.

**Deliberate deviations:** comments that record the *why* stay (WinUI pitfalls, issue references); Law of Demeter does not apply to XAML binding paths; existing code is restructured only when an issue touches it or via `thema: code-qualitaet` issues.

**Refactoring:** two commits per cut – move unchanged, then clean up inside the new class; no behaviour change in either.

**Static analysis** (Sonar, Roslynator) never fails the build: fix new findings instead of suppressing them; a deliberate exception gets a scoped `#pragma warning disable/restore` with the reason on the same line. Details: `build/CLAUDE.md`.

## Issue workflow and working principles

- **Issue start** (user rule 18.11.2026, binding): **before reading code or editing**, state the recommended model with a one-line reason (from the issue's `## Grobplan`), effort and switch instruction, then wait. Skill `issue-start`.
- **Closing** (#665): only when the issue's `## Kriterien` and the general Definition of Done are met. Skill `issue-abschluss`.
- **Plan abweichend → stoppen** und den Plan neu fassen, statt weiterzubauen.
- **Bugfix = Ursache belegen** (DB-Werte, Log, Repro-Test) vor dem Fix; keine Kandidaten-Fixes oder Workarounds.
- **Bugs:** erst die Erreichbarkeit (Maus **und** Tastatur) prüfen. **Nebenfunde:** erst Issue, dann untersuchen (höchstens 10–15 Min.). Beides: Skill `issue-start`.
- **Dependabot:** Claude merges minor/patch when unit and GUI tests are green; **major updates: the user decides**. Skill `dependabot-prs`.

## Hooks (#586)

Hooks check every `git commit` (build, migrations, unit tests) and `git push` (clean tree) – **don't build and test by hand before committing**. Commit and push in separate calls. The hook reads the command *text*, so a script or note merely containing those commands is blocked too (put it in a file). A block returns findings: fix them, don't work around. Details: `.claude/hooks/CLAUDE.md`.

## Domain rules

- **K.-o.-Rundenart (#571):** only via `Rundenart.IstKoRunde()` / `IstEndspiel()` / `IstEndspielGeschwister()` (EF queries: `KoRundenarten`), never a new `is Rundenart.KoRunde or …` list; a deliberately narrower check gets a comment with the reason.
- **K.-o. braucht ein Entscheidungsverfahren (#624)** im *wirksamen* Regelwerk, geprüft bei der Konfiguration: `src/Fussballturnierverwaltung.Application/Turniere/CLAUDE.md`.
- **Regelwerk je Runde** (`TurnierRunde.RegelwerkId`) überschreibt den Standard der `TurnierInstanz` (AD-026).
- **Auswärtstorregel** (`AuswaertstorRegelAktiv`, nur mit `MitRueckspiel`) greift *vor* den Entscheidungsverfahren (AD-001).
- **`Mannschaft.GesamtRating`** = `(O+M+D)/3`, berechnet, nicht gespeichert (AD-002).
- **Zufall (#519):** einzige Quelle ist `Zufallsquelle` (`Erzeugen()` je Vorgang), nie `Random.Shared` oder `new Random()` ohne Seed; weitere Ströme werden daraus geseedet (Ausnahme: `new Random(0)` in `GruppenZiehung`). `Zufall__Seed` fixiert den Seed in GUI-Tests.
- **`TurnierBaumKnoten`** ist zirkulär selbstreferenziert – Löschen/Speichern braucht mehrere Phasen (Infrastructure-`CLAUDE.md`).
- **Simulation:** vor Änderungen `src/Fussballturnierverwaltung.Application/Simulation/CLAUDE.md` lesen. Neue Faktoren rechnen inaktiv **bit-identisch zu vorher und ziehen keine zusätzliche Zufallszahl**; jede Konstantenänderung → Skill `realismus-messreihe`; Elo (#359) liest nicht die Turnierstärke (#679).
- **Punkteübernahme (#355):** `src/Fussballturnierverwaltung.Application/Tabelle/CLAUDE.md`; **Übergangsvorschlag (#167):** `src/Fussballturnierverwaltung.Application/Turniere/CLAUDE.md`.
