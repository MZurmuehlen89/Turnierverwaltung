<#
.SYNOPSIS
    Fasst TRX-Ergebnisse der GUI-Tests als Markdown zusammen und prüft, dass jede Testklasse genau einmal lief (#732).

.DESCRIPTION
    Ausgabe: Zeiten je TRX-Datei (Testzeit, Wanduhr von erstem Start bis letztem Ende, Überhang für App-Starts),
    die 10 langsamsten Tests und Klassen. Die Wanduhr des Gesamtlaufs ist die längste Spanne einer Datei (Jobs laufen
    parallel). Mit -Abgleich wird zusätzlich geprüft, dass jede Klasse im Quelltext in genau einer Datei Ergebnisse hat
    und keine unbekannte Klasse vorkommt (Exitcode 1 sonst) – so fällt eine falsche Aufteilung auf.

.PARAMETER Ordner
    Ordner mit den TRX-Dateien (wird rekursiv durchsucht).

.PARAMETER Zeitbudget
    Sekunden je GUI-Test, über denen ein Test als „über dem Zeitbudget“ gezählt wird (Standard 30).

.PARAMETER Abgleich
    Vollständigkeit und Eindeutigkeit der Klassen prüfen (nur bei Komplettlauf sinnvoll).

.EXAMPLE
    pwsh build/GuiTests-Auswerten.ps1 -Ordner TestResults -Abgleich
#>
param(
    [Parameter(Mandatory)]
    [string]$Ordner,
    [switch]$Abgleich,
    # Zeitbudget je GUI-Szenario in Sekunden (#732): Tests darüber werden gezählt; neue Szenarien bleiben darunter
    # oder werden begründet (Skill issue-start)
    [int]$Zeitbudget = 30
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'GuiTests-Gemeinsam.ps1')

function Write-Zusammenfassung($Ergebnisse) {
    $jobs = foreach ($datei in $Ergebnisse | Group-Object Datei | Sort-Object Name) {
        $testzeit = ($datei.Group | Measure-Object Sekunden -Sum).Sum
        $wanduhr = (($datei.Group.Ende | Measure-Object -Maximum).Maximum - ($datei.Group.Start | Measure-Object -Minimum).Minimum).TotalSeconds
        [pscustomobject]@{ Datei = $datei.Name; Tests = $datei.Count; Testzeit = $testzeit; Wanduhr = $wanduhr }
    }
    $laengste = ($jobs | Measure-Object Wanduhr -Maximum).Maximum
    '### Laufzeiten der GUI-Tests'
    ''
    '| Datei | Tests | Testzeit (s) | Wanduhr (s) | Überhang (s) |'
    '|---|---|---|---|---|'
    $jobs | ForEach-Object { "| $($_.Datei) | $($_.Tests) | $([math]::Round($_.Testzeit)) | $([math]::Round($_.Wanduhr)) | $([math]::Round($_.Wanduhr - $_.Testzeit)) |" }
    ''
    "Längste Wanduhr eines Jobs: **$([math]::Round($laengste)) s** · Tests gesamt: $(@($Ergebnisse).Count)"
    ''
    '| Langsamste Tests | s |'
    '|---|---|'
    $Ergebnisse | Sort-Object Sekunden -Descending | Select-Object -First 10 | ForEach-Object {
        "| $(($_.Test -replace "^$([regex]::Escape($script:Namensraum))\.", '') -replace '\|', '\|') | $([math]::Round($_.Sekunden)) |"
    }
    $ueber = @($Ergebnisse | Where-Object Sekunden -gt $Zeitbudget)
    $ueberSumme = ($ueber | Measure-Object Sekunden -Sum).Sum
    ''
    "Über dem Zeitbudget von $Zeitbudget s: **$($ueber.Count) Test(s), $([math]::Round($ueberSumme)) s** von $([math]::Round(($Ergebnisse | Measure-Object Sekunden -Sum).Sum)) s"
    ''
    '| Langsamste Klassen | s |'
    '|---|---|'
    $Ergebnisse | Group-Object Klasse | ForEach-Object {
        [pscustomobject]@{ Klasse = $_.Name; Sekunden = ($_.Group | Measure-Object Sekunden -Sum).Sum }
    } | Sort-Object Sekunden -Descending | Select-Object -First 10 | ForEach-Object { "| $($_.Klasse) | $([math]::Round($_.Sekunden)) |" }
}

function Get-AbgleichFehler($Quelle, $Ergebnisse) {
    $dateienJeKlasse = @{}
    foreach ($gruppe in $Ergebnisse | Group-Object Klasse) { $dateienJeKlasse[$gruppe.Name] = @($gruppe.Group.Datei | Sort-Object -Unique) }

    $Quelle | Where-Object { -not $dateienJeKlasse.ContainsKey($_) } | ForEach-Object { "Klasse ohne Ergebnis (nicht gelaufen): $_" }
    $dateienJeKlasse.Keys | Where-Object { $_ -notin $Quelle } | ForEach-Object { "Klasse im Ergebnis, aber nicht im Quelltext gefunden: $_" }
    $dateienJeKlasse.Keys | Where-Object { $dateienJeKlasse[$_].Count -gt 1 } | ForEach-Object { "Klasse in mehreren Jobs gelaufen: $_ ($($dateienJeKlasse[$_] -join ', '))" }
}

$dateien = (Get-ChildItem $Ordner -Filter *.trx -Recurse).FullName
if (-not $dateien) { throw "Keine TRX-Dateien unter $Ordner gefunden." }
$ergebnisse = @(Read-GuiTrx $dateien)

Write-Zusammenfassung $ergebnisse
if ($Abgleich) {
    $quelle = @(Get-GuiTestKlassen)
    $fehler = @(Get-AbgleichFehler $quelle $ergebnisse)
    ''
    if ($fehler.Count -eq 0) { "Abgleich: alle $($quelle.Count) Klassen liefen genau einmal."; return }
    '**Abgleich fehlgeschlagen:**'
    $fehler | ForEach-Object { "- $_" }
    exit 1
}
