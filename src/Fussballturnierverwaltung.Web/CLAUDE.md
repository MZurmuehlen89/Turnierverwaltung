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
- **Nur localhost** (`Betrieb/LokalerZugriff`, bis die Anmeldung in Phase 10 da ist, #657): drei Prüfungen, jede für sich nötig –
  Adresse (Start verhindert bei `0.0.0.0`, `*`, fremdem Namen, `HTTP_PORTS`/`HTTPS_PORTS`), Host-Kopf (`AllowedHosts` fest im
  Code, 400) und `Origin` an `/_blazor` (nur der Server selbst, sonst 403). Der Netzzugang stellt nur `ErlaubteHosts` und die
  Adressregel um. Setup-Assistent, Installer und Start aus WinUI: #52.
- **Tests:** `WebStartProzessTests` startet die echte `Web.dll` als Prozess (Exit-Code, Log im Datenordner), `LokalerZugriffTests`
  einen echten Kestrel auf 127.0.0.1 mit selbst gesetzten Kopfzeilen. Eine Prüfung entfernt macht die Tests rot (belegt).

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

**Eingaben binden (#805):** Text während des Tippens nur mit `@bind:get` / `@bind:set` / `@bind:event="oninput"`, nie mit
`value=` + `@oninput`: Antwortet der Server verzögert, überschreibt sonst der ältere Stand das Getippte (nachgestellt in
`EingabeVerzoegertTests`, je Feldbaustein ein Fall: ein neuer Baustein bekommt dort seinen eigenen). `@bind` allein genügt nicht:
Ein Feldbaustein bindet an **eigenen** Zustand, den schon der Setzer nachführt, nie an den Parameter: Kommt der Wert über eine
Zwischenkomponente (`TorZeile`), wird das Feld dazwischen mit dem alten gezeichnet. In langen Listen zusätzlich den Handler
stabil halten (`PunkteFeld`: `ShouldRender` nur bei neuem Wert). Ändert das
Feld den Text selbst (Großbuchstaben), erst beim Verlassen zurückschreiben.

**Rollbare Aufklappliste (#830):** `tabindex="-1"` setzen, sonst nimmt der Browser sie in die Tab-Reihenfolge auf: Der Tab
spränge hinein, die Liste schlösse sich und nähme den Fokus mit. `@onmousedown:preventDefault` an der Liste hält sie offen.

**Bilder (#797):** nie als data-URI im Markup, sondern `<Bild>` → `/bild/{sha256-base64url}` (`Bilder/BildAblage` Singleton ohne Verdrängung, `BildEndpunkt`, unbegrenzt cachebar). Auswahl per `IDialogService.BilddateiWaehlenAsync` (`DateiAuswahlDialog`, `InputFile`, Grenze 10 MB). Weitere Bausteine: `Regler`, `KnopfGruppe<T>` (radiogroup, Pfeiltasten), `Reiter`, `AuswahlFeld<T>`; **#798:** `SuchAuswahl` (ARIA-Combobox über `MannschaftsfilterViewModel`, höchstens 100 Vorschläge), `MarkierListe<T>` (`role=grid`, Mehrfachmarkierung per Klick/Strg/Umschalt/Tastatur, Ziehen; die Markierung gehört der Seite), `OptionalesZahlFeld` (leer = null), `DatumFeld` (`type=date`); `TextFeld`/`OptionalesZahlFeld` haben `ElementId` und `BezeichnungVerborgen` für Tabellenzeilen; das Spielfeld-Symbol zeichnet die Geometrie aus `Praesentation/Anzeige` (WinUI Canvas, Web SVG). **Lange Listen:** `AuswahlListe` virtualisiert ab 100 Einträgen (`Virtualize`, feste Zeilenhöhe 38 px); Tests müssen die Zeile erst per Suche eingrenzen, nicht per Locator hoffen (Messung: `WEBTESTS_MESSUNG=1`, `MannschaftenMessungTests`).

**Turniere (#799):** `Klappbereich` mit `ImDom` (geschlossenen Inhalt mit `hidden` rendern: nötig, wenn Felder darin melden oder Sprungziel sind) und `Fehleranzahl` im Kopf. `MeldungsLeiste` mit `SprungKontext` als `CascadingValue` um das Formular: `FeldRahmen` meldet sich selbst an und öffnet seinen Klappbereich vor dem Fokus. Ein Unterbereich mit eigenem ViewModel und Zeilenlisten wird eine eigene `VmKomponente` (`TurnierQuoten`), sonst reicht die Beobachtung nicht bis zu den Zeilen. „Aus Vorlage“: `Shell/AusVorlageDialog`.

**Runden (#816):** Gesperrt (Turnier läuft) wird **je Bereich** per `<fieldset disabled>`, nicht je Feld und nicht ums ganze Formular: Klappbereiche und Regelauswahl bleiben bedienbar. Zeigt ein Formular nur einen Teil der gemeldeten Felder (gewählte Runde, offene Regel), bekommt `MeldungsLeiste` `SprungVorbereiten`: Es wählt zuerst, die Leiste gibt dann das Zeichnen frei (`Task.Yield`) und sucht die Meldung neu (die Prüfung legt neue Instanzen an). Ein Feld nimmt mehrere Meldungsschlüssel mit Komma (`Feld="PlatzierungVon,PlatzierungBis"`). `HakenFeld` bindet mit `@bind:get/@bind:set`, damit ein vom ViewModel abgelehnter Haken zurückspringt. Zeilen mit eigenem ViewModel (`RegelZeile`) sind eigene `VmKomponente`n.

**Vorbelegung (#800):** Gezogen wird ein Objekt in der Komponente, der Browser trägt keine Daten. `AuswahlListe` bietet wahlweise `Aktiviert` (Doppelklick/Eingabetaste) und `ZiehenBeginnt`/`ZiehenEndet` (Zeilen dann `data-ziehbar`); ein Ablageziel trägt `data-ablage`, das JS setzt beim Überfahren `data-ablage-aktiv` ohne Weg zum Server (kein Klassenwechsel, Klassen verwaltet Blazor). Vor Neuladen/Schließen warnt `MainViewModel.WarntVorSchliessen` = ungespeichert **oder** `IVerlierbareEingaben` (Eingaben mit eigener Rückfrage, die nicht als „Ungespeichert“ angezeigt werden). Listen wie `Gruppen`/`KoPaarungen` beobachtet der `VmBeobachter` nicht; neu gezeichnet wird, weil jeder Zug `BelegungVollstaendig` meldet.

**Auslosung (#801):** Seite `Seiten/Turnierdurchfuehrung/`. `MarkierListe` mit `Aktiviert`, `ZiehenBeginnt`/`AufListeGelegt`; mit `Zeilenhoehe` baut sie ab 100 Einträgen nur die
sichtbaren Zeilen (nur ohne Trennband). Gemessen mit 384 Vereinen: Verschieben 210 → 140 ms (K10, `AuslosungMessungTests`;
`@key` und `content-visibility` brachten nichts). Markiert ist immer nur in einer von mehreren Listen (die Ansicht hält
Liste und Markierung), verschoben wird auch über die `ZielLeiste`, also ohne Maus.

**Ziehung (#802):** `TvZiehungAnsicht` und `HandZiehungAnsicht` zeigen das `ZiehungViewModel` bzw. `HandZiehungViewModel`
aus Praesentation; der Ablauf liegt dort. Ein gesperrter **Befehlsknopf** ist `aria-disabled`, nicht `disabled`: So behält
er beim Drücken der Eingabetaste den Fokus, `BefehlsKnopf` ignoriert dann den Klick (Playwright zählt `aria-disabled` bei
`ToBeDisabled`). Bei der Ziehung von Hand bleibt eine gesperrte Fläche ebenso fokussierbar und nennt beim Klick ihren
Sperrgrund; nach jedem Zug sucht `turnierverwaltung.fokusSuchen` die erste wählbare Fläche (wiederholt per
`requestAnimationFrame`, bis Blazor gezeichnet hat). Zellen der Gegnermatrix und Gegner im Banner liegen unter Records, die
der `VmBeobachter` nicht verfolgt: `Bindung/Beobachtungsgruppe` abonniert sie gezielt. **Vollbild** (`VollbildKnopf`) trägt
die Klasse an `<html>`, Escape und das Ende der Ziehung beenden es. **Fallstrick:** `Js.InvokeVoidAsync(name, string[])`
verteilt das Feld auf die Argumente (Kovarianz zu `params object[]`): `(object)feld` übergeben.

**Spielplan (#803):** `SpielplanReiter` = Rundenfilter, `Spielliste`, `ErgebnisLeiste`, `RundenTabellen`/`TabellenZeilen`. Nach
jedem Reiterwechsel setzt die Seite den Fokus auf den Zielreiter (Sprünge entfernen ihren Auslöser, #806). Tastatur:
Strg+S drückt den Knopf mit `data-speichern`, Escape hebt die Auswahl auf.
`TorFeld` meldet jede Eingabe sofort (wie WinUI), sonst bliebe „Speichern“ bis zum Verlassen gesperrt.

- **Liste ohne eigene Rollhöhe:** Die Seite rollt, die Ergebnisleiste klebt unten (`scroll-margin` je Zeile hält die
  gewählte Zeile darüber). Die Fokus-Liste baut ab 100 Spielen nur sichtbare Zeilen zu 28 px („Alle Spieltage“ mit 380
  Spielen 294 → 107 ms, `SpielplanMessungTests`); `sichtbarMachen` rollt dann die Seite statt der Liste. Die Gesamtliste
  hat ungleich hohe Zeilen und wird nicht virtualisiert.
- **Kontextmenü:** `Shell/KontextMenue` (`role=menu`), Einträge und Sperrgründe aus `Praesentation/SpielMenue` wie in WinUI –
  nie in der Komponente nachbauen. Je Ziel ein neues `@key`; beim Wählen erst schließen und den Fokus zurückgeben, dann den
  Befehl ausführen (er setzt ihn womöglich weiter). Auslöser in `MarkierListe` (`MenueAngefordert`): Rechtsklick, „⋮“,
  Menütaste/Umschalt+F10 (das Browser-Menü unterdrückt das JS an `[data-menue]`). Der Mannschaftsname in der Tabelle ist
  ein Knopf **ohne** `onclick`, sonst wählte der Klick die Gruppenkarte nicht mehr.
- **Breiten:** Tabellen erst ab 1680 px neben der Liste (darunter brechen Namen um), schmal Umschalter „Spiele | Tabelle“.
- **Fallstrick Tests:** Ein Klick in die Liste, solange nach dem Reiterwechsel noch geladen wird, geht verloren (das
  Neuladen hebt die Auswahl auf): erst auf Ladezustand „Bereit“ warten (`SpielplanSeite.BereitAsync`).

**Turnierbaum (#804):** `TurnierbaumAnsicht` steht im Reiter Spielplan, ab 1680 px neben der Spielliste, darunter unter ihr
(schmal: Umschalter „Spiele | Turnierbaum“). Die Lage der Karten rechnen ViewModel und `GesamtbaumBild` wie für WinUI.
**Der Zoom lebt nur im Browser** (CSS `zoom` am Wrapper `.baum-gesamt-zoom`, `turnierverwaltung.js`): Blazor schreibt an
diesen Wrapper nie ein Attribut, sonst ginge der Zoom beim nächsten Rendern verloren; neu eingepasst wird nur bei anderem
Turnier, anderer Baumgröße oder Fenstergröße. `GesamtKnoten`/`LinkeSpalteKnoten` liefern je Aufruf neue Listen: einmal
je Rendern holen. Die Rundenwahl der Spielliste blättert den Baum nicht.

**Simulation und Einzelspiel (#805):** Der Spielbericht besteht aus den Bausteinen in `Components/Anzeige/` (`Spielbericht`
= Spalten aus Karten und Platzhaltern, `SpielKopfAnzeige`, `Zeitstrahl`, Zeitleiste als Liste); Reiter `SimulationReiter`
und `Seiten/EinzelspielSeite` zeigen nur, was ihre ViewModels liefern. Ein neues Ergebnis wird über einen **dauerhaft
vorhandenen** `role=status` angesagt. Der Reiter lädt bei jedem Turnier- und Reiterwechsel mit: ohne gewählte Runde
5 Abfragen (rund 5 ms), mit gewähltem Spiel dazu die Spielliste der Runde und der Bericht.

**Statistik (#806):** `StatistikReiter` zeigt, was das `StatistikViewModel` liefert. Die Auswertungsliste ist fest, das
Sperren ihrer Einträge sieht nur eine `Beobachtungsgruppe`; alle Mannschaftsnamen teilen ein `StatistikMannschaftsMenue`.
**Verlaufsdiagramm** (`Anzeige/VerlaufDiagramm`, eigenes SVG, Geometrie aus `VerlaufDiagrammRechner`): Die Breite meldet
der Browser, das SVG wird nie skaliert, unter 620 px entfallen die Namen. Fallstricke: `<text>` ist in Razor vergeben
(von Hand bauen); ein `@key` muss auch über zwei `foreach` hinweg eindeutig sein, sonst bleibt das SVG beim nächsten
Zeichnen stehen. Ladezeit der Tabelle: #831.

**Import/Export (#807):** Dateien nur über `DateiQuelle`/`DateiZiel` (`Praesentation/Dialoge`). Im Web startet der Download erst beim Schreiben
(`turnierverwaltung.dateiHerunterladen`, kein HTTP-Endpunkt). Tests: `InputFile` meldet seinen Handler erst nach dem Zeichnen an – Dateien
nur über `WebTests/Dateiwahl` setzen, sonst gehen sie verloren.

## CSS

**Bereichsbild (#808):** `Shell/Bereichsbild` zeigt `MainViewModel.AktuellesBereichsbild`; Bilder und App-Symbol sind aus den
WinUi-Assets **eingebettet** (`Bilder/OberflaechenBildEndpunkt`), weil `MapStaticAssets` verlinkte `wwwroot`-Dateien im
Entwicklungsmodus mit 200 und leerem Inhalt ausliefert.

`wwwroot/app.css` lädt MudBlazor in die Kaskadenebene `bibliothek`; ungeschichtete Regeln gewinnen immer. Die Shell ist
deshalb eigenes Markup statt `MudLayout`, setzt jede Eigenschaft selbst und hängt nur an eigenen Klassen. Farben aus dem
Theme (`Oberflaeche/WebTheme.cs`) über `var(--mud-palette-…)`. Schmal (≤ 760 px) stapeln sich Spalten.

## Tests und Fallstricke

- Ende-zu-Ende mit Playwright (echter Serverprozess, headless Chromium, Workflow `web-tests.yml`, #796): `tests/Fussballturnierverwaltung.WebTests/CLAUDE.md`; welches FlaUI-Szenario dort wiederkehrt: `ZUORDNUNG.md` (jeder Bereich füllt seine Zeilen).
- bUnit-Tests in `tests/Fussballturnierverwaltung.Tests/Web/`, Umgebung über `KomponentenUmgebung` (derselbe Graph wie
  die App, `WebUmgebung.Registrieren`).
- `kontext.InvokeAsync(() => x = AsyncMethode())` wartet auf die zurückgegebene Task und hängt, wenn sie auf eine
  Nutzeraktion wartet — Anweisungs-Lambda nehmen. `MudMenuItem` ruft `OnClick` asynchron auf: `await …ClickAsync(new())`.
- Der Vorschau-Server (`.claude/launch.json`, „web“, Port 5099) sperrt die DLLs unter `bin/`: vor einem Testbau stoppen.
