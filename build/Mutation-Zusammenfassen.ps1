<#
.SYNOPSIS
    Fasst die Teilberichte eines Mutationslaufs zusammen (#753).

.DESCRIPTION
    Sucht unter -Ordner nach Läufen von build/Mutation-Ausfuehren.ps1 (je ein Ordner mit reports/mutation-report.json,
    stryker-konsole.log und lauf.json) und gibt eine Markdown-Zusammenfassung aus: Anzahl je Status, Score aus den
    Summen (nicht aus Mittelwerten), dasselbe je Bereich, Dauer je Teil und die Warnzeichen für verfälschte Läufe
    (siehe tests/Fussballturnierverwaltung.Tests/Mutationstests.md).

    Exitcode 1: weniger oder mehr Berichte als erwartet, eine Datei in mehreren Teilen oder eine mutierte Datei, die
    laut stryker-config.json nicht dazugehört. Warnzeichen ändern den Exitcode nicht.

.PARAMETER Ordner
    Ordner mit den Teilberichten (auch ein einzelner lokaler Lauf).

.PARAMETER Teile
    Erwartete Anzahl der Berichte.

.PARAMETER Mutieren
    Muster eines gezielten Laufs (#758, wie bei build/Mutation-Ausfuehren.ps1 -Mutieren): Dann zählen nur die davon
    getroffenen Dateien als Auswahl, und der Bericht nennt den Hinweis zum Vergleich mit lokalen Läufen.

.EXAMPLE
    pwsh build/Mutation-Zusammenfassen.ps1 -Ordner artifacts/stryker/20261202_101545
#>
param(
    [Parameter(Mandatory)]
    [string]$Ordner,
    [int]$Teile = 1,
    [string[]]$Mutieren
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Mutation-Gemeinsam.ps1')

$STATUS = 'Killed', 'Timeout', 'Survived', 'NoCoverage', 'CompileError', 'Ignored', 'Pending', 'RuntimeError'
$TIMEOUT_WARNANTEIL = 5.0
# Grund, mit dem Stryker Mutanten außerhalb der Auswahl als Ignored in den Bericht schreibt
$AUSSERHALB_DER_AUSWAHL = 'Removed by mutate filter'

function Read-Teil([IO.FileInfo]$Bericht) {
    $lauf = $Bericht.Directory.Parent
    $inhalt = Get-Content $Bericht.FullName -Raw | ConvertFrom-Json -AsHashtable
    $mutanten = foreach ($datei in $inhalt.files.Keys) {
        $pfad = ConvertTo-ProjektPfad $datei
        foreach ($mutant in $inhalt.files[$datei].mutants) {
            # Sonst gilt eine Datei als mutiert, die nur gefilterte Mutanten hat (FachdienstRegistrierung.cs, #780)
            if ($mutant.statusReason -eq $AUSSERHALB_DER_AUSWAHL) { continue }
            [pscustomobject]@{ Datei = $pfad; Bereich = $pfad.Split('/')[0]; Status = $mutant.status }
        }
    }
    $angaben = Join-Path $lauf.FullName 'lauf.json'
    $protokoll = Join-Path $lauf.FullName 'stryker-konsole.log'
    [pscustomobject]@{
        Name     = $lauf.Name
        Mutanten = @($mutanten)
        Minuten  = if (Test-Path $angaben) { (Get-Content $angaben -Raw | ConvertFrom-Json).Minuten } else { $null }
        Dubious  = if (Test-Path $protokoll) { @(Select-String -Path $protokoll -Pattern 'dubious').Count } else { $null }
    }
}

function Get-Zahl($Mutanten, [string]$Status) { @($Mutanten | Where-Object Status -EQ $Status).Count }

# Score = erkannt / bewertet; $null, wenn nichts bewertet wurde
function Get-Score($Mutanten) {
    $erkannt = (Get-Zahl $Mutanten 'Killed') + (Get-Zahl $Mutanten 'Timeout')
    $bewertet = $erkannt + (Get-Zahl $Mutanten 'Survived') + (Get-Zahl $Mutanten 'NoCoverage')
    if ($bewertet -eq 0) { return $null }
    [math]::Round(100.0 * $erkannt / $bewertet, 2)
}

function Format-StatusTabelle($Mutanten) {
    "| Bereich | $($STATUS -join ' | ') | Score |"
    "|---|$('---|' * ($STATUS.Count + 1))"
    $gruppen = @($Mutanten | Group-Object Bereich | Sort-Object Name |
        ForEach-Object { [pscustomobject]@{ Name = $_.Name; Mutanten = $_.Group } })
    $gruppen += [pscustomobject]@{ Name = '**Gesamt**'; Mutanten = $Mutanten }
    foreach ($gruppe in $gruppen) {
        $zahlen = $STATUS | ForEach-Object { Get-Zahl $gruppe.Mutanten $_ }
        "| $($gruppe.Name) | $($zahlen -join ' | ') | $(Get-Score $gruppe.Mutanten) % |"
    }
}

function Format-TeilTabelle($Laeufe) {
    '| Teil | Mutanten | Dauer (min) |'
    '|---|---|---|'
    foreach ($lauf in $Laeufe) { "| $($lauf.Name) | $($lauf.Mutanten.Count) | $($lauf.Minuten) |" }
}

# Verstöße, die den Lauf unbrauchbar machen
function Get-Fehler($Laeufe, [int]$Erwartet, [string[]]$Soll) {
    if ($Laeufe.Count -ne $Erwartet) { "Unvollständig: $($Laeufe.Count) von $Erwartet Teilberichten vorhanden." }
    $jeDatei = $Laeufe | ForEach-Object {
        $name = $_.Name
        $_.Mutanten | Select-Object -ExpandProperty Datei -Unique |
            ForEach-Object { [pscustomobject]@{ Datei = $_; Teil = $name } }
    }
    foreach ($gruppe in $jeDatei | Group-Object Datei | Where-Object Count -GT 1) {
        "Datei doppelt mutiert: $($gruppe.Name) ($($gruppe.Group.Teil -join ', '))"
    }
    # Nicht $jeDatei.Datei: ohne Mutanten käme dabei ein $null durch die Pipeline
    foreach ($datei in $jeDatei | ForEach-Object Datei | Sort-Object -Unique | Where-Object { $_ -notin $Soll }) {
        "Datei mutiert, die nicht zur Auswahl gehört: $datei"
    }
}

function Get-Warnzeichen($Laeufe, $Mutanten) {
    foreach ($lauf in $Laeufe) {
        if ($null -eq $lauf.Dubious) { "$($lauf.Name): kein Konsolenprotokoll, Dubious nicht prüfbar." }
        elseif ($lauf.Dubious -gt 0) { "$($lauf.Name): $($lauf.Dubious) Zeile(n) mit ``Dubious`` im Protokoll." }
    }
    if ((Get-Zahl $Mutanten 'Survived') -eq 0) { '0 Survived: typisch für einen verfälschten Lauf.' }
    $erkannt = (Get-Zahl $Mutanten 'Killed') + (Get-Zahl $Mutanten 'Timeout')
    $timeouts = Get-Zahl $Mutanten 'Timeout'
    if ($erkannt -gt 0 -and 100.0 * $timeouts / $erkannt -gt $TIMEOUT_WARNANTEIL) {
        "Viele Timeouts: $timeouts von $erkannt erkannten Mutanten (über $TIMEOUT_WARNANTEIL %)."
    }
    foreach ($status in 'Pending', 'RuntimeError') {
        $zahl = Get-Zahl $Mutanten $status
        if ($zahl -gt 0) { "$zahl Mutant(en) mit Status ``$status`` (nicht im Score)." }
    }
}

$laeufe = @(Get-ChildItem $Ordner -Filter mutation-report.json -Recurse -File |
    ForEach-Object { Read-Teil $_ } | Sort-Object Name)
$mutanten = @($laeufe | ForEach-Object { $_.Mutanten })
$soll = @(Get-MutationDateien -Muster $Mutieren)
$fehler = @(Get-Fehler $laeufe $Teile $soll)
$warnungen = @(Get-Warnzeichen $laeufe $mutanten)
# Nicht zwingend ein Fehler (Schnittstellen und reine Datentypen haben keine Mutanten), bei -Seit oder -Mutieren normal
$ohne = @($soll | Where-Object { $_ -notin $mutanten.Datei })

'## Mutationslauf'
''
if ($Mutieren) {
    "Gezielter Lauf auf: $($soll -join ', ')"
    ''
    # K4 aus #758: Einzelne Mutanten können je nach Betriebssystem anders ausgehen (Linux auf GitHub, Windows lokal)
    '> Auf GitHub läuft Linux; ein lokaler Lauf unter Windows kann bei einzelnen Mutanten abweichen (#755).'
    ''
}
if ($fehler.Count -gt 0) {
    '### Fehler'
    ''
    $fehler | ForEach-Object { "- $_" }
    ''
}
'### Warnzeichen'
''
if ($warnungen.Count -gt 0) { $warnungen | ForEach-Object { "- $_" } } else { 'keine' }
''
'### Status je Bereich'
''
Format-StatusTabelle $mutanten
''
'### Teile'
''
Format-TeilTabelle $laeufe
''
"<details><summary>$($ohne.Count) von $($soll.Count) ausgewählten Dateien ohne Mutanten</summary>"
''
$ohne | ForEach-Object { "- $_" }
''
'</details>'

if ($fehler.Count -gt 0) { exit 1 }
exit 0
