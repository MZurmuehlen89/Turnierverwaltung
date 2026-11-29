<#
.SYNOPSIS
    Teilt die GUI-Testklassen nach gemessener Laufzeit auf mehrere Jobs auf (#732).

.DESCRIPTION
    Die GUI-Tests laufen seriell auf einem Desktop (Maus, Fenster). Mehr Tempo gibt es nur über mehrere Runner:
    Jeder Job der Matrix in .github/workflows/gui-tests.yml holt sich seinen Anteil mit -Teil und übergibt die
    Ausgabe an build/GuiTests-Ausfuehren.ps1 (xunit: -class A -class B …).

    Verteilt wird gierig (längste Klasse zuerst auf den bisher leersten Job). Die Laufzeit je Klasse steht in
    build/gui-laufzeiten.json (Summe der Testdauern aus einem Lauf); dazu kommt eine Pauschale für den App-Start je
    Klasse (class fixture). Klassen ohne Eintrag zählen mit dem Median. Die Aufteilung ist deterministisch: gleiche
    Quelle und gleiche Datei ergeben in jedem Job dieselbe Verteilung.

.PARAMETER Teile
    Anzahl der Jobs (muss zur Matrix im Workflow passen; build/GuiTests-Auswerten.ps1 -Abgleich meldet Abweichungen).

.PARAMETER Teil
    Nummer des Jobs (1 … Teile). Gibt die xunit-Argumente dieses Jobs aus.

.PARAMETER Uebersicht
    Gibt die Aufteilung als Markdown-Tabelle aus (Klassen und erwartete Sekunden je Job).

.PARAMETER Aktualisieren
    Ordner mit TRX-Dateien eines Laufs: schreibt build/gui-laufzeiten.json neu. Nach größeren Änderungen an den
    Tests aufrufen (z. B. mit den heruntergeladenen Artefakten gh run download <id> -n gui-tests-1 …).

.EXAMPLE
    pwsh build/GuiTests-Aufteilen.ps1 -Teil 2
.EXAMPLE
    pwsh build/GuiTests-Aufteilen.ps1 -Uebersicht
#>
param(
    [ValidateRange(1, 16)]
    [int]$Teile = 6,
    [int]$Teil = 0,
    [switch]$Uebersicht,
    [string]$Aktualisieren
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'GuiTests-Gemeinsam.ps1')

$laufzeitDatei = Join-Path $PSScriptRoot 'gui-laufzeiten.json'
# Gemessen am Lauf vom 29.11.2026: 188 s Überhang zwischen den Tests bei 48 Klassen ≈ 4 s je Klasse
$STARTPAUSCHALE_SEKUNDEN = 4

function Get-Laufzeiten {
    if (-not (Test-Path $laufzeitDatei)) { return @{} }
    Get-Content $laufzeitDatei -Raw | ConvertFrom-Json -AsHashtable
}

function Get-Median([double[]]$Werte) {
    if ($Werte.Count -eq 0) { return 10 }
    $sortiert = $Werte | Sort-Object
    $sortiert[[math]::Floor($sortiert.Count / 2)]
}

# Gierige Verteilung (längste Klasse zuerst auf den leersten Job); Gleichstand: kleinste Jobnummer
function Get-Aufteilung([string[]]$Klassen, [hashtable]$Laufzeiten, [int]$Anzahl) {
    $standard = Get-Median ([double[]]@($Laufzeiten.Values))
    $gewichte = $Klassen | ForEach-Object {
        $sekunden = if ($Laufzeiten.ContainsKey($_)) { $Laufzeiten[$_] } else { $standard }
        [pscustomobject]@{ Klasse = $_; Gewicht = $sekunden + $STARTPAUSCHALE_SEKUNDEN }
    } | Sort-Object @{ Expression = 'Gewicht'; Descending = $true }, Klasse

    $jobs = 1..$Anzahl | ForEach-Object { [pscustomobject]@{ Teil = $_; Klassen = [System.Collections.Generic.List[string]]::new(); Sekunden = 0.0 } }
    foreach ($eintrag in $gewichte) {
        $leerster = $jobs | Sort-Object Sekunden, Teil | Select-Object -First 1
        $leerster.Klassen.Add($eintrag.Klasse)
        $leerster.Sekunden += $eintrag.Gewicht
    }
    $jobs
}

function Write-Laufzeiten([string]$Ordner) {
    $ergebnisse = Read-GuiTrx (Get-ChildItem $Ordner -Filter *.trx -Recurse).FullName
    $summen = [ordered]@{}
    foreach ($gruppe in $ergebnisse | Group-Object Klasse | Sort-Object Name) {
        $summen[$gruppe.Name] = [math]::Round(($gruppe.Group | Measure-Object Sekunden -Sum).Sum, 1)
    }
    $summen | ConvertTo-Json | Set-Content $laufzeitDatei -Encoding utf8
    "Laufzeiten von $($summen.Count) Klassen nach $laufzeitDatei geschrieben."
}

if ($Aktualisieren) {
    Write-Laufzeiten $Aktualisieren
    return
}

$aufteilung = @(Get-Aufteilung @(Get-GuiTestKlassen) (Get-Laufzeiten) $Teile)

if ($Uebersicht) {
    '| Teil | Klassen | erwartet (s) |'
    '|---|---|---|'
    foreach ($job in $aufteilung) { "| $($job.Teil) | $($job.Klassen.Count) | $([math]::Round($job.Sekunden)) |" }
    return
}

if ($Teil -lt 1 -or $Teil -gt $Teile) { throw "-Teil muss zwischen 1 und $Teile liegen (oder -Uebersicht / -Aktualisieren angeben)." }
$anteil = $aufteilung[$Teil - 1].Klassen
# Ein leerer Anteil würde im Workflow als „kein Filter“ gelten und den Komplettlauf in diesem Job starten
if ($anteil.Count -eq 0) { throw "Teil $Teil von $Teile hat keine Testklassen (Klassenzahl: $(@(Get-GuiTestKlassen).Count))." }
($anteil | ForEach-Object { "-class $script:Namensraum.$_" }) -join ' '
