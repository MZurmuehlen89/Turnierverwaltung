# PostToolUse-Hook: Wird ein Meilenstein geschlossen („gh api … milestones/<n> … state=closed“), ist eine Phase zu Ende –
# dann die Anweisungstexte auf veraltete Angaben und Widersprüche prüfen lassen. Das Audit schlägt nur vor.
# Ein Schließen über die GitHub-Webseite sieht der Hook nicht.

. "$PSScriptRoot/Hook-Gemeinsam.ps1"

$eingabe = Lies-HookEingabe
$befehl = Befehl-Aus $eingabe
# „gh api“ als eigener Befehl, nicht als Zitat in einem Kommentar; die Liste „milestones?state=closed“ zählt nicht
if ($befehl -notmatch '(?m)(^|[;&|(])\s*gh\s+api\b') { exit 0 }
if ($befehl -notmatch 'milestones/\d+') { exit 0 }
if ($befehl -notmatch 'state["'']?\s*[=:]\s*["'']?closed') { exit 0 }

Melde-AnClaude ("Meilenstein geschlossen, Phase zu Ende – jetzt die Anweisungstexte prüfen:`n" +
    "Skill `"claude-api`" mit den Argumenten `"prompt-audit`" starten. Nur Bericht und Änderungsvorschlag, nichts ohne " +
    "Zustimmung des Nutzers ändern. Issue-Verweise (#…) belegen das Warum und bleiben.")
exit 2
