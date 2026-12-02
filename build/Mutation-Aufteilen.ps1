<#
.SYNOPSIS
    Teilt die zu mutierenden Dateien auf mehrere Jobs auf (#753).

.DESCRIPTION
    Jeder Job der Matrix in .github/workflows/mutation-tests.yml holt sich mit -Teil seine Dateien und übergibt die
    Muster an build/Mutation-Ausfuehren.ps1 -Mutieren. Die Dateimenge kommt aus stryker-config.json, damit neue
    Dateien nicht unbemerkt herausfallen. Verteilt wird gierig (größte Datei zuerst auf den bisher leichtesten Teil);
    Gewicht ist die Zahl der Codezeilen als Näherung für die Zahl der Mutanten. Die Aufteilung ist deterministisch.

.PARAMETER Teile
    Anzahl der Jobs (muss zur Matrix im Workflow passen).

.PARAMETER Teil
    Nummer des Jobs (1 … Teile). Gibt die mutate-Muster dieses Jobs aus, eines je Zeile.

.PARAMETER Pruefen
    Prüft, dass die Teile zusammen jede Datei genau einmal enthalten, kein Teil leer ist und jedes Muster nur seine
    Datei trifft. Gibt die Aufteilung als Markdown-Tabelle aus; Exitcode 1 bei einem Verstoß.

.EXAMPLE
    pwsh build/Mutation-Aufteilen.ps1 -Pruefen
.EXAMPLE
    ./build/Mutation-Ausfuehren.ps1 -Mutieren @(./build/Mutation-Aufteilen.ps1 -Teil 3)
#>
param(
    [ValidateRange(1, 20)]
    [int]$Teile = 8,
    [int]$Teil = 0,
    [switch]$Pruefen
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Mutation-Gemeinsam.ps1')

function Get-Gewicht([string]$Datei) {
    @(Get-Content (Join-Path $script:Projektordner $Datei) |
        Where-Object { $_.Trim() -ne '' -and -not $_.TrimStart().StartsWith('//') }).Count
}

# Gierige Verteilung (größte Datei zuerst auf den leichtesten Teil); Gleichstand: kleinste Teilnummer
function Get-Aufteilung([string[]]$Dateien, [int]$Anzahl) {
    $gewichte = $Dateien | ForEach-Object { [pscustomobject]@{ Datei = $_; Gewicht = Get-Gewicht $_ } } |
        Sort-Object @{ Expression = 'Gewicht'; Descending = $true }, Datei

    $jobs = 1..$Anzahl | ForEach-Object {
        [pscustomobject]@{ Teil = $_; Dateien = [System.Collections.Generic.List[string]]::new(); Gewicht = 0 }
    }
    foreach ($eintrag in $gewichte) {
        $leichtester = $jobs | Sort-Object Gewicht, Teil | Select-Object -First 1
        $leichtester.Dateien.Add($eintrag.Datei)
        $leichtester.Gewicht += $eintrag.Gewicht
    }
    $jobs
}

# Das Muster beginnt mit **/, weil Stryker gegen den vollen Pfad prüft
function ConvertTo-Muster([string]$Datei) { "**/$Datei" }

function Get-Verstoesse($Aufteilung, [string[]]$Soll) {
    $verteilt = @($Aufteilung | ForEach-Object { $_.Dateien })
    foreach ($gruppe in $verteilt | Group-Object | Where-Object Count -GT 1) { "Datei in mehreren Teilen: $($gruppe.Name)" }
    foreach ($datei in $Soll | Where-Object { $_ -notin $verteilt }) { "Datei fehlt in allen Teilen: $datei" }
    foreach ($datei in $verteilt | Where-Object { $_ -notin $Soll }) { "Datei gehört nicht zur Auswahl: $datei" }
    foreach ($job in $Aufteilung | Where-Object { $_.Dateien.Count -eq 0 }) { "Teil $($job.Teil) ist leer" }
    $alle = @(Get-ProjektDateien)
    foreach ($datei in $verteilt) {
        foreach ($andere in $alle | Where-Object { $_.EndsWith("/$datei") }) { "Muster für $datei trifft auch $andere" }
    }
}

$soll = @(Get-MutationDateien)
if ($soll.Count -eq 0) { throw 'stryker-config.json wählt keine Datei aus.' }
$aufteilung = @(Get-Aufteilung $soll $Teile)

if ($Pruefen) {
    "$($soll.Count) Dateien auf $Teile Teile"
    ''
    '| Teil | Dateien | Codezeilen |'
    '|---|---|---|'
    foreach ($job in $aufteilung) { "| $($job.Teil) | $($job.Dateien.Count) | $($job.Gewicht) |" }
    $verstoesse = @(Get-Verstoesse $aufteilung $soll)
    if ($verstoesse.Count -gt 0) {
        $verstoesse | ForEach-Object { Write-Host "::error::$_" }
        exit 1
    }
    exit 0
}

if ($Teil -lt 1 -or $Teil -gt $Teile) { throw "-Teil muss zwischen 1 und $Teile liegen (oder -Pruefen angeben)." }
# Eine leere Auswahl würde als „keine eigene Auswahl“ gelten und den vollen Lauf in diesem Job starten
if ($aufteilung[$Teil - 1].Dateien.Count -eq 0) { throw "Teil $Teil von $Teile hat keine Dateien." }
$aufteilung[$Teil - 1].Dateien | ForEach-Object { ConvertTo-Muster $_ }
