---
name: issue-start
description: Start eines Issues ("mach #…", "weiter mit #…", "#123"): Modell- und Effort-Empfehlung ansagen und warten, Grobplan, Sperr-/Aktualitätsprüfung, Kriterien anlegen. Zuerst nutzen, bevor Code gelesen oder geändert wird.
---

# Issue-Start

Auslöser: der Nutzer nennt ein Issue. Reihenfolge einhalten.

1. **Issue lesen** (`gh issue view <nr>`), noch keinen Code.
2. **Erste Nachricht, ungefragt:** empfohlenes Modell mit Einzeiler-Begründung (aus `## Grobplan`) + Effort + Wechselanweisung ("jetzt Opus + `/clear`, Start mit …"). Dann **warten** — kein Code, kein `Edit`, kein sed vor der Bestätigung. Der Nutzer stellt das Modell selbst um.
   - Modelle: **Sonnet** (`simple`, Doku/Chore, Dependabot-Minor, Seed-Nachträge, Muster-Kopie), **Opus plant → Sonnet setzt um** (`medium`/`hard` mit planbarem Weg; Opus schreibt einen eigenständigen `## Plan` ins Issue), **Opus** (Bug mit unklarer Ursache, `thema: code-qualitaet`, Simulations-/Rundenlogik, Turnierbaum/EF-Mehrphasen, Konzept-/Designfragen, Major-Updates).
   - **Effort:** Standard **Medium**; **High** nur bei `aufwand: hard` oder einer roten Messung zur Deutung.
   - Fehlt `## Grobplan`: erst ergänzen (mit Empfehlung), dann ansagen.
3. **Jeder spätere Wechsel wird vorab angesagt** (Plan fertig → Sonnet; Sonnet hängt zweimal oder rote Messung → sofort Opus; Opus-Frage beantwortet → zurück zu Sonnet), immer mit Angabe, ob mit oder ohne `/clear`. Läuft die Arbeit im richtigen Modell weiter, keine Modellfrage. Das verwendete Modell kommt in den Schlusskommentar.
4. **Sperr-/Aktualitätsprüfung:** `blocked-by` prüfen (Blocker auch dann melden, wenn er irrelevant scheint; hart vs. weich benennen); bei älteren Issues aktuellen Code gegen die Beschreibung prüfen, bei Abweichung mit dem Nutzer abstimmen. Prio-Label muss gesetzt sein, sonst nicht bearbeiten.
   - **Bug-Issue:** zusätzlich die Erreichbarkeit prüfen (Abschnitt unten), bevor Kriterien oder Code entstehen. Steht im Issue schon `## Erreichbarkeit`, nur gegen den aktuellen Code bestätigen. Lohnt die Umsetzung danach nicht: anhalten und dem Nutzer vorlegen (schließen, parken oder trotzdem umsetzen).
5. **Offene Dependabot-PRs** ansehen (`gh pr list --author app/dependabot`), Ablauf: Skill `dependabot-prs`.
6. **`## Kriterien`** in den Issue-Body schreiben, **bevor** Code entsteht (K1, K2 … mit Test je Kriterium; bei `hard` zusammen mit dem Plan-Recap). Inhalt je Typ: Tabelle unten. Bei `hard` zusätzlich **Plan-Recap** vorlegen (Konzept, Schichten/Dateien, Reihenfolge) und bei sichtbarer UI-Änderung ein klickbares Mockup; erst nach Bestätigung codieren.
7. Beim Anlegen neuer Issues: Titel-Präfix `Bug:`/`Feature:`/`Verbesserung:`, Labels Typ + Aufwand (selbst eingeschätzt) + Prio, Phase (Meilenstein, außer `prio: parked`), `## Grobplan` mit `Modell-Empfehlung`. **Bug:** vor dem Anlegen die Erreichbarkeit prüfen und als `## Erreichbarkeit` in den Body schreiben; lohnt die Umsetzung nicht, erst mit dem Nutzer klären, ob überhaupt ein Issue entsteht. Issue-Nummern nie raten — erst `gh issue create`.

## Nebenfunde und Ursachenforschung

Regel des Nutzers (28.12.2026). Ein **Nebenfund** ist ein Fehler, der bei anderer Arbeit auffällt.

