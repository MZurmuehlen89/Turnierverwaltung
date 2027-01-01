# CLAUDE.md — Web

Blazor Server, MudBlazor (#611/#794).

## Sitzung (#794)

Eine Browser-Sitzung ist ein Circuit mit eigenem DI-Scope; der `NavigationService` legt je Seite einen weiteren an.
WinUI-Singletons gelten hier je Sitzung (`Sitzung/SitzungsDienste.cs`, Brücke `SitzungsKontext`). Ein Sitzungsdienst
darf **nicht** `IDisposable`/`IAsyncDisposable` sein (MS-DI gäbe ihn mit jedem Seiten-Scope frei), sonst Hülle
(`SitzungsNavigation`). `OberflaechenTakt.Hinterlegen` wird im Web **nie** aufgerufen (wirkte auf alle Sitzungen), das
erledigt `SitzungsAblauf`. Der Hell-/Dunkel-Modus liegt im Cookie, nicht in `einstellungen.json`.

## Betrieb (#795)

Eigenständiger Server, kein Windows-Dienst; `Program` ist nur der Integrator, der Startpfad liegt in `Betrieb/`.

- **Verbindung** nur aus `ConnectionStrings:Standard` (`appsettings.json` neben der exe oder
  `ConnectionStrings__Standard`), **kein Rückfall** auf `einstellungen.json`. Kennwort aus `pgpass.conf`/`PGPASSFILE`, nie
  ins Repo. **Start scheitert sichtbar** (`WebStart`): Log und Konsole, Exit-Code 1, ohne Kennwort.
- **Log:** `logs/turnierverwaltung-web-<Datum>.log` im Datenordner; Einrichtung in `Praesentation/Helpers/ProtokollEinrichtung`.
- **Nur localhost, mit Freigabe zusätzlich eine Netzadresse** (`Betrieb/LokalerZugriff`, `Netzbetrieb`, #843): geprüft
  werden Adresse (kein `0.0.0.0`/`*`/HTTP im Netz), Host-Kopf und `Origin` an `/_blazor`, jede Prüfung für sich. Die
  Freigabe kommt allein aus `Netz__*` (HTTPS mit PEM-Zertifikat, sonst kein Start).
- **Jede Antwort** bekommt CSP u. a. (`Betrieb/Kopfzeilen`); ein Inline-Skript braucht den Einmalwert.
- **Grenzen:** Anfragen/Sitzungen (`Betrieb/Anfragegrenzen`), eine Datei-Übertragung je Sitzung
  (`Sitzung/DateiUebertragung`), Code-Länge und Anfragegröße vor jeder Prüfung.
- **Tests:** `WebStartProzessTests`, `LokalerZugriffTests`, `WebZugriffNetzTests`.

## Anmeldung und Benutzer (#658, #847)

- **Alles verlangt eine Anmeldung.** Offen sind nur die Wege in `WebZugriffTests`. Angemeldet wird über HTTP
  (`Anmeldung/AnmeldeEndpunkte`), ein Circuit kann kein Cookie setzen. Ein Code ersetzt eine bestehende Anmeldung nur
  nach Rückfrage (#864).
- **Geheimnisse:** QR-Schlüssel und Einmal-Link stehen hinter `#`, PIN nur im Formular. Nie loggen, auch nicht in
  Testmeldungen; in der Datenbank nur geschützt (`IGeheimnisSchutz`).
- **Anmeldeprotokoll (#846):** Ein neuer Weg, der an-/abmeldet oder einen Zugang sperrt, ruft `AnmeldeProtokoll` auf
  (nimmt nie einen Code, lässt den Vorgang nie scheitern); Fehlversuche begrenzt `Protokollbremse`.
- **Offene Seiten** prüfen ihren Zugang regelmäßig (`SitzungsPruefabstand`); ändert sich „App-Administrator“, lädt die
  Seite neu (`Routes.razor`).
- **Rechte (#659):** stehen nur in `Rechtetabelle`. Dienste prüfen (`Verlangen`), darunter Sichtbarkeitsfilter,
  `Turniersperre`, `NurLesenSperre` (Infrastructure). Ohne Recht gibt das ViewModel keinen Befehl, keine Ribbon-Aktion und
  keinen Menüeintrag (`Braucht`). Eine Seite fragt nie selbst nach der Rolle.
- **Zuordnungen:** Seite „Benutzer“ und Reiter „Turnierteam“ teilen `ZuordnungslisteViewModel` und
  `Zuordnungsliste.razor` (WinUI: `ZuordnungslisteAnsicht`). Die Liste ist eine Arbeitskopie, erst „Speichern“ schreibt
  (#859, `TurnierzuordnungService.AendernAsync`).

## Neue Seite

Razor-Komponente unter `Components/Seiten/` mit `@inherits VmKomponente<TViewModel>` und Eintrag in
`Components/Shell/SeitenZuordnung.cs`. Abgeleitete Werte einmal je Rendern (`@{ Ableiten(); }`). Testkennungen als
`data-testid` im AutomationId-Schema (`View.Element`), Zustände als `data-status`.
**Fallstrick (#818):** Keine ListView leert die Auswahl beim Neuladen und EF liefert dieselbe Instanz: nach dem Speichern
das Formular ausdrücklich neu füllen (`FormularAusFuellenMit`).

## Weitere Themen (vor Änderungen lesen)

- `Formulare.md`: **vor jedem Eingabefeld** – eigene `Components/Formular/`-Bausteine statt `MudTextField`, Bindung,
  Tastenzustand, Eingabesperre, Datum/Uhrzeit, Aufklapplisten.
- `Seiten.md`: vor Änderungen an Bildern, `AuswahlListe`/`MarkierListe`, Turnieren, Runden, Vorbelegung, Auslosung,
  Ziehung, Spielplan, Turnierbaum, Simulation, Statistik oder Import/Export.

## CSS

- **Bereichsbild (#808):** WinUi-Assets sind eingebettet (`Bilder/OberflaechenBildEndpunkt`), weil `MapStaticAssets`
  verlinkte `wwwroot`-Dateien im Entwicklungsmodus leer ausliefert.
- `wwwroot/app.css` lädt MudBlazor in die Kaskadenebene `bibliothek`; die Shell ist eigenes Markup statt `MudLayout` mit
  eigenen Klassen. Farben aus `Oberflaeche/WebTheme.cs` (`var(--mud-palette-…)`). ≤ 760 px stapeln Spalten.
- **Schrift (#810):** `wwwroot/schriften/`, nie fremder Host.

## Tests und Fallstricke

- Playwright: `tests/Fussballturnierverwaltung.WebTests/CLAUDE.md`. bUnit: `tests/Fussballturnierverwaltung.Tests/Web/`
  mit `KomponentenUmgebung`.
- `kontext.InvokeAsync(() => x = AsyncMethode())` hängt, wenn die Task auf eine Nutzeraktion wartet – Anweisungs-Lambda
  nehmen. `MudMenuItem` ruft `OnClick` asynchron auf: `await …ClickAsync(new())`.
- Der Vorschau-Server (`.claude/launch.json`, „web“, Port 5099) sperrt die DLLs unter `bin/`: vor einem Testbau stoppen.
