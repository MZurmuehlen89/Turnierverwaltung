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

## Betrieb (#795)

Eigenständiger Server (Hosting-Variante 2), kein Windows-Dienst: Start per Konsole (`dotnet run` oder die exe), unabhängig
vom Arbeitsordner (`ContentRootPath` = Programmordner). `Program` ist nur der Integrator, der Startpfad liegt in `Betrieb/`.

- **Verbindung** nur aus `ConnectionStrings:Standard` (`appsettings.json` neben der exe oder Umgebungsvariable
  `ConnectionStrings__Standard`); `appsettings.Development.json` trägt die lokale Entwicklungsverbindung **ohne Kennwort**.
  Das Kennwort kommt aus `pgpass.conf` (`build/PostgreSQL-Einrichten.ps1`) oder `PGPASSFILE`, nie ins Repo. **Kein Rückfall**
  auf `einstellungen.json`: Ein Verbindungsformular gibt es im Web nicht.
- **Start scheitert sichtbar** (`WebStart`): Fehlt die Verbindung, ist sie falsch oder die Adresse nicht erlaubt, steht die
  Ursache im Log **und** auf der Konsole, Exit-Code 1. Die Meldung enthält nie das Kennwort.
- **Log und Datenordner:** `Datenpfade` wie in WinUI (`TURNIERVERWALTUNG_DATENPFAD` wirkt), Log `logs/turnierverwaltung-web-<Datum>.log`
  (eigene Datei, App und Server laufen nebeneinander); Einrichtung gemeinsam in `Praesentation/Helpers/ProtokollEinrichtung`.
