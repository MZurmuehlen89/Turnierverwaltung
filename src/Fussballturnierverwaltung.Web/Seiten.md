# Web — Bausteine und Seiten

Ergänzt `CLAUDE.md` in diesem Ordner: Fallstricke je Baustein und Seite (#797–#807).

**Bilder (#797):** nie als data-URI im Markup, sondern `<Bild>` → `/bild/{sha256-base64url}` (`Bilder/BildAblage` Singleton mit Anmelde-Zählung je `<Bild>` (#814): Ein `/bild/…` gilt nur, solange eine Komponente das Bild angemeldet hält, `BildEndpunkt`, unbegrenzt cachebar). Auswahl per `IDialogService.BilddateiWaehlenAsync` (`DateiAuswahlDialog`, `InputFile`, Grenze 10 MB). Weitere Bausteine: `Regler`, `KnopfGruppe<T>` (radiogroup, Pfeiltasten), `Reiter`, `AuswahlFeld<T>`; **#798:** `SuchAuswahl` (ARIA-Combobox über `MannschaftsfilterViewModel`, höchstens 100 Vorschläge), `MarkierListe<T>` (`role=grid`, Mehrfachmarkierung per Klick/Strg/Umschalt/Tastatur, Ziehen; die Markierung gehört der Seite), `OptionalesZahlFeld` (leer = null), `DatumFeld` (`type=date`); `TextFeld`/`OptionalesZahlFeld` haben `ElementId` und `BezeichnungVerborgen` für Tabellenzeilen; das Spielfeld-Symbol zeichnet die Geometrie aus `Praesentation/Anzeige` (WinUI Canvas, Web SVG). **Lange Listen:** `AuswahlListe` virtualisiert ab 100 Einträgen (`Virtualize`, feste Zeilenhöhe 38 px); Tests müssen die Zeile erst per Suche eingrenzen, nicht per Locator hoffen (Messung: `WEBTESTS_MESSUNG=1`, `MannschaftenMessungTests`).

**Turnierliste (#551):** Seite und Dialog zeigen `TurnierTabKoordinator.Gruppenliste` mit `TurnierZeile`; `AuswahlListe` wird mit `Stufe`/`Aufklappen` zum ARIA-„tree“ (`treeitem`, Tests suchen nicht nach `option`). Welches Turnier gezeigt wird, entscheidet die Gruppenliste, nie die Komponente.

**Turniere (#799):** `Klappbereich` mit `ImDom` (geschlossenen Inhalt mit `hidden` rendern: nötig, wenn Felder darin melden oder Sprungziel sind) und `Fehleranzahl` im Kopf. `MeldungsLeiste` mit `SprungKontext` als `CascadingValue` um das Formular: `FeldRahmen` meldet sich selbst an und öffnet seinen Klappbereich vor dem Fokus. Ein Unterbereich mit eigenem ViewModel und Zeilenlisten wird eine eigene `VmKomponente` (`TurnierQuoten`), sonst reicht die Beobachtung nicht bis zu den Zeilen. „Aus Vorlage“: `Shell/AusVorlageDialog`.

**Runden (#816):** Gesperrt (Turnier läuft) wird **je Bereich** per `<fieldset disabled>`, nicht je Feld und nicht ums ganze Formular: Klappbereiche und Regelauswahl bleiben bedienbar. Zeigt ein Formular nur einen Teil der gemeldeten Felder (gewählte Runde, offene Regel), bekommt `MeldungsLeiste` `SprungVorbereiten`: Es wählt zuerst, die Leiste gibt dann das Zeichnen frei (`Task.Yield`) und sucht die Meldung neu (die Prüfung legt neue Instanzen an). Ein Feld nimmt mehrere Meldungsschlüssel mit Komma (`Feld="PlatzierungVon,PlatzierungBis"`). `HakenFeld` bindet mit `@bind:get/@bind:set`, damit ein vom ViewModel abgelehnter Haken zurückspringt. Zeilen mit eigenem ViewModel (`RegelZeile`) sind eigene `VmKomponente`n.

**Konfliktmeldung (#656):** `KonfliktMeldung` zeigt das `KonfliktViewModel` des Bereichs. Ihr Knopf verschwindet beim Klick,
darum geht der Fokus vorher auf `Fokusziel` (Standard: gewählter Reiter der Seite).

**Vorbelegung (#800):** Gezogen wird ein Objekt in der Komponente, der Browser trägt keine Daten. `AuswahlListe` bietet wahlweise `Aktiviert` (Doppelklick/Eingabetaste) und `ZiehenBeginnt`/`ZiehenEndet` (Zeilen dann `data-ziehbar`); ein Ablageziel trägt `data-ablage`, das JS setzt beim Überfahren `data-ablage-aktiv` ohne Weg zum Server (kein Klassenwechsel, Klassen verwaltet Blazor). Vor Neuladen/Schließen warnt `MainViewModel.WarntVorSchliessen` = ungespeichert **oder** `IVerlierbareEingaben` (Eingaben mit eigener Rückfrage, die nicht als „Ungespeichert“ angezeigt werden). Listen wie `Gruppen`/`KoPaarungen` beobachtet der `VmBeobachter` nicht; neu gezeichnet wird, weil jeder Zug `BelegungVollstaendig` meldet.

**Auslosung (#801):** Seite `Seiten/Turnierdurchfuehrung/`. `MarkierListe` mit `Aktiviert`, `ZiehenBeginnt`/`AufListeGelegt`; mit `Zeilenhoehe` baut sie ab 100 Einträgen nur die
sichtbaren Zeilen (nur ohne Trennband). Messung `AuslosungMessungTests` (`@key` und `content-visibility` brachten nichts). Markiert ist immer nur in einer von mehreren Listen (die Ansicht hält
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
  gewählte Zeile darüber). Die Fokus-Liste baut ab 100 Spielen nur sichtbare Zeilen zu 28 px (`SpielplanMessungTests`); `sichtbarMachen` rollt dann die Seite statt der Liste. Die Gesamtliste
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
vorhandenen** `role=status` angesagt. Der Reiter lädt bei jedem Turnier- und Reiterwechsel mit.

**Statistik (#806):** `StatistikReiter` zeigt, was das `StatistikViewModel` liefert. Die Auswertungsliste ist fest, das
Sperren ihrer Einträge sieht nur eine `Beobachtungsgruppe`; alle Mannschaftsnamen teilen ein `StatistikMannschaftsMenue`.
**Verlaufsdiagramm** (`Anzeige/VerlaufDiagramm`, eigenes SVG, Geometrie aus `VerlaufDiagrammRechner`): Die Breite meldet
der Browser, das SVG wird nie skaliert, unter 620 px entfallen die Namen. Fallstricke: `<text>` ist in Razor vergeben
(von Hand bauen); ein `@key` muss auch über zwei `foreach` hinweg eindeutig sein, sonst bleibt das SVG beim nächsten
Zeichnen stehen. Ladezeit der Tabelle: #831.

**Import/Export (#807):** Dateien nur über `DateiQuelle`/`DateiZiel` (`Praesentation/Dialoge`). Im Web startet der Download erst beim Schreiben
(`turnierverwaltung.dateiHerunterladen`, kein HTTP-Endpunkt). Tests: `InputFile` meldet seinen Handler erst nach dem Zeichnen an – Dateien
nur über `WebTests/Dateiwahl` setzen, sonst gehen sie verloren.
