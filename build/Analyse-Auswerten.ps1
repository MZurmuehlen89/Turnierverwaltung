<#
.SYNOPSIS
    Wertet die SARIF-Befunde der statischen Codeanalyse aus (#498).
.DESCRIPTION
    Liest analyse/*.sarif (vom letzten Build geschrieben) und zählt die Befunde je Regel. Mit -Regel werden die
    Fundstellen einzelner Regeln aufgelistet. Unterdrückte Befunde (#pragma, SuppressMessage) zählen nicht mit;
    doppelte Einträge aus mehreren Zielplattformen eines Projekts werden zusammengefasst. Fehlen in einer Datei die
    Sonar- oder Roslynator-Regeln, nennt das Skript Projekt und Gruppe und endet mit Exitcode 1 (#745).
.EXAMPLE
    ./build/Analyse-Auswerten.ps1
    ./build/Analyse-Auswerten.ps1 -Regel S3776,S138
    ./build/Analyse-Auswerten.ps1 -MitHinweisen
#>
param(
    [string[]] $Regel,
    # Auch Befunde der Stufe "note" (suggestion) zählen, nicht nur Warnungen
    [switch] $MitHinweisen,
    # Nur Befunde in Dateien, die gegenüber diesem Git-Stand geändert sind (Review, #732), z. B. -Seit main;
    # dazu immer die Befunde ohne Fundstelle (#600)
    [string] $Seit
)

[Console]::OutputEncoding = [Text.Encoding]::UTF8

# Über "pwsh -File" kommt eine Komma-Liste als ein einziger String an
$Regel = $Regel -split ',' | Where-Object { $_ }
$wurzel = Split-Path $PSScriptRoot -Parent
$dateien = Get-ChildItem (Join-Path $wurzel 'analyse') -Filter *.sarif -ErrorAction SilentlyContinue
if (-not $dateien) { Write-Error 'Keine SARIF-Dateien unter analyse/ – erst bauen.'; exit 1 }

# Regelgruppen, die jede Analysedatei enthalten muss (#745). Fehlt eine, lief der Build ohne diese Analyzer, und
# „keine Befunde“ hieße nichts. Gezählt werden die Regeln, nicht die Befunde: Auch eine vollständige Analyse kann
# ohne Befund sein.
$ERWARTETE_REGELGRUPPEN = [ordered]@{ Sonar = '^S\d+$'; Roslynator = '^RCS\d+$' }

function Get-FehlendeRegelgruppen($sarif) {
    $regeln = @($sarif.runs | ForEach-Object { $_.tool.driver.rules } | ForEach-Object { $_.id })
    $ERWARTETE_REGELGRUPPEN.Keys | Where-Object {
        $muster = $ERWARTETE_REGELGRUPPEN[$_]
        -not ($regeln | Where-Object { $_ -match $muster } | Select-Object -First 1)
    }
}

$unvollstaendig = [System.Collections.Generic.List[string]]::new()
$befunde = foreach ($datei in $dateien) {
    $sarif = Get-Content $datei.FullName -Raw -Encoding utf8 | ConvertFrom-Json
    $fehlend = @(Get-FehlendeRegelgruppen $sarif)
    if ($fehlend) { $unvollstaendig.Add("$($datei.BaseName): ohne $($fehlend -join ' und ')") }
    foreach ($lauf in $sarif.runs) {
        foreach ($r in $lauf.results) {
            if ($r.suppressions) { continue }
            $stufe = if ($r.level) { $r.level } else { 'warning' }
            if (-not $MitHinweisen -and $stufe -ne 'warning' -and $stufe -ne 'error') { continue }
            # Befunde zum ganzen Build haben keine Fundstelle, z. B. MultipleGlobalAnalyzerKeys oder AD0001 (Regel
            # abgestürzt, etwa S138 bei einer Schwelle unter 2, #600)
            $ort = @($r.locations)[0].physicalLocation
            $pfad = if ($ort) { ([uri]$ort.artifactLocation.uri).LocalPath.Replace("$wurzel\", '') } else { '' }
            [pscustomobject]@{
                Regel   = $r.ruleId
                Stufe   = $stufe
                Datei   = $pfad
                Zeile   = $ort.region.startLine
                # Ohne Fundstelle sagt nur das Projekt, wo der Befund entstand; es hält gleiche Meldungen auseinander
                Stelle  = if ($pfad) { "${pfad}:$($ort.region.startLine)" } else { "(ohne Fundstelle: $($datei.BaseName))" }
                Meldung = $r.message.text
            }
        }
    }
}
$befunde = $befunde | Sort-Object Regel, Datei, Zeile, Stelle, Meldung -Unique

if ($Seit) {
    $geaendert = @(git -C $wurzel diff --name-only $Seit) | ForEach-Object { $_.Replace('/', '\') }
    # Ohne Fundstelle immer zeigen: Solche Befunde heißen meist, dass die Analyse nicht vollständig greift (#600)
    $befunde = $befunde | Where-Object { -not $_.Datei -or $_.Datei -in $geaendert }
}

if ($Regel -or $Seit) {
    $treffer = if ($Regel) { $befunde | Where-Object Regel -in $Regel } else { $befunde }
    $treffer | ForEach-Object { '{0,-8} {1}  {2}' -f $_.Regel, $_.Stelle, $_.Meldung }
}
else {
    $befunde | Group-Object Regel, Stufe | Sort-Object Count -Descending |
        ForEach-Object { '{0,5}  {1}' -f $_.Count, $_.Name }
    '{0,5}  gesamt' -f @($befunde).Count
}

# Nach der Ausgabe und unabhängig von -Regel/-Seit: Eine Auswertung ohne diese Regeln darf nicht wie „nichts zu tun“
# aussehen. Abhilfe ist ein Build mit Restore (#745).
if ($unvollstaendig.Count) {
    $unvollstaendig | ForEach-Object { Write-Warning "Analyse unvollständig – $_" }
    Write-Warning 'Abhilfe: dotnet build Fussballturnierverwaltung.slnx (mit Restore), danach erneut auswerten.'
    exit 1
}
