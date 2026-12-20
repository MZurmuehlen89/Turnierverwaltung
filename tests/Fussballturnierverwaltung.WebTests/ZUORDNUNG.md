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
| `AuswaertstorUndElfmeterTests` | — | Bereich #803 | Ergebnisse von Hand eintragen; die Regel selbst prüft `HinRueckspielAblaufTests` als Unit-Test |
| `DatenbankSicherungTests` | — | WinUI-only | Datenbankwartung gibt es nur in WinUI (#611 E1): Der Web-Server liest seine Verbindung aus der Konfiguration, eine Sicherung ist Sache des Betriebs |
| `DatenbankwartungTests` | — | WinUI-only | wie `DatenbankSicherungTests`: Datenbankwartung nur in WinUI (#611 E1) |
| `DfbPokalTests` | `VorlagenAuslosungTests` | Unit | Profi- und Amateurtopf, Heimrecht und 2. Runde sind Regeln der Auslosung; die Seite führt sie über denselben Weg aus wie die Szenarien in `AuslosungTests` |
| `EinzelspielSimulationsTests` | — | Bereich #805 | freie Einzelspiel-Simulation |
| `EinzelspielWiederholungsspielTests` | — | Bereich #805 | Wiederholungsspiel der Einzelspiel-Simulation |
| `ErgebnisleisteTests` | — | Bereich #803 | Ergebnis-Leiste unter der Spielliste |
| `GruppenBlaetternTests` | — | Bereich #803 | Gruppen im Spielplan durchblättern |
| `GruppenbezeichnungTests` | — | Bereich #803 | Gruppenbezeichnungen in Tabellen und Spielplan |
| `GruppensiegerGegenZweiteTests` | `NationsLeagueAuslosungTests` | Unit | Wer gegen wen spielt, prüft der Unit-Test; das Füllen der Töpfe aus den Gruppentabellen macht das gemeinsame ViewModel |
| `ImportExportTests` | — | Bereich #807 | Hoch- und Herunterladen statt Windows-Dateidialoge |
| `KlubWmTests` | `AuslosungTests.Teilnehmerpool_KlubWm_TauschSperrtDieAutomatik_FragtBeimVerlassen_UndLost` | Playwright | Pool aus der Vorlage, Verbandsquoten, automatisches Befüllen und Losen; die Verteilung je Verband prüft `VorlagenAuslosungTests` |
| `KoRegelwerkAuswahlTests` | `RundenFelderTests.KoRunde_RundenartwechselSetztEinRegelwerkOhneVerfahrenZurueck` | Playwright | Wechsel auf K.-o. setzt ein Regelwerk ohne Entscheidungsverfahren zurück; die Logik prüft `RundenViewModelTests` |
| `KontingenteTests` | `KontingenteTests` | Playwright | Speichern und erneutes Öffnen der Landes-Quoten, Sprung in den zugeklappten Bereich; Angebot und Rechnung der Zeilen prüft `TurnierQuotenViewModelTests` |
| `LaenderUndVerbaendeTests` | `LaenderUndVerbaendeTests` | Playwright | alle neun Abläufe (Verband anlegen, bearbeiten, Vereinsrangliste, ohne Namen, löschen, mit Land; Land anlegen, bearbeiten, löschen) mit Datenbankprüfung; Zustände und Reiter prüft `LaenderUndVerbaendeSeiteTests` als bUnit-Test |
| `LigaTests` | — | Bereich #803 | Rundenart Liga mit Hin- und Rückrunde im Spielplan |
| `MannschaftsPflegeTests` | `MannschaftenTests` | Playwright | alle fünf Abläufe (anlegen, bearbeiten, Feldmarkierung, löschen mit Rückfrage, Spielweise übernehmen und wählen) mit Datenbankprüfung, dazu das Wappen per Dateiauswahl; Zustände, Filter und Regler prüft `MannschaftenSeiteTests` als bUnit-Test |
| `MenueAuswahlTests` | `StartUndMenueTests` | Playwright | `JederMenueEintrag_ZeigtSeiteOderHinweis_NieDieFehleranzeige` prüft, dass der geklickte Eintrag aktiv wird; weitere Einträge kommen mit den Bereichs-Issues ins Menü und damit in diesen Test |
| `NachSetzlisteTests` | `NationsLeagueAuslosungTests` | Unit | Die Setzregel prüft der Unit-Test; die TV-Ziehung zeigt die Gruppen in der Reihenfolge des ViewModels (`TvZiehungAnsichtTests`) |
| `NavigationSmokeTests` | `StartUndMenueTests` | Playwright | jeder Menüeintrag öffnet seine Seite oder zeigt den Hinweis, nie die Fehleranzeige |
| `PaarungenBlaetternTests` | — | Lücke | Das Web blättert nicht: Es zeigt alle Paarungen in umbrechenden Spalten und die Seite rollt (#801); die Anzeige prüft `AuslosungErgebnisTests` als bUnit-Test |
| `PlatzhalterVorschauTests` | — | Bereich #803 | Platzhalter-Vorschau im Spielplan |
| `PunkteuebernahmeFormularTests` | `RundenFelderTests.Punkteuebernahme_AusDerVorlage_WirdUmgestelltGespeichertUndBleibtNachDemNeuLaden` | Playwright | Auswahl „Punkteübernahme“ im Rundenformular umstellen, speichern, neu laden |
| `PunktevortragTabelleTests` | — | Bereich #803 | Spalte „Vortrag“ der Tabelle |
| `RanglistenPflegeTests` | `RanglistenTests` | Playwright | alle acht Abläufe (anlegen über die Suchbox, umsortieren und entfernen, Punkte, in der Liste suchen, Abschnitte, Pokalsieger, Länder-Rangliste, löschen) mit Datenbankprüfung, dazu das Ziehen mit der Maus; Regeln prüfen `RanglistenViewModelTests` und `RanglistenEintraegeViewModelTests`, Zustände und Tastatur die bUnit-Tests der Seite und ihrer Bausteine |
| `RegelwerkePflegeTests` | `RegelwerkeTests` | Playwright | Anlegen, Speichern, Neuladen, Löschen mit Datenbankprüfung; Hinweistexte und Live-Prüfung des Punktesystems prüft `RegelwerkeViewModelTests` als ViewModel-Test |
| `RundenVonHandTests` | `RundenTests` | Playwright | Runden anlegen, entfernen, speichern; Sprünge aus der Meldungsleiste; Tabellenbereich und Übergangsregel bleiben erhalten |
| `SchweizerSystemTests` | — | Bereich #803 | Schweizer System im Spielplan |
| `SimulierenVariantenTests` | — | Bereich #805 | Menüs „Simulieren“ und „Zurücksetzen“ im Spielplan; die Mengen prüft `LigaSaisonTests` |
| `SpielKontextmenueLoeschenTests` | — | Bereich #803 | „Ergebnis löschen“ im Spielmenü |
| `SpielKontextmenueTests` | — | Bereich #803 | Rechtsklick auf ein Spiel der Spielliste |
| `SpielKopfAnzeigeTests` | — | WinUI-only | liest Anzeigetexte aus dem FlaUI-Seitenobjekt, ohne laufende App; ein Web-Gegenstück gibt es nicht |
| `SpielberichtTests` | — | Bereich #805 | Spielbericht und Spielverlauf |
| `SpielstandTests` | — | WinUI-only | liest Anzeigetexte aus dem FlaUI-Seitenobjekt, ohne laufende App; ein Web-Gegenstück gibt es nicht |
| `StartfensterTests` | `WebStartProzessTests` | Unit | Das Startfenster mit Verbindungsformular gibt es im Web nicht (#795): Bei fehlender oder falscher Verbindung beendet sich der Server mit Meldung und Exit-Code 1, das prüft der Prozess-Test |
| `StatistikAuswertungenTests` | — | Bereich #806 | Auswertungen der Statistik |
| `TeilnehmerauswahlTests` | `VorlagenAuslosungTests` | Unit | Datei der Klasse `KontingentBefuellenTests`: welche Vereine das Kontingent in die Töpfe bringt; das automatische Befüllen im Browser zeigt `AuslosungTests` |
| `TeilnehmerpoolTests` | `AuslosungTests.Teilnehmerpool_KlubWm_TauschSperrtDieAutomatik_FragtBeimVerlassen_UndLost` | Playwright | Tausch per Doppelklick und Zielzeile, Sperre der Automatik, Rückfrage beim Verlassen; Quoten-Filter und „Neu vorbelegen“ prüft `TeilnehmerpoolViewModelTests` |
| `TopfLigaTests` | `AuslosungTests.Ligaphase_ConferenceLeague_ZeigtGegnerMatrixMitTeamFokus` | Playwright | Ligaphase auslosen mit Gegnermatrix und Team-Fokus (Conference League, ohne eigene Rangliste lösbar); die Regeln auch der Champions League prüft `VorlagenAuslosungTests` |
| `TopfregelTests` | `RundenFelderTests.Topfregel_GesperrtOhneRangliste_DritteRegelBrauchtLaenderRangliste` | Playwright | Sperre ohne Standard-Rangliste und Zusatzfelder der Meister-Regel |
| `TurnierAblaufTests` | — | Bereich #808 | Kernablauf am Stück: anlegen, auslosen, simulieren, Spielplan und Turnierbaum |
| `TurnierVonHandAblaufTests` | — | Bereich #808 | Turnier von Hand aufbauen, auslosen und spielen, am Stück |
| `TurnierbaumPlatzDreiTests` | — | Bereich #804 | Spiel um Platz 3 in der rundenweisen Ansicht |
| `TurnierkopfVonHandTests` | `TurnierkopfTests` | Playwright | Pflichtfelder und Speichern, Feldfehler mit Sprung, Titelverteidiger, Löschen mit Rückfrage, je mit Datenbankprüfung; die Regeln prüft `TurnierkopfViewModelTests`, die Zustände `TurniereSeiteTests` als bUnit-Test |
| `UebergangsVorschlagTests` | `UebergangsVorschlagTests` | Playwright | dieselben vier Abläufe; Texte und Optionen prüft `UebergangsVorschlagViewModelTests` |
| `VerbindungAbbrechenTests` | — | WinUI-only | Karte „Verbindung“ der Datenbankwartung (#611 E1); im Web gibt es kein Verbindungsformular |
| `VorbelegungVonHandTests` | `VorbelegungTests` | Playwright | Setzen per Ziehen, Doppelklick und Klick, Entfernen, Abschließen mit Datenbankprüfung, Zurücksetzen; die Regeln des Platzierens prüft `VorbelegungViewModelTests` |
| `WiederholungsspielTests` | — | Bereich #803 | Wiederholungsspiel von Hand eingeben |

## Nur im Web (ohne FlaUI-Gegenstück)

Diese Szenarien gibt es nur im Browser; die Tabelle oben wertet sie nicht aus.

| Web-Test | Prüft |
|---|---|
| `ZweiSitzungenTests` | zwei Browser-Kontexte sind getrennte Sitzungen (#611 K2) |
| `UngespeichertTests` | Rückfrage beim Menüwechsel, `beforeunload` bei Neuladen und Zurück (#611 K3) |
| `UngespeicherteRundenTests` | Speichern im Turnierkopf lässt ungespeicherte Runden stehen, Turnier- und Menüwechsel fragen nach (#820); die WinUI prüft `RundenVonHandTests` |
| `VerbindungsabbruchTests` | Anzeige „Verbindung“ bei Abbruch des WebSockets, Eingabe bleibt erhalten (#611 K3) |
