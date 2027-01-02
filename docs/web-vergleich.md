# Vergleich WinUI ↔ Web (#611 K4, #808)

Stand 23.12.2026, geprüft gegen Menü, Befehlsleiste, Dialoge, Kontextmenüs, Gesten und Tastenkürzel der WinUI-App.

**Spalte „Test“:** Web-Test, der die Funktion belegt. Ohne Zusatz ein Playwright-Test in
`tests/Fussballturnierverwaltung.WebTests`, „bUnit“ liegt in `tests/Fussballturnierverwaltung.Tests/Web`. Die Zuordnung je
FlaUI-Szenario steht in [ZUORDNUNG.md](../tests/Fussballturnierverwaltung.WebTests/ZUORDNUNG.md). Die Logik dahinter ist
in beiden Oberflächen dieselbe (`Praesentation`, `Application`).

## Funktionen

| Bereich | Funktion (WinUI) | Im Web | Test |
|---|---|---|---|
| Rahmen | Menü (Stammdaten, Turniere, Einzelspiel, Import/Export, Administration) | gleich, unter „Administration“ nur „Benutzer“ und „Anmeldeprotokoll“ | `StartUndMenueTests` |
| Rahmen | Befehlsleiste (Neu, Speichern, Abbrechen, Löschen, Zusatzbefehle) | gleich | `RegelwerkeTests`, bUnit `BefehlsMenueTests` |
| Rahmen | Hintergrundbild je Bereich (#269), Spielfeld-Zeichnung im Menü, App-Symbol | gleich, das App-Symbol steht im Browser-Tab | `StartUndMenueTests` |
| Rahmen | Dunkles Design | Knopf „Dunkel“/„Hell“ im Menü, je Browser gemerkt | bUnit `BrowserThemeSpeicherTests` |
| Rahmen | Ladeanzeige, Fehlermeldungen | gleich | bUnit `BefehlsausfuehrungTests`, `SitzungsAblaufTests` |
| Rahmen | Rückfrage bei ungespeicherten Änderungen (Menü, Listenwechsel, „Neu“, Schließen) | Dialog beim Menüwechsel, Listenwechsel und „Neu“, Browser-Rückfrage bei Neuladen und Zurück | `UngespeichertTests`, `UngespeicherteRundenTests`, `ListenwechselEditorTests`, `RegelwerkeSeiteTests` |
| Stammdaten | Mannschaften: Filter, anlegen, bearbeiten, löschen, Wappen, Spielweise | gleich, Wappen per Dateiauswahl des Browsers | `MannschaftenTests` |
| Stammdaten | Länder & Verbände | gleich | `LaenderUndVerbaendeTests` |
| Stammdaten | Regelwerke | gleich | `RegelwerkeTests` |
| Stammdaten | Ranglisten: anlegen, umsortieren (auch Ziehen), Punkte, Suche mit Eingabetaste, Länder, löschen | gleich | `RanglistenTests` |
| Administration | Benutzer: Filter, anlegen, Frist, App-Administrator, Code zeigen, deaktivieren, neuer Code, anonymisieren, löschen, Turniere zuordnen (#847) | gleich, nur für den App-Administrator | `HelferTests`, bUnit `BenutzerSeiteTests` |
| Administration | Anmeldeprotokoll: neueste zuerst, ältere nachladen (#846) | gleich, nur für den App-Administrator | `AnmeldeprotokollTests`, bUnit `AnmeldeprotokollSeiteTests` |
| Turniere | Reiter „Turnierteam“: mehrere Benutzer mit einer Rolle hinzufügen, Rolle ändern, entfernen (#847) | gleich; im Browser vergibt auch die Turnierleitung Zuschauer und Turnierhelfer (#659) | `HelferTests`, `RechteTests` |
| Turniere | Turnierliste und Turnierkopf, Titelverteidiger, Gastgeber, Quoten | gleich | `TurnierkopfTests`, `KontingenteTests` |
| Turniere | Turnierliste und Auswahldialog gruppiert nach Kategorie und Wettbewerb, auf- und zuklappbar (#551) | gleich; im Browser ein ARIA-„tree“ | bUnit `TurniereSeiteTests`, `TurnierAuswahlDialogTests` |
| Turniere | „Aus Vorlage erstellen“ | gleich | `AusVorlageTests` |
| Turniere | Runden, Regeln, Tabellenbereiche, Übergänge mit Vorschlag | gleich; gesperrte Turniere bleiben ansehbar (A1) | `RundenTests`, `RundenFelderTests`, `UebergangsVorschlagTests` |
| Turniere | Vorbelegung: Ziehen, Doppelklick, Entfernen, Abschließen, Zurücksetzen | gleich, anderer Weg zum Entfernen (A2) | `VorbelegungTests` |
| Durchführung | Turnier wählen (Dialog) | gleich | bUnit `TurnierAuswahlDialogTests` |
| Durchführung | Teilnehmerpool und Lostöpfe: Ziehen, Doppelklick, Kontextmenü | Ziehen und Doppelklick gleich, statt Kontextmenü Zielzeile und „×“ (A2) | `AuslosungTests` |
| Durchführung | Auslosung durchführen und zurücksetzen, Paarungen, Gegnermatrix | gleich, Paarungen ohne Blättern (A3) | `AuslosungTests`, bUnit `AuslosungErgebnisTests` |
| Durchführung | Ziehung: TV-Ablauf und von Hand | gleich, zusätzlich Vollbild | `ZiehungTests` |
| Durchführung | Spielplan: Filter, Blättern, Ergebnis eingeben, simulieren, Kontextmenü, Strg+S, Escape, Eingabetaste | gleich, zusätzlich „⋮“ je Zeile | `SpielplanTests` |
| Durchführung | Tabellen, Platzhalter-Vorschau, Schweizer System; Entscheidungsspiel in Liste und Tabelle (#484) | gleich | `SpielplanTests`, bUnit `SpielplanEntscheidungsspielTests` |
| Durchführung | Turnierbaum rundenweise und gesamt, Zoom, Kartenmenü | gleich, andere Bedienung (A4) | `TurnierbaumTests` |
| Durchführung | Simulation mit Spielbericht | gleich | `SimulationTests` |
| Durchführung | Statistik mit Verlaufsdiagramm und Sprüngen | gleich | `StatistikTests` |
| Einzelspiel | Einzelspiel-Simulation, Hin- und Rückspiel | gleich, Suchfeld statt Auswahlliste (A5) | `EinzelspielTests` |
| Import/Export | CSV und JSON, Spielplan-Export | Hoch- und Herunterladen statt Dateidialoge | `ImportExportTests` |

## Nur im Web

| Funktion | Entscheidung |
|---|---|
| Anmeldung (Link, QR-Code, PIN), Abmelden; Menü, Befehle und Eingaben nach der Rolle im Turnier (`RechteTests`) | #658, #659: WinUI läuft auf dem Host und ist immer App-Administrator |

## Vom Nutzer bestätigte Abweichungen

| Nr. | Abweichung | Bestätigt in |
|---|---|---|
| A1 | Gesperrte Turniere: Runden, Regeln und Bereiche ansehbar; K.-o.-Regelwerksfehler am Feld markiert | #816 |
| A2 | „×“, Zielzeile und „Wählen, dann Platz anklicken“ statt Rechtsklick-Menü (Touch und Tastatur) | #800, #801 |
| A3 | Paarungen ohne Blättern (die Seite rollt); Hinweise als Text, Fehler oben, Gegnermatrix rollt seitwärts | #801 |
| A4 | Zoomknöpfe, Hin- und Rückspiel als Abschnitte im Kartenmenü, Anordnung nach Fensterbreite | #804 |
| A5 | Mannschaftssuche (die Wahl bleibt beim Wechsel des Verbandsfilters stehen), „Ohne Regelwerk“ wählbar, Karten ab 320 px | #805 |
| A6 | Weitere Anpassungen für Touch und Handybreite (Umschalter, klebende Ergebnisleiste, Mannschaftsname als Knopf) | #802, #803, #806 |

## Nur in WinUI

| Funktion | Entscheidung |
|---|---|
| Datenbankwartung (Prüfen, Migrationen, Sicherung, Wiederherstellung) | #610 E1: gehört nicht in den Browser |
| Startfenster mit Verbindungsformular, Auswahl und Einrichtung des eigenen Datenbankservers (#52) | #795: der Web-Server liest die Verbindung aus der Konfiguration |
| Seite „Web-Zugang“ und Rückfrage beim Beenden (#52), samt Freigabe im Netz (#843) | die App startet den Web-Server und beendet ihn mit sich; im Browser gibt es nichts zu schalten. Die QR-Codes im Web nennen mit Freigabe den Netznamen |
