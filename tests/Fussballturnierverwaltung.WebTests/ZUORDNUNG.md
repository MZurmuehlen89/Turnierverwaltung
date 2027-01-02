# Zuordnung FlaUI-Szenarien → Web (E3, #796, #611)

**Entscheidung E3 (14.12.2026):** Nicht jedes FlaUI-Szenario wird im Browser wiederholt. Fachlogik prüfen Unit- und
ViewModel-Tests, Playwright prüft die Verdrahtung und wichtige Abläufe. Diese Tabelle führt jede FlaUI-Testdatei
(`tests/Fussballturnierverwaltung.GuiTests/**/*Tests.cs`) mit ihrem Web-Gegenstück oder einer Begründung. Der Schlüssel ist der
**Dateiname**; weicht die Klasse darin ab, steht ihr Name in der Begründung.
Jeder Bereich (#797–#808) füllt **seine** Zeilen: Die Spalte *Art* wechselt von `Bereich #nnn` auf `Playwright` oder
`Unit`, bei einer bewussten Lücke auf `Lücke` mit Begründung.

`ZuordnungstabelleTests` (Unit-Test) liest diese Tabelle und wird rot, wenn eine FlaUI-Klasse fehlt, eine Zeile auf eine
nicht vorhandene Klasse zeigt, ein genanntes Web-Gegenstück keine Testklasse ist oder eine Begründung fehlt.

| Art | Bedeutung |
|---|---|
| `Playwright` | ein Szenario in `tests/Fussballturnierverwaltung.WebTests` (Spalte *Web-Gegenstück*) |
| `Unit` | ein Unit- oder ViewModel-Test in `tests/Fussballturnierverwaltung.Tests` deckt es ab |
| `Bereich #nnn` | der Web-Bereich ist noch nicht gebaut; das Issue entscheidet dort über Playwright, Unit oder Lücke |
| `WinUI-only` | gibt es im Web nicht (z. B. Datenbankwartung, #611 E1) |
| `Lücke` | bewusst nicht wiederholt, mit Begründung |

## FlaUI-Klassen

| FlaUI-Klasse | Web-Gegenstück | Art | Begründung |
|---|---|---|---|
| `AuslosungsAnzeigeTests` | `ZiehungTests` | Playwright | Ziehung von Hand nur mit der Tastatur bis zum Abschluss, TV-Ziehung per Eingabetaste mit „Rest sofort“ und Vollbild, automatische TV-Ziehung einer K.-o.-Runde; jeweils die Spiele in der Datenbank. Alle Rundenformen (Gruppen, Liga, Paarungen mit Freilos, Ligaphase mit Gegnermatrix) prüfen `TvZiehungAnsichtTests` und `HandZiehungAnsichtTests` (bUnit) |
| `AuslosungsNebenwegeTests` | `AuslosungTests.Gruppenphase_TurnierWaehlen_ToepfeFuellen_LosenZuruecksetzenNeuLosen` | Playwright | Zurücksetzen und neu losen ohne doppelte Spiele, Regel-Schalter und ihre Sperre nach dem Abschluss; die Konföderationsverteilung prüft `KonfoederationsverteilungTests`, Handziehung und „Rest sofort anzeigen“ prüft `ZiehungTests` |
| `AuswaertstorUndElfmeterTests` | `SpielplanTests.Rueckspiel_VerlaengerungUndElfmeter_NurMitDerTastatur` | Playwright | Rückspiel mit Verlängerung und Elfmeterschießen nur mit der Tastatur, mit Datenbankprüfung; die Regel selbst prüft `HinRueckspielAblaufTests` |
| `DatenbankSicherungTests` | — | WinUI-only | Datenbankwartung gibt es nur in WinUI (#611 E1): Der Web-Server liest seine Verbindung aus der Konfiguration, eine Sicherung ist Sache des Betriebs |
| `DatenbankwartungTests` | — | WinUI-only | wie `DatenbankSicherungTests`: Datenbankwartung nur in WinUI (#611 E1) |
| `EinrichtungTests` | — | WinUI-only | Startfenster mit Auswahl und Einrichtung des eigenen Datenbankservers (#52): Der Web-Server bekommt seine Verbindung von der App oder aus der Konfiguration und richtet nichts ein |
| `BenutzerTests` | `HelferTests` | Playwright | Anlegen, Zuordnen, Code zeigen und Deaktivieren; die Anmeldung der Helfer gibt es nur im Web |
| `DfbPokalTests` | `VorlagenAuslosungTests` | Unit | Profi- und Amateurtopf, Heimrecht und 2. Runde sind Regeln der Auslosung; die Seite führt sie über denselben Weg aus wie die Szenarien in `AuslosungTests` |
| `EinzelspielSimulationsTests` | `EinzelspielTests.HinUndRueckspiel_GesamtstandIstDieSummeUndDerSiegerStimmt` | Playwright | Einzelspiel (ohne gespeichertes Ergebnis) und Hin- und Rückspiel, dazu fester Seed in zwei Sitzungen und nur mit der Tastatur. Den Untertitel je Begegnung prüft `SpielKopfUntertitelTests`; Gleichstand nach 180 Minuten, Auswärtstorregel und das Verwerfen prüft `EinzelspielSimulationsViewModelTests`, die Reihenfolge der Karten `EinzelspielSeiteTests` (bUnit). Ihre Lage nebeneinander regelt das CSS, sie wird nicht gemessen |
| `EinzelspielVerbandFilterTests` | `EinzelspielSimulationsViewModelTests` | Unit | Die leere Anzeige nach dem Laden ist ein Verhalten der WinUI-ComboBox, die Web-Oberfläche hat es nicht; dass die Optionsliste dieselbe bleibt und der Verband die Mannschaften eingrenzt, prüfen die ViewModel-Tests |
| `EinzelspielWiederholungsspielTests` | `EinzelspielTests.Wiederholungsspiel_PlatzhalterNachDemRemis_DerKnopfSpieltEs` | Playwright | Gesamt-Remis, Platzhalter, Knopf und Sieger bei Hin- und Rückspiel; das Einzelspiel ohne Rückspiel und das Regelwerk ohne Wiederholungsspiel prüft `EinzelspielSeiteTests` (bUnit) |
| `EntscheidungsspielTests` | `SpielplanEntscheidungsspielTests` | Unit | Überschrift in der Spielliste, markierte Plätze und Satz unter der Tabelle (bUnit); Spielliste, Ergebnis und Sätze im Einzelnen prüft `EntscheidungsspielAnzeigeTests`, das Eintragen nutzt die gemeinsame Ergebnisleiste |
| `ErgebnisleisteTests` | `SpielplanTests.SilverGoal_Wiederholungsspiel_UndLos`, `ZweiSitzungen_DasselbeSpielUndDieselbeRunde_MeldenDenKonflikt` | Playwright | Konfliktmeldung (#656) mit zwei Sitzungen; Silver-Goal-Haken und Losentscheid mit Datenbankprüfung und erneutem Öffnen; welche Zeilen die Leiste wann zeigt, prüft `ErgebnisLeisteTests` (bUnit) |
| `FilterAnzeigeTests` | `MannschaftenViewModelTests` | Unit | Die leere Anzeige nach dem Laden ist ein Verhalten der WinUI-ComboBox, die Web-Oberfläche hat es nicht; dass Optionsliste und Wahl erhalten bleiben, prüfen die ViewModel-Tests, für Länder und Ranglisten `LaenderUndVerbaendeViewModelTests` und `RanglistenEintraegeViewModelTests` |
| `GruppenBlaetternTests` | `SpielplanReiterTests` | Unit | Gruppenleiste mit Buchstaben, „Nächste Gruppe“ an der letzten gesperrt, Filter aufheben (bUnit); die Zustände an beiden Enden prüft `SpielplanViewModelTests` |
| `GruppenbezeichnungTests` | `GruppenbezeichnungenTests` | Unit | Nummern bzw. Buchstaben entscheidet die gemeinsame Regel, das Web zeigt die Texte der ViewModels; Gruppenköpfe im Browser prüft `SpielplanTests` |
| `GruppensiegerGegenZweiteTests` | `NationsLeagueAuslosungTests` | Unit | Wer gegen wen spielt, prüft der Unit-Test; das Füllen der Töpfe aus den Gruppentabellen macht das gemeinsame ViewModel |
| `ImportExportTests` | `ImportExportTests.Mannschaften_Herunterladen_Aendern_Hochladen_SchreibtInDieDatenbank` | Playwright | Hoch- und Herunterladen statt Windows-Dateidialoge, mit Datenbankprüfung; dazu fehlerhafte Zeile, Abbruch per Escape und die Downloads von Spielplan und JSON. Den Inhalt Zeichen für Zeichen prüft `ImportExportAusgabeTests` |
| `KlubWmTests` | `AuslosungTests.Teilnehmerpool_KlubWm_TauschSperrtDieAutomatik_FragtBeimVerlassen_UndLost` | Playwright | Pool aus der Vorlage, Verbandsquoten, automatisches Befüllen und Losen; die Verteilung je Verband prüft `VorlagenAuslosungTests` |
| `KoRegelwerkAuswahlTests` | `RundenFelderTests.KoRunde_RundenartwechselSetztEinRegelwerkOhneVerfahrenZurueck` | Playwright | Wechsel auf K.-o. setzt ein Regelwerk ohne Entscheidungsverfahren zurück; die Logik prüft `RundenViewModelTests` |
| `KontingenteTests` | `KontingenteTests` | Playwright | Speichern und erneutes Öffnen der Landes-Quoten, Sprung in den zugeklappten Bereich; Angebot und Rechnung der Zeilen prüft `TurnierQuotenViewModelTests` |
| `LaenderUndVerbaendeTests` | `LaenderUndVerbaendeTests` | Playwright | alle neun Abläufe (Verband anlegen, bearbeiten, Vereinsrangliste, ohne Namen, löschen, mit Land; Land anlegen, bearbeiten, löschen) mit Datenbankprüfung; Zustände und Reiter prüft `LaenderUndVerbaendeSeiteTests` als bUnit-Test |
| `LigaTests` | `SpielplanTests.ZweiSitzungen_SpeichernGleichzeitig_NeuladenZeigtFremdeAenderungen` | Playwright | Liga-Runde wiederholt geladen, „Alle Spieltage“ zeigt jedes Spiel; 380 Spiele misst `SpielplanMessungTests`, die Saison selbst prüft `LigaSaisonTests` |
| `ListenwechselTests` | `ListenwechselEditorTests` | Unit | Ohne Eingabe fragt kein Listenwechsel: In WinUI könnte eine ComboBox beim Füllen zurückschreiben, das gibt es im Browser nicht; die Rückfrage selbst prüfen die ViewModel-Tests, den Rücksprung der Web-Liste `RegelwerkeSeiteTests` |
| `MannschaftsPflegeTests` | `MannschaftenTests` | Playwright | alle fünf Abläufe (anlegen, bearbeiten, Feldmarkierung, löschen mit Rückfrage, Spielweise übernehmen und wählen) mit Datenbankprüfung, dazu das Wappen per Dateiauswahl; Zustände, Filter und Regler prüft `MannschaftenSeiteTests` als bUnit-Test |
| `MenueAuswahlTests` | `StartUndMenueTests` | Playwright | `JederMenueEintrag_ZeigtSeiteOderHinweis_NieDieFehleranzeige` prüft, dass der geklickte Eintrag aktiv wird; weitere Einträge kommen mit den Bereichs-Issues ins Menü und damit in diesen Test |
| `NachSetzlisteTests` | `NationsLeagueAuslosungTests` | Unit | Die Setzregel prüft der Unit-Test; die TV-Ziehung zeigt die Gruppen in der Reihenfolge des ViewModels (`TvZiehungAnsichtTests`) |
| `NavigationSmokeTests` | `StartUndMenueTests` | Playwright | jeder Menüeintrag öffnet seine Seite oder zeigt den Hinweis, nie die Fehleranzeige |
| `PaarungenBlaetternTests` | — | Lücke | Das Web blättert nicht: Es zeigt alle Paarungen in umbrechenden Spalten und die Seite rollt (#801); die Anzeige prüft `AuslosungErgebnisTests` als bUnit-Test |
| `PlatzhalterVorschauTests` | `SpielplanTests.PlatzhalterVorschau_ZeigtDenTabellenersten_OhneEingabefelder` | Playwright | Vorschau ein und aus, das Platzhalter-Spiel hat keine Eingabefelder |
| `PunkteuebernahmeFormularTests` | `RundenFelderTests.Punkteuebernahme_AusDerVorlage_WirdUmgestelltGespeichertUndBleibtNachDemNeuLaden` | Playwright | Auswahl „Punkteübernahme“ im Rundenformular umstellen, speichern, neu laden |
| `PunktevortragTabelleTests` | `SpielplanTests.Punktevortrag_StehtNachDerVorrundeInDerTabelleDerEndrunde` | Playwright | Spalte „Vortrag“ nach gespielter Vorrunde |
| `RanglistenPflegeTests` | `RanglistenTests` | Playwright | alle acht Abläufe (anlegen über die Suchbox, umsortieren und entfernen, Punkte, in der Liste suchen, Abschnitte, Pokalsieger, Länder-Rangliste, löschen) mit Datenbankprüfung, dazu das Ziehen mit der Maus; Regeln prüfen `RanglistenViewModelTests` und `RanglistenEintraegeViewModelTests`, Zustände und Tastatur die bUnit-Tests der Seite und ihrer Bausteine |
| `RegelwerkePflegeTests` | `RegelwerkeTests` | Playwright | Anlegen, Speichern, Neuladen, Löschen mit Datenbankprüfung; Hinweistexte und Live-Prüfung des Punktesystems prüft `RegelwerkeViewModelTests` als ViewModel-Test |
| `RundenVonHandTests` | `RundenTests` | Playwright | Runden anlegen, entfernen, speichern; Sprünge aus der Meldungsleiste; Tabellenbereich und Übergangsregel bleiben erhalten |
| `SchweizerSystemTests` | `SpielplanTests.SchweizerSystem_NaechsterSpieltagErstWennAllesGespielt` | Playwright | Nächster Spieltag erst nach allen Ergebnissen, bis zur letzten Runde |
| `SimulierenVariantenTests` | `SpielplanTests.Kontextmenue_EingebenSimulierenLoeschenMitRueckfrageZurFolgerunde` | Playwright | Runde über die Befehlsleiste, einzelnes Spiel über das Menü. Welche Spiele Spieltag, Gruppe und Auswahl treffen, prüft `LigaSaisonTests`; die Einträge der Befehlsleiste sind dieselben wie in WinUI |
| `SpielKontextmenueLoeschenTests` | `SpielplanTests.Kontextmenue_EingebenSimulierenLoeschenMitRueckfrageZurFolgerunde` | Playwright | Rückfrage mit Hinweis auf die Folgerunde, abgelehnt und bestätigt |
| `SpielKontextmenueTests` | `SpielplanTests.Kontextmenue_EingebenSimulierenLoeschenMitRueckfrageZurFolgerunde` | Playwright | Rechtsklick, „⋮“ und Menütaste, „Ergebnis eingeben“ setzt den Cursor; Einträge und Sperrgründe prüft `SpielplanMenueTests` (bUnit). „Spielverlauf ansehen“ öffnet den Reiter Simulation (`SimulationTests`); „Statistik von …“ öffnet genau diese Mannschaft (`SpielplanMenueTests`), den Sprung aus der Tabelle und zurück prüft `SpielplanTests` |
| `SpielKopfAnzeigeTests` | — | WinUI-only | liest Anzeigetexte aus dem FlaUI-Seitenobjekt, ohne laufende App; ein Web-Gegenstück gibt es nicht |
| `SpielberichtTests` | `SimulationTests.Sprung_AusMenueUndBefehlsleiste_ZeigtGenauDasSpiel_AnsehenSimuliertNicht` | Playwright | Tore der Zeitleiste ergeben den Stand, Zeitstrahl und Zeitleiste zeigen dieselben Ereignisse, Ansehen simuliert nicht neu; „Turnierspiel simulieren“ mit abgelehnter und bestätigter Rückfrage prüft `SimulationTests` ebenfalls. Welche Spiele die Statistik „Großchancen“ zählt, prüft `StatistikBerechnungTests`, ihre Fußnote `StatistikReiterTests` (bUnit) |
| `SpielstandTests` | — | WinUI-only | liest Anzeigetexte aus dem FlaUI-Seitenobjekt, ohne laufende App; ein Web-Gegenstück gibt es nicht |
| `StartfensterTests` | `WebStartProzessTests` | Unit | Das Startfenster mit Verbindungsformular gibt es im Web nicht (#795): Bei fehlender oder falscher Verbindung beendet sich der Server mit Meldung und Exit-Code 1, das prüft der Prozess-Test |
| `StatistikAuswertungenTests` | `StatistikTests.Auswertungen_UndImTabellenverlaufStimmtDasDiagrammMitDerTabelle` | Playwright | Auswertungen wechseln, Diagrammplatz gleich Tabelle darunter; welche Mannschaften Gesamt, Heim und Auswärts führen, prüft `StatistikAuswertungenKonsistenzTests`, den offenen Turniersieger und die Darstellung jeder Auswertung prüfen die `Statistik…Tests` (bUnit) |
| `TeilnehmerauswahlTests` | `VorlagenAuslosungTests` | Unit | Datei der Klasse `KontingentBefuellenTests`: welche Vereine das Kontingent in die Töpfe bringt; das automatische Befüllen im Browser zeigt `AuslosungTests` |
| `TeilnehmerpoolTests` | `AuslosungTests.Teilnehmerpool_KlubWm_TauschSperrtDieAutomatik_FragtBeimVerlassen_UndLost` | Playwright | Tausch per Doppelklick und Zielzeile, Sperre der Automatik, Rückfrage beim Verlassen; Quoten-Filter und „Neu vorbelegen“ prüft `TeilnehmerpoolViewModelTests` |
| `TopfLigaTests` | `AuslosungTests.Ligaphase_ConferenceLeague_ZeigtGegnerMatrixMitTeamFokus` | Playwright | Ligaphase auslosen mit Gegnermatrix und Team-Fokus (Conference League, ohne eigene Rangliste lösbar); die Regeln auch der Champions League prüft `VorlagenAuslosungTests` |
| `TopfregelTests` | `RundenFelderTests.Topfregel_GesperrtOhneRangliste_DritteRegelBrauchtLaenderRangliste` | Playwright | Sperre ohne Standard-Rangliste und Zusatzfelder der Meister-Regel |
| `TurnierAblaufTests` | `TurnierAblaufTests.MiniTurnier_VomAnlegenBisZumSieger_OhneFehler` | Playwright | aus Vorlage anlegen, Runde für Runde auslosen und simulieren bis zum Sieger in beiden Ansichten des Baums, 16 Ergebnisse in der Datenbank; die Fachinvarianten prüft `GruppenUndKoAblaufTests` |
| `TurnierVonHandAblaufTests` | `GruppenUndKoAblaufTests` | Unit | Ablauf und Vorbelegung des Halbfinales sind Fachlogik; im Browser legen `RundenTests` Turniere von Hand an, `VorbelegungTests` belegen vor, `TurnierAblaufTests` spielt am Stück |
| `TurnierbaumPlatzDreiTests` | `TurnierbaumTests.Rundenweise_Blaettern_UndSpielUmPlatzDreiZwischenHalbfinaleUndFinale` | Playwright | gemessene Kartenmitten: Platz 3 mittig zwischen den Halbfinals, Finale auf seiner Höhe, Blättern hin und zurück |
| `TurnierkopfVonHandTests` | `TurnierkopfTests` | Playwright | Pflichtfelder und Speichern, Feldfehler mit Sprung, Titelverteidiger, Löschen mit Rückfrage, je mit Datenbankprüfung; die Regeln prüft `TurnierkopfViewModelTests`, die Zustände `TurniereSeiteTests` als bUnit-Test |
| `UebergangsVorschlagTests` | `UebergangsVorschlagTests` | Playwright | dieselben vier Abläufe; Texte und Optionen prüft `UebergangsVorschlagViewModelTests` |
| `VerbindungAbbrechenTests` | — | WinUI-only | Karte „Verbindung“ der Datenbankwartung (#611 E1); im Web gibt es kein Verbindungsformular |
| `VorbelegungVonHandTests` | `VorbelegungTests` | Playwright | Setzen per Ziehen, Doppelklick und Klick, Entfernen, Abschließen mit Datenbankprüfung, Zurücksetzen; die Regeln des Platzierens prüft `VorbelegungViewModelTests` |
| `WebZugangTests` | — | WinUI-only | Der Schalter „Web-Zugang“ und die Rückfrage beim Beenden gehören zur App, die den Web-Server startet (#52); im Web warnt der Browser vor dem Schließen (#794) |
| `WiederholungsspielTests` | `SpielplanTests.SilverGoal_Wiederholungsspiel_UndLos` | Playwright | torgleiches Wiederholungsspiel, dann Los; die Eingabezeilen prüft `ErgebnisLeisteTests` (bUnit) |

## Nur im Web (ohne FlaUI-Gegenstück)

Diese Szenarien gibt es nur im Browser; die Tabelle oben wertet sie nicht aus.

| Web-Test | Prüft |
|---|---|
| `ZweiSitzungenTests` | zwei Browser-Kontexte sind getrennte Sitzungen (#611 K2) |
| `UngespeichertTests` | Rückfrage beim Menüwechsel, `beforeunload` bei Neuladen und Zurück (#611 K3) |
| `UngespeicherteRundenTests` | Speichern im Turnierkopf lässt ungespeicherte Runden stehen, Turnier- und Menüwechsel fragen nach (#820); die WinUI prüft `RundenVonHandTests` |
| `VerbindungsabbruchTests` | Anzeige „Verbindung“ bei Abbruch des WebSockets, Eingabe bleibt erhalten (#611 K3) |
