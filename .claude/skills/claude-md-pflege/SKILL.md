---
name: claude-md-pflege
description: Wohin neues Wissen gehört und wie eine zu große CLAUDE.md gekürzt wird (Größenwarnung des Commit-Hooks, #711). Nutzen, bevor etwas in eine CLAUDE.md oder MEMORY.md geschrieben wird, und wenn der Hook "CLAUDE.md zu groß" meldet.
---

# CLAUDE.md pflegen

Grenzen (Hook `Commit-Pruefung.ps1` warnt): Root-`CLAUDE.md` und jede Unter-`CLAUDE.md` **≤ 15 KB**, `MEMORY.md` (Nutzer-Memory, jede Sitzung geladen) **≤ ~13 KB**. Quellen: Anthropic-Doku zu Memory (Zeilen/Größe knapp halten; Imports sparen keinen Kontext, weil sie mitgeladen werden); pfadbezogene `.claude/rules` sind laut Berichten fehleranfällig – nicht verwenden.

## Wohin gehört was

| Inhalt | Ort |
|---|---|
| gilt in jeder Sitzung, schichtübergreifend | Root-`CLAUDE.md`, höchstens eine Zeile + Verweis |
| Kernlogik eines Ordners | `CLAUDE.md` neben dem Code (wird beim Anfassen des Ordners geladen) |
| Thema eines Ordners, nur bei Bedarf | Datei daneben (`Thema.md`), in der `CLAUDE.md` mit Stichwort und Verweis genannt |
| wiederkehrendes Verfahren (Schritte) | Skill in `.claude/skills/` |
| Messreihen, Zahlen, Diagnosen | Issue, nicht Doku |
| erzwingbare Regel („nie X“) | Hook oder Prüfskript, nicht nur ein Satz in der Doku |
| Chronik, wer wann was erledigt hat | `project_stand_archiv.md`, nicht in `MEMORY.md` |

## Kürzen (Ablauf)

1. Größen messen: `git ls-files '*CLAUDE.md'` mit Dateigröße.
2. Größten Abschnitt wählen, der nur bei bestimmter Arbeit gebraucht wird. **Erst unverändert verschieben** (eigener Commit), dann straffen (zweiter Commit).
3. An der alten Stelle bleibt ein Verweis mit Auslöser („vor Änderungen an … lesen“).
4. Querverweise in anderen Dateien und Skills suchen (`grep -rn "<Dateiname>"`) und nachziehen.
5. Formulieren: konkret und prüfbar („Dienste stehen in `DienstRegistrierung`“), keine Großbuchstaben-Betonung, keine allgemeinen Ratschläge.
