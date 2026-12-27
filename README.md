# Fussballturnierverwaltung

[![Unit-Tests](https://github.com/MZurmuehlen89/Turnierverwaltung/actions/workflows/unit-tests.yml/badge.svg)](https://github.com/MZurmuehlen89/Turnierverwaltung/actions/workflows/unit-tests.yml)
[![GUI-Tests](https://github.com/MZurmuehlen89/Turnierverwaltung/actions/workflows/gui-tests.yml/badge.svg)](https://github.com/MZurmuehlen89/Turnierverwaltung/actions/workflows/gui-tests.yml)

Anwendung mit Desktop- und Web-Oberfläche zum Planen, Auslosen, Simulieren und Auswerten von Fußballturnieren – von der WM-Gruppenphase mit
Lostöpfen und Verbandsregeln bis zum Europapokal mit Hin- und Rückspiel und Auswärtstorregel. Geschrieben in C# mit
WinUI 3, Blazor und Entity Framework Core, nach Clean Architecture und mit einer Testpyramide bis hinauf zu
automatisierten Oberflächentests beider Oberflächen.

> **English summary:** A Windows desktop app and a Blazor web UI (C#, .NET 10, WinUI 3, Blazor Server, EF Core, PostgreSQL) for configuring, drawing,
> simulating and evaluating football tournaments of any format – groups, knockout rounds, two-legged ties, Swiss
> system. Built with Clean Architecture and tested from unit to GUI level (xUnit, architecture tests, mutation
> testing with Stryker.NET, FlaUI and Playwright UI tests in CI). The domain language and code are German. Developed together
> with Claude Code as AI pair programmer – see “Entstehung mit Claude Code” below.

![Live-Auslosung aus Lostöpfen](docs/bilder/auslosung.png)

## Funktionsumfang

- **Turniere frei konfigurieren:** beliebige Abfolge von Runden (Gruppenphase, K.-o.-Runde, Liga, Schweizer System),
  Übergangsregeln zwischen den Runden, Turniervorlagen für wiederkehrende Formate
- **Auslosung:** Lostöpfe, Setzlisten und Regeln (z. B. keine zwei Teams desselben Landes, kein Wiedersehen aus
  derselben Gruppe), Teilnehmerquoten je Verband; vor jeder
  Ziehung prüft die Engine, ob noch eine gültige Auslosung möglich ist, und vermeidet Sackgassen
- **Simulation:** wahrscheinlichkeitsbasiert (Poisson-Modell aus Offensiv-, Mittelfeld- und Defensivrating) mit
  Liveticker; per Seed reproduzierbar
- **Regelwerke als Daten:** Punkte (2 oder 3 pro Sieg), Tabellenkriterien, Verlängerung, Golden Goal, Elfmeterschießen,
  Auswärtstorregel – auch historische Regeln lassen sich abbilden
- **Auswertung:** Tabellen mit Verlauf, Turnierbaum, Statistiken, Ranglisten
- **Stammdaten:** Mannschaften, Länder, Verbände; Import und Export als CSV und JSON
- Mitgelieferte Daten: Turnierformate, Ranglisten und Abschlusstabellen aus öffentlichen Quellen

| | |
|---|---|
| ![Spielplan und Turnierbaum](docs/bilder/turnierbaum.png) | ![Simulation mit Liveticker](docs/bilder/simulation.png) |
| ![Tabelle mit Verlauf](docs/bilder/tabelle.png) | ![Turnier konfigurieren](docs/bilder/runden.png) |

## Technik

| Bereich | Technik |
|---|---|
| Sprache, Plattform | C# 14, .NET 10 |
| Oberflächen | WinUI 3 (Windows App SDK) und Blazor Server mit MudBlazor, gemeinsame ViewModels (MVVM mit CommunityToolkit.Mvvm) |
| Daten | Entity Framework Core 10 (Code First, Migrationen), PostgreSQL (Npgsql) |
| Hosting, Logging | Microsoft.Extensions.Hosting (DI, Konfiguration), Serilog |
| Tests | xUnit v3, FluentAssertions, NetArchTest, Stryker.NET, bUnit, Playwright, FlaUI (UI Automation) |
| Statische Analyse | SonarAnalyzer.CSharp, Roslynator |
| CI | GitHub Actions (Unit- und Web-Tests auf Linux, GUI-Tests auf Windows), Dependabot |

## Architektur in Kürze

```
Domain  <──  Application  <──  Praesentation  <──  WinUi, Web
                  ^                                    │
                  └──────────  Infrastructure  <───────┘
```

| Projekt | Inhalt |
|---|---|
| `Domain` | Entitäten und Enums, keine Abhängigkeiten |
| `Application` | Fachlogik: Auslosung, Spielplangeneratoren, Simulation, Tabellenberechnung, Validierung; definiert die Repository-Schnittstellen |
| `Infrastructure` | EF Core, Repositories, Migrationen, Seed, Import/Export |
| `Praesentation` | ViewModels, Navigation, Befehlsleiste, plattformneutral |
| `WinUi` | Desktop-Oberfläche (Startprojekt) |
| `Web` | Blazor-Oberfläche mit denselben Funktionen (Startprojekt), [Vergleich](docs/web-vergleich.md) |

Die Abhängigkeitsrichtung ist durch Architekturtests abgesichert. Fachbegriffe sind durchgängig deutsch
(`Auslosung`, `Lostopf`, `TurnierRunde`), damit Code und Fußballregeln dieselbe Sprache sprechen. Domänenmodell und
Architekturentscheidungen: [ARCHITEKTUR.md](ARCHITEKTUR.md).

## Tests

| Ebene | Was | Wo |
|---|---|---|
| Unit- und Integrationstests | rund 2.100 Tests für Fachlogik, Repositories (EF Core InMemory) und Seed | `tests/Fussballturnierverwaltung.Tests`, CI bei jedem Push |
| Architekturtests | Schichtabhängigkeiten und Namenskonventionen (NetArchTest) | `tests/…/Architektur` |
| Mutationstests | Stryker.NET auf Auslosung, Spielplan, Tabelle und Simulation – prüft, ob die Tests Fehler auch finden | `build/Mutation-Ausfuehren.ps1` |
| GUI-Tests | über 100 Szenarien, die die echte App per UI Automation bedienen, mit eigener Test-DB und festem Zufalls-Seed | `tests/Fussballturnierverwaltung.GuiTests`, eigenes Framework in `tests/GuiTest.Framework` |
| Web-Tests | Playwright gegen den echten Web-Server, eigene Test-DB | `tests/Fussballturnierverwaltung.WebTests` |

## Entstehung mit Claude Code

Das Projekt ist seit Juni 2026 in rund 1.000 Commits und gut 500 Issues entstanden, durchgehend im Zusammenspiel
mit [Claude Code](https://claude.com/claude-code) als KI-Pair-Programmer. Interessant ist dabei weniger, *dass* eine
KI Code schreibt, sondern wie man sie in einem wachsenden Projekt auf Kurs hält.

**Rollenverteilung**

- **Mensch:** Produktidee und Fachlichkeit (welche Regeln, welche Turnierformate), Prioritäten und Phasenplanung,
  Entscheidungen zu UX und Architektur, Abnahme in der laufenden App
- **KI:** Umsetzung über alle Schichten, Tests, Fehleranalyse, Issue-Pflege, Reviews – nach Plan und Rückfrage bei
  Konzeptfragen

**Leitplanken** – Regeln, die nicht vom Gedächtnis der KI abhängen, sondern maschinell greifen:

- **Gestufte `CLAUDE.md`:** eine Datei im Wurzelverzeichnis mit Architektur, Konventionen und Clean-Code-Regeln,
  dazu je eine für Infrastructure, WinUi und die Tests, die erst geladen wird, wenn dort gearbeitet wird. So bleibt
  der Kontext klein und die Fallstricke stehen dort, wo sie zuschlagen.
- **Hooks** (`.claude/hooks`): vor jedem Commit Build, Prüfung auf fehlende EF-Migrationen und Unit-Tests; ein Push
  mit uncommitteten Änderungen wird blockiert.
- **Statische Analyse** bei jedem Build; die Clean-Code-Schwellen (Methodenlänge, kognitive Komplexität,
  Parameterzahl) erscheinen als Warnungen.
- **Architekturtests** halten die Schichtung, **Mutationstests** die Testqualität.
- **KI-Review** (`/code-review`) vor jedem Push.
- **GUI-Tests in CI** fangen ab, was Unit-Tests in einer WinUI-Oberfläche nicht sehen.
- **Issues als Gedächtnis:** jede Änderung hat ein Issue mit Plan, Messwerten und Abschlusskommentar; Commits
  verweisen darauf.

## Selbst bauen

Voraussetzungen: Windows 10/11, .NET 10 SDK, PostgreSQL 15 oder neuer (getestet mit 17 und 18). Einmal nach der
Installation von PostgreSQL legt das Einrichtungsskript die Anmeldung `turnierverwaltung` und die Datenbank an und
trägt das Kennwort in die Kennwortdatei von PostgreSQL ein (`%APPDATA%\postgresql\pgpass.conf`). Andere Server,
Ports oder Zugangsdaten stellt man in der App ein (Seite „Datenbankwartung“, Karte „Verbindung“; kommt beim Start
keine Verbindung zustande, öffnet sich dieselbe Eingabe als Startfenster). Eine gesetzte Umgebungsvariable
`PGPASSWORD` hat Vorrang vor der Kennwortdatei – ist kein Kennwort in der App hinterlegt, meldet sich die App mit ihr an.

```bash
# PostgreSQL einrichten (fragt nach dem Kennwort des Administrators „postgres“)
pwsh build/PostgreSQL-Einrichten.ps1

# Anwendung starten – legt die Datenbank beim ersten Start an, spielt Migrationen ein und ergänzt die mitgelieferten Daten
dotnet run --project src/Fussballturnierverwaltung.WinUi

# Web-Oberfläche statt der Desktop-App – danach http://localhost:5099 im Browser öffnen
dotnet run --project src/Fussballturnierverwaltung.Web

# Unit-Tests
dotnet test --project tests/Fussballturnierverwaltung.Tests

# GUI-Tests (steuern die echte App, eigene Test-DB; Maus und Tastatur währenddessen nicht benutzen)
pwsh build/GuiTests-Ausfuehren.ps1
```

### Web-Oberfläche betreiben

Der Web-Server läuft in der Konsole (ein Windows-Dienst und ein Installer sind noch nicht eingerichtet) und ist **nur auf
diesem Rechner** erreichbar. Er verlangt eine Anmeldung: als Administrator über **Im Browser öffnen** in der App oder den
Startbefehl `--administrator-link`, als angelegter Benutzer mit QR-Code oder PIN (nur lesen, außer als
App-Administrator), siehe [docs/einrichtung.md](docs/einrichtung.md). Veröffentlichen und starten:

```powershell
dotnet publish src/Fussballturnierverwaltung.Web -c Release -o publish/web
```

```powershell
$env:ConnectionStrings__Standard = 'Host=localhost;Port=5432;Database=turnierverwaltung;Username=turnierverwaltung'
```

```powershell
publish/web/Fussballturnierverwaltung.Web.exe --urls http://localhost:5099
```

Zum Anmelden in einem zweiten Fenster mit denselben Umgebungsvariablen den Link holen und im Browser öffnen:

```powershell
publish/web/Fussballturnierverwaltung.Web.exe --urls http://localhost:5099 --administrator-link
```

Beendet wird der Server mit Strg+C.

- **Verbindung:** `ConnectionStrings:Standard`, als Umgebungsvariable wie oben oder dauerhaft in `appsettings.json`
  neben der exe. Das Kennwort steht nicht darin, es kommt aus `pgpass.conf` (siehe Einrichtungsskript) oder `PGPASSFILE`.
  Die Einstellungen der Desktop-App gelten hier nicht.
- **Fehler beim Start:** Fehlt die Verbindung, ist sie falsch oder die Adresse nicht auf `localhost`, beendet sich der
  Server mit Meldung und Exit-Code 1. Das Log liegt unter `%APPDATA%\Turnierverwaltung\logs`.
- Desktop-App und Web-Server dürfen gleichzeitig laufen; die Datenbankwartung gibt es nur in der Desktop-App.

## Bildmaterial

Die Länderflaggen stammen aus flag-icons (MIT, siehe [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)).
Vereinswappen, Bilder der Nationalmannschaften sowie Turnier- und Verbandslogos sind Marken oder urheberrechtlich
geschützt und deshalb nicht im Repo – die Anwendung zeigt an ihrer Stelle einen Platzhalter. Wer das Bildmaterial
besitzt, legt es als `<Kategorie>/<Code>.png` in den git-ignorierten Ordner
`src/Fussballturnierverwaltung.Infrastructure/Seed/Bildmaterial/Privat/`; der Build bettet es ein, der Seed übernimmt
es beim nächsten Start. Wie es ursprünglich beschafft wurde, dokumentieren die Skripte unter `tools/seed-bildmaterial`.

## Lizenz

Alle Rechte vorbehalten. Der Quelltext ist zum Ansehen veröffentlicht; Nutzung, Weitergabe und Veränderung
außerhalb der Funktionen von GitHub (Ansehen, Forken) sind ohne Zustimmung nicht gestattet. Inhalte Dritter stehen
unter ihren eigenen Lizenzen, siehe [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
