# CLAUDE.md — Web

Gilt zusätzlich zur Root-`CLAUDE.md` bei Arbeit an diesem Projekt (Blazor Server, MudBlazor, #611/#794).

## Sitzung (#794)

Eine Browser-Sitzung ist ein Circuit mit eigenem DI-Scope; der `NavigationService` legt je Seite einen weiteren Scope an.
Was in WinUI Singleton ist, gilt hier je Sitzung (`Sitzung/SitzungsDienste.cs`, Brücke `SitzungsKontext`). Ein
Sitzungsdienst darf **nicht** `IDisposable`/`IAsyncDisposable` sein (MS-DI gäbe ihn mit jedem Seiten-Scope frei); was
freigegeben werden muss, bekommt eine Hülle (`SitzungsNavigation`). `OberflaechenTakt.Hinterlegen` wird im Web **nie**
aufgerufen (wirkte auf alle Sitzungen): `SitzungsAblauf` ordnet jede eingehende Aktivität ihrer Sitzung zu (Takt aus
fremden Threads, Ladeanzeige nur mit eigenen Vorgängen). Der Hell-/Dunkel-Modus liegt im Cookie, nicht in
`einstellungen.json`.

## Neue Seite

Razor-Komponente unter `Components/Seiten/` mit `@inherits VmKomponente<TViewModel>` (plant je ViewModel-Änderung genau
ein Neuzeichnen) und ein Eintrag in `Components/Shell/SeitenZuordnung.cs` — ohne ihn zeigt der Rahmen „Diese Seite gibt es
im Browser noch nicht.“ Abgeleitete Werte einmal je Rendern berechnen (`@{ Ableiten(); }`, siehe `RegelwerkeSeite`).
Testkennungen als `data-testid` im AutomationId-Schema der WinUi-`CLAUDE.md`; Zustände als `data-status`.

## Formularfelder und Barrierefreiheit

Eingaben über die eigenen `Components/Formular/` (`TextFeld`, `ZahlFeld`, `AuswahlListe`), **nicht** `MudTextField`:
MudBlazor setzt nur `aria-invalid`, verknüpft den Fehlertext aber nicht per `aria-describedby` (bUnit-Probe, #794).
Feldfehler kommen wie in WinUI über den Feld-Schlüssel des Validators (`Feld="@nameof(…)"`, `Fehler=…`). Ein Zahlfeld hält
den getippten Text selbst; zeichnete es den Wert des ViewModels, spränge ein geleertes Feld zurück. Listen mit Auswahl
nach ARIA-Listbox-Muster (`AuswahlListe`: `aria-activedescendant`, Pfeiltasten, Pos1/Ende).

## CSS

`wwwroot/app.css` lädt MudBlazor in die Kaskadenebene `bibliothek`; ungeschichtete Regeln gewinnen immer. Die Shell ist
deshalb eigenes Markup statt `MudLayout`, setzt jede Eigenschaft selbst und hängt nur an eigenen Klassen. Farben aus dem
Theme (`Oberflaeche/WebTheme.cs`) über `var(--mud-palette-…)`. Schmal (≤ 760 px) stapeln sich Spalten.

## Tests und Fallstricke

- bUnit-Tests in `tests/Fussballturnierverwaltung.Tests/Web/`, Umgebung über `KomponentenUmgebung` (derselbe Graph wie
  die App, `WebUmgebung.Registrieren`).
- `kontext.InvokeAsync(() => x = AsyncMethode())` wartet auf die zurückgegebene Task und hängt, wenn sie auf eine
  Nutzeraktion wartet — Anweisungs-Lambda nehmen. `MudMenuItem` ruft `OnClick` asynchron auf: `await …ClickAsync(new())`.
- Der Vorschau-Server (`.claude/launch.json`, „web“, Port 5099) sperrt die DLLs unter `bin/`: vor einem Testbau stoppen.