- **Migration und Seed** laufen unter `WartungsSperre` (Infrastructure-`CLAUDE.md`): WinUI und Web dürfen gleichzeitig starten.
- **Localhost, mit Freigabe zusätzlich eine Adresse im Netz** (`Betrieb/LokalerZugriff`, `Netzbetrieb`, #795, #843): drei
  Prüfungen, jede für sich nötig – Adresse (Start verhindert bei `0.0.0.0`, `*`, fremder Adresse, HTTP im Netz,
  `HTTP_PORTS`/`HTTPS_PORTS`), Host-Kopf (`AllowedHosts` fest im Code, 400) und `Origin` an `/_blazor` (nur der Server
  selbst, sonst 403; ohne `Origin` nur mit `Sec-Fetch-Site: same-origin`). Die Freigabe kommt allein aus `Netz__*` (die
  App setzt sie, `Netzzugang`): HTTPS mit PEM-Zertifikat; fehlt es, ist es abgelaufen oder passt es nicht, startet der
  Server nicht. Start aus WinUI (#52): Infrastructure-`CLAUDE.md`.
- **Jede Antwort** bekommt CSP, Rahmenverbot, `nosniff` und über HTTPS HSTS (`Betrieb/Kopfzeilen`). Ein Inline-Skript
  braucht den Einmalwert; die Web-Tests fallen bei jedem Verstoß.
- **Grenzen:** Anfragen und offene Sitzungen je Gerät und gesamt (`Betrieb/Anfragegrenzen`), eine Datei-Übertragung je
  Sitzung (`Sitzung/DateiUebertragung`), Code-Länge und Anfragegröße vor jeder Prüfung. Unerwartete Fehler zeigt die
  Oberfläche ohne Ausnahmetext: Nutzermeldungen werden als `FachlicheException` geworfen, ViewModels zeigen Ausnahmen
  über `Fehlertext` (Positivliste `Nutzermeldung`, `FehlertextWaechterTests`).
- **Tests:** `WebStartProzessTests` startet die echte `Web.dll` als Prozess (Exit-Code, Log im Datenordner), `LokalerZugriffTests`
  einen echten Kestrel auf 127.0.0.1 mit selbst gesetzten Kopfzeilen, `WebZugriffNetzTests` die Freigabe mit
  Testzertifikat auf 127.0.0.2. Eine Prüfung entfernt macht die Tests rot (belegt).

## Anmeldung und Benutzer (#658, #847)

- **Alles verlangt eine Anmeldung.** Offen sind nur die Wege in `WebZugriffTests`; ein neuer offener Endpunkt macht den
  Test rot. Angemeldet wird über HTTP (`Anmeldung/AnmeldeEndpunkte`), ein Circuit kann kein Cookie setzen.
- **Rückfrage (#864):** Ein Code ersetzt eine bestehende Anmeldung nur nach Bestätigung (`Codeseite`, `anmeldung.js`).
- **Geheimnisse:** QR-Schlüssel und Einmal-Link stehen hinter `#` der Adresse, PIN nur im Formular. Nie loggen, auch
  nicht in Testmeldungen; in der Datenbank nur geschützt (`IGeheimnisSchutz`, Schlüsselring im Datenordner).
- **Anmeldeprotokoll (#846):** `AnmeldeProtokoll` schreibt ohne Rechteprüfung, nimmt nie einen Code entgegen und lässt
  einen Vorgang nie am Schreiben scheitern; Fehlversuche begrenzt `Protokollbremse`. Ein neuer Weg, der an- oder
  abmeldet oder einen Zugang sperrt, ruft es auf.
- **Offene Seiten** prüfen ihren Zugang regelmäßig (`SitzungsPruefabstand`): Deaktivieren wirkt ohne Neuladen. Ändert
  sich „App-Administrator“, lädt die Seite neu (`Routes.razor`): Menü und Verbindung hielten sonst die alten Rechte.
- **Rechte (#659):** Wer was darf, steht nur in `Rechtetabelle` (Application/Zugaenge). Die Dienste prüfen (`Verlangen`),
  darunter liegen Sichtbarkeitsfilter, `Turniersperre` und `NurLesenSperre` (Infrastructure-`CLAUDE.md`). Ohne Recht gibt
  das ViewModel keinen Befehl, keine Ribbon-Aktion und keinen Menüeintrag (`Braucht`); die Seite zeichnet dann nichts
  oder sperrt die Felder (`fieldset.nur-rahmenlos`). Eine Seite fragt nie selbst nach der Rolle.
- **Benutzer** (`Benutzerkonto`) sind unabhängig vom Turnier; `Turnierzuordnung` gibt je Turnier eine `Benutzergruppe`.
  Seite „Benutzer“ und Reiter „Turnierteam“ teilen `ZuordnungslisteViewModel` und `Zuordnungsliste.razor` (WinUI:
  `ZuordnungslisteAnsicht`), darunter die Tabelle `RechteUebersicht` aus `RechteUebersichtDaten`. Die Liste ist eine
  Arbeitskopie (#859): Erst „Speichern“ schreibt, alles in einem Speichervorgang (`TurnierzuordnungService.AendernAsync`).

## Neue Seite

Razor-Komponente unter `Components/Seiten/` mit `@inherits VmKomponente<TViewModel>` (plant je ViewModel-Änderung genau
ein Neuzeichnen) und ein Eintrag in `Components/Shell/SeitenZuordnung.cs` — ohne ihn zeigt der Rahmen „Diese Seite gibt es
im Browser noch nicht.“ Abgeleitete Werte einmal je Rendern berechnen (`@{ Ableiten(); }`, siehe `RegelwerkeSeite`).
Testkennungen als `data-testid` im AutomationId-Schema der WinUi-`CLAUDE.md`; Zustände als `data-status`.
**Fallstrick (#818):** Im Web leert keine ListView die Auswahl beim Neuladen, und EF liefert dieselbe Instanz: Ein
ViewModel füllt nach dem Speichern das Formular ausdrücklich neu (`FormularAusFuellenMit`), nicht über den Auswahlwechsel.

## Formularfelder und Barrierefreiheit

Eingaben über die eigenen `Components/Formular/` (`TextFeld`, `ZahlFeld`, `AuswahlListe`), **nicht** `MudTextField`:
MudBlazor setzt nur `aria-invalid`, verknüpft den Fehlertext aber nicht per `aria-describedby` (bUnit-Probe, #794).
Feldfehler kommen wie in WinUI über den Feld-Schlüssel des Validators (`Feld="@nameof(…)"`, `Fehler=…`). Ein Zahlfeld hält
den getippten Text selbst; zeichnete es den Wert des ViewModels, spränge ein geleertes Feld zurück. Listen mit Auswahl
nach ARIA-Listbox-Muster (`AuswahlListe`: `aria-activedescendant`, Pfeiltasten, Pos1/Ende).

**Tasten rechnen von eigenem Zustand (#855):** Blazor zeichnet nicht, solange 10 Render-Pakete unbestätigt sind (gehaltene
Taste, langsames Netz). Ein Baustein, der von der aktuellen Wahl fortrechnet, führt sie selbst nach (`AuswahlListe._index`,
`MarkierListe._fokus`), nie erst über den zurückkommenden Parameter, sonst gehen Schritte verloren.

**Kurze Eingabesperre (#856):** Solange der Turnierkopf speichert oder lädt, ist das `fieldset` gesperrt (`EingabeGesperrt`),
ebenso beim Speichern auf der Seite „Benutzer“ und im Reiter „Turnierteam“ (`EingabeFrei`, Klasse `Eingabesperre`, #859).

**Datum und Uhrzeit:** nur `DatumFeld`/`ZeitFeld` (MudBlazor-Auswahl mit `de-DE`), nie `type="date"`/`"time"`: Die zeigen
das Format der Browsersprache. Die Auswahl bindet nur `Text`, nie `Date`/`Time`, sonst geht Unlesbares beim nächsten
Zeichnen verloren. Unlesbares meldet das Feld über `UnlesbarChanged`, nicht als leeren Wert.

**Eingaben binden (#805):** Text während des Tippens nur mit `@bind:get` / `@bind:set` / `@bind:event="oninput"`, nie mit
`value=` + `@oninput`: Antwortet der Server verzögert, überschreibt sonst der ältere Stand das Getippte (nachgestellt in
`EingabeVerzoegertTests`, je Feldbaustein ein Fall: ein neuer Baustein bekommt dort seinen eigenen). `@bind` allein genügt nicht:
Ein Feldbaustein bindet an **eigenen** Zustand, den schon der Setzer nachführt, nie an den Parameter: Kommt der Wert über eine
Zwischenkomponente (`TorZeile`), wird das Feld dazwischen mit dem alten gezeichnet. In langen Listen zusätzlich den Handler
stabil halten (`PunkteFeld`: `ShouldRender` nur bei neuem Wert). Ändert das
Feld den Text selbst (Großbuchstaben), erst beim Verlassen zurückschreiben.

**Rollbare Aufklappliste (#830):** `tabindex="-1"` setzen, sonst nimmt der Browser sie in die Tab-Reihenfolge auf: Der Tab
spränge hinein, die Liste schlösse sich und nähme den Fokus mit. `@onmousedown:preventDefault` an der Liste hält sie offen.

**Bausteine und Seiten:** vor Änderungen an Bildern, `AuswahlListe`/`MarkierListe`, Turnieren, Runden, Vorbelegung,
Auslosung, Ziehung, Spielplan, Turnierbaum, Simulation, Statistik oder Import/Export zuerst `Seiten.md` (in diesem Ordner) lesen.

## CSS

**Bereichsbild (#808):** WinUi-Assets sind **eingebettet** (`Bilder/OberflaechenBildEndpunkt`): `MapStaticAssets` liefert
verlinkte `wwwroot`-Dateien im Entwicklungsmodus leer aus.

`wwwroot/app.css` lädt MudBlazor in die Kaskadenebene `bibliothek`; ungeschichtete Regeln gewinnen immer. Die Shell ist
deshalb eigenes Markup statt `MudLayout`, setzt jede Eigenschaft selbst und hängt nur an eigenen Klassen. Farben aus dem
Theme (`Oberflaeche/WebTheme.cs`) über `var(--mud-palette-…)`. Schmal (≤ 760 px) stapeln sich Spalten.
**Schrift (#810):** `wwwroot/schriften/`, nie fremder Host.

## Tests und Fallstricke

- Ende-zu-Ende mit Playwright (echter Serverprozess, headless Chromium, Workflow `web-tests.yml`, #796): `tests/Fussballturnierverwaltung.WebTests/CLAUDE.md`; welches FlaUI-Szenario dort wiederkehrt: `ZUORDNUNG.md` (jeder Bereich füllt seine Zeilen).
- bUnit-Tests in `tests/Fussballturnierverwaltung.Tests/Web/`, Umgebung über `KomponentenUmgebung` (derselbe Graph wie
  die App, `WebUmgebung.Registrieren`).
- `kontext.InvokeAsync(() => x = AsyncMethode())` wartet auf die zurückgegebene Task und hängt, wenn sie auf eine
  Nutzeraktion wartet — Anweisungs-Lambda nehmen. `MudMenuItem` ruft `OnClick` asynchron auf: `await …ClickAsync(new())`.
- Der Vorschau-Server (`.claude/launch.json`, „web“, Port 5099) sperrt die DLLs unter `bin/`: vor einem Testbau stoppen.