1. **Erst das Issue, dann untersuchen.** So greift die Modellempfehlung aus Schritt 2, bevor Zeit hineinfließt.
2. **Wackelnde Tests, verschluckte Eingaben und Zeitfehler gelten von vornherein als „Ursache unklar“** → Opus.
3. **Höchstens 10–15 Minuten bis zur belegten Ursache.** Danach anhalten: Stand ins Issue (was belegt, was ausgeschlossen ist) und dem Nutzer vorlegen, mit Vorschlag (Modellwechsel, feinerer Test, parken). Kein Kandidaten-Fix, um die Zeit zu halten.

Damit die Zeit reicht, auf der **kleinsten Ebene** nachstellen, die den Fehler zeigt: ViewModel-Test (Abfrage anhalten mit `AngehalteneAbfrage`) vor Web-Test (späte Antworten mit `LangsameVerbindung`) vor gezieltem GUI-Lauf (`ci/<nr>-gegenprobe`, rund 4 Min. je Runde). Nie den ganzen Testsatz laufen lassen, um eine Vermutung zu prüfen.

## Erreichbarkeit eines Bugs

Gilt für bestehende Bug-Issues (beim Start), neue Bug-Einträge (vor dem Anlegen) und Funde aus Review oder Messung, bevor sie behoben werden.

1. **Von Hand auslösbar, per Maus und per Tastatur?** Beide Wege einzeln prüfen: Die Tastatur ist oft schneller (Pfeiltasten, Eingabetaste, Strg+S, gehaltene Taste, vorab getippte Folge).
2. **Zeitfenster gegen Hand:** Ladezeit und Reaktionszeit der Oberfläche und die menschliche Reaktions- und Bewegungszeit einrechnen. Sagen, was gemessen und was geschätzt ist. Per Automation nachgestellt belegt keine Handbedienung.
3. **Aufwand und Schaden:** Wie viele Zeilen, sind die Änderungen schon bekannt? Was passiert schlimmstenfalls (sichtbar und zurücknehmbar oder Datenverlust)?

Umsetzen ergibt Sinn, wenn der Fehler trotz Punkt 2 erreichbar ist **oder** der Aufwand gering ist (wenige Zeilen, Änderung bekannt). Sonst entscheidet der Nutzer; bei drohendem Datenverlust das ausdrücklich dazusagen. Ergebnis in zwei bis drei Zeilen: Maus, Tastatur, Aufwand/Schaden, Empfehlung.

## Kriterien je Issue-Typ

| Issue-Typ | Kriterien |
|---|---|
| Feature mit UI | Given/When/Then inkl. Zustände *davor/dazwischen* (Platzhalter, noch nicht ausgelost, Altdaten, leere Runden); Test je Kriterium, Unit-Tests lokal rot belegen, GUI-Gegenprobe auf Wegwerf-Branch `ci/<nr>-gegenprobe` (#591) **nur gezielt**: Push startet keinen Komplettlauf, stattdessen `gh workflow run gui-tests.yml --ref ci/<nr>-gegenprobe -f xunit_argumente="-class Fussballturnierverwaltung.GuiTests.<Klasse>"` (~3–4 Min.). **Laufzeit (#732):** Fachlogik gehört in einen Unit-Test (Application/Domain), Zustandslogik eines ViewModels in einen ViewModel-Test (`ViewModelUmgebung`, #782), das GUI-Szenario prüft nur die Verdrahtung; Ausgangszustand per `app.Aufbau` (`Szenarioaufbau`, #780) bzw. Seed statt per Klick; ein Szenario bleibt unter dem Zeitbudget von 30 s (Job „Abgleich“ zählt Überschreitungen), sonst Begründung im Kriterium |
| Feature ohne UI / Verbesserung | Given/When/Then, Unit-Test je Kriterium |
| Bug | Reproduktion (given/when → falsches Ergebnis), erwartetes Verhalten, Ursache belegt (keine Kandidaten-Fixes), Regressionstest vor dem Fix rot |
| Refactoring | Zielstruktur benannt; Verhalten unverändert (bestehende Tests grün ohne Änderung); Messwerte vorher/nachher (Komplexität, Zeilen) |
| Performance | Messwert vorher, Zielwert, Messwert nachher (im Issue) |
| Doku / Chore | was danach wo liegt |

Bei `simple` reichen ein bis zwei Zeilen. Ein während der Arbeit gefundenes Kriterium wird nachgetragen und als *nachgetragen* markiert.
