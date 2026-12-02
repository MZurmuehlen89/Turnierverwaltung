<#
.SYNOPSIS
    Teilt die zu mutierenden Dateien auf mehrere Jobs auf (#753).

.DESCRIPTION
    Jeder Job der Matrix in .github/workflows/mutation-tests.yml holt sich mit -Teil seine Dateien und übergibt die
    Muster an build/Mutation-Ausfuehren.ps1 -Mutieren. Die Dateimenge kommt aus stryker-config.json, damit neue
    Dateien nicht unbemerkt herausfallen. Verteilt wird gierig (schwerste Datei zuerst auf den bisher leichtesten Teil).
    Gewicht ist die Zahl der Testausführungen je Datei (Summe von coveredBy über die getesteten Mutanten) laut
    build/mutation-gewichte.json; sie erklärt die Laufzeit weit besser als die Dateigröße. Dateien ohne Eintrag werden
    aus ihren Codezeilen und dem Median der Ausführungen je Codezeile geschätzt. Die Aufteilung ist deterministisch.

.PARAMETER Teile
    Anzahl der Jobs (muss zur Matrix im Workflow passen). Bei -Aktualisieren die erwartete Zahl der Berichte.

.PARAMETER Teil
    Nummer des Jobs (1 … Teile). Gibt die mutate-Muster dieses Jobs aus, eines je Zeile.

.PARAMETER Pruefen
    Prüft, dass die Teile zusammen jede Datei genau einmal enthalten, kein Teil leer ist und jedes Muster nur seine
    Datei trifft. Gibt die Aufteilung als Markdown-Tabelle aus; Exitcode 1 bei einem Verstoß.

.PARAMETER Aktualisieren
    Ordner mit den Teilberichten eines vollen Laufs: schreibt build/mutation-gewichte.json neu. Nach einem Volllauf
    aufrufen (Artefakte: gh run download <id> -p 'mutation-teil-*' -D <Ordner>).

.EXAMPLE
    pwsh build/Mutation-Aufteilen.ps1 -Aktualisieren artifacts/teile
.EXAMPLE
    pwsh build/Mutation-Aufteilen.ps1 -Pruefen
.EXAMPLE
    ./build/Mutation-Ausfuehren.ps1 -Mutieren @(./build/Mutation-Aufteilen.ps1 -Teil 3)
#>
param(
    [ValidateRange(1, 20)]
    [int]$Teile = 8,
    [int]$Teil = 0,
    [switch]$Pruefen,
    [string]$Aktualisieren
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Mutation-Gemeinsam.ps1')

$gewichtDatei = Join-Path $PSScriptRoot 'mutation-gewichte.json'
# Stati, bei denen Stryker die abdeckenden Tests tatsächlich ausgeführt hat
$STATUS_GETESTET = 'Killed', 'Survived', 'Timeout', 'RuntimeError'

function Get-Codezeilen([string]$Datei) {
    @(Get-Content (Join-Path $script:Projektordner $Datei) |
        Where-Object { $_.Trim() -ne '' -and -not $_.TrimStart().StartsWith('//') }).Count
}

function Get-Median([double[]]$Werte) {
    $sortiert = @($Werte | Sort-Object)
    $mitte = [math]::Floor($sortiert.Count / 2)
    if ($sortiert.Count % 2 -eq 1) { return $sortiert[$mitte] }
    ($sortiert[$mitte - 1] + $sortiert[$mitte]) / 2
}

# Dateien ohne Testausführungen zählen nicht mit: Sie sagen nichts über neue Dateien und drückten den Median
function Get-AusfuehrungenJeZeile($Bekannt) {
    $verhaeltnisse = @(foreach ($datei in $Bekannt.Keys) {
        if ($Bekannt[$datei] -le 0 -or -not (Test-Path (Join-Path $script:Projektordner $datei))) { continue }
        $zeilen = Get-Codezeilen $datei
        if ($zeilen -gt 0) { $Bekannt[$datei] / $zeilen }
    })
    if ($verhaeltnisse.Count -eq 0) { return 1.0 }
    Get-Median $verhaeltnisse
}

function Get-Gewichte([string[]]$Dateien) {
    $bekannt = if (Test-Path $gewichtDatei) { Get-Content $gewichtDatei -Raw | ConvertFrom-Json -AsHashtable } else { @{} }
    $jeZeile = Get-AusfuehrungenJeZeile $bekannt
    foreach ($datei in $Dateien) {
        $gewicht = if ($bekannt.Contains($datei)) { $bekannt[$datei] } else { (Get-Codezeilen $datei) * $jeZeile }
        [pscustomobject]@{ Datei = $datei; Gewicht = [long][math]::Round($gewicht) }
    }
}

# Je Datei eines Berichts die Testausführungen; Stryker führt auch die nicht gewählten Dateien auf (ohne Mutanten)
function Read-Ausfuehrungen([IO.FileInfo]$Bericht) {
    $inhalt = Get-Content $Bericht.FullName -Raw | ConvertFrom-Json -AsHashtable
    foreach ($datei in $inhalt.files.Keys) {
        $getestet = @($inhalt.files[$datei].mutants | Where-Object { $_.status -in $STATUS_GETESTET })
        $summe = 0
        foreach ($mutant in $getestet) { $summe += @($mutant.coveredBy).Count }
        [pscustomobject]@{ Datei = ConvertTo-ProjektPfad $datei; Getestet = $getestet.Count; Ausfuehrungen = $summe }
    }
}

# Ein Teillauf (-Seit, -Mutieren) führt die nicht gewählten Dateien ohne Mutanten auf; sie bekämen still Gewicht 0
function Assert-VollerLauf([IO.FileInfo[]]$Berichte, [string[]]$Dateien) {
    $laeufe = @($Berichte | ForEach-Object { Get-Content (Join-Path $_.Directory.Parent.FullName 'lauf.json') -Raw | ConvertFrom-Json })
    if (@($laeufe | Where-Object Seit).Count -gt 0) { throw 'Kein voller Lauf: ein Bericht stammt aus einem Lauf mit -Seit.' }
    # Ohne eigene Muster hat der Lauf die ganze Auswahl mutiert
    $muster = @($laeufe | ForEach-Object { $_.Muster } | Where-Object { $_ } | ForEach-Object { ConvertTo-MusterRegex $_ })
    if ($muster.Count -eq 0) { return }
    $fehlend = @($Dateien | Where-Object { $datei = $_; @($muster | Where-Object { $datei -match $_ }).Count -eq 0 })
    if ($fehlend.Count -gt 0) { throw "Kein voller Lauf: $($fehlend.Count) Dateien waren in keinem Bericht gewählt, z. B. $($fehlend[0])." }
}

# Nur Dateien, die der Lauf kannte: Später hinzugekommene bleiben ohne Eintrag und werden geschätzt
function Write-Gewichte([string]$Ordner, [int]$Erwartet) {
    $berichte = @(Get-ChildItem $Ordner -Filter mutation-report.json -Recurse -File)
    if ($berichte.Count -ne $Erwartet) { throw "$($berichte.Count) Berichte unter $Ordner, erwartet: $Erwartet (-Teile)." }
    $jeDatei = @{}
    foreach ($gruppe in $berichte | ForEach-Object { Read-Ausfuehrungen $_ } | Group-Object Datei) {
        if (@($gruppe.Group | Where-Object Getestet -GT 0).Count -gt 1) { throw "Datei in mehreren Berichten getestet: $($gruppe.Name)" }
        $jeDatei[$gruppe.Name] = ($gruppe.Group | Measure-Object Ausfuehrungen -Sum).Sum
    }
    $dateien = @(Get-MutationDateien | Where-Object { $jeDatei.ContainsKey($_) })
    Assert-VollerLauf $berichte $dateien
    $gewichte = [ordered]@{}
    foreach ($datei in $dateien) { $gewichte[$datei] = [long]$jeDatei[$datei] }
    $summe = ($gewichte.Values | Measure-Object -Sum).Sum
    if (-not $summe) { throw "Keine Testausführungen unter $Ordner gefunden." }
    $gewichte | ConvertTo-Json | Set-Content $gewichtDatei -Encoding utf8
    "Gewichte von $($gewichte.Count) Dateien ($summe Testausführungen) nach $gewichtDatei geschrieben."
}

# Gierige Verteilung (schwerste Datei zuerst auf den leichtesten Teil); Gleichstand: kleinste Teilnummer
function Get-Aufteilung([string[]]$Dateien, [int]$Anzahl) {
    $gewichte = Get-Gewichte $Dateien |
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

if ($Aktualisieren) {
    Write-Gewichte $Aktualisieren $Teile
    return
}

$soll = @(Get-MutationDateien)
if ($soll.Count -eq 0) { throw 'stryker-config.json wählt keine Datei aus.' }
$aufteilung = @(Get-Aufteilung $soll $Teile)

if ($Pruefen) {
    "$($soll.Count) Dateien auf $Teile Teile"
    ''
    '| Teil | Dateien | Gewicht |'
    '|---|---|---|'
    foreach ($job in $aufteilung) { "| $($job.Teil) | $($job.Dateien.Count) | $($job.Gewicht) |" }
    $verstoesse = @(Get-Verstoesse $aufteilung $soll)
    if ($verstoesse.Count -gt 0) {
        $verstoesse | ForEach-Object { Write-Host "::error::$_" }
        exit 1
    }
    exit 0
}

if ($Teil -lt 1 -or $Teil -gt $Teile) { throw "-Teil muss zwischen 1 und $Teile liegen (oder -Pruefen / -Aktualisieren angeben)." }
# Eine leere Auswahl würde als „keine eigene Auswahl“ gelten und den vollen Lauf in diesem Job starten
if ($aufteilung[$Teil - 1].Dateien.Count -eq 0) { throw "Teil $Teil von $Teile hat keine Dateien." }
$aufteilung[$Teil - 1].Dateien | ForEach-Object { ConvertTo-Muster $_ }
