# Gemeinsame Funktionen von GuiTests-Aufteilen.ps1 und GuiTests-Auswerten.ps1 (#732) – wird per Dot-Sourcing geladen.

$script:Namensraum = 'Fussballturnierverwaltung.GuiTests'

# Alle Testklassen der GUI-Tests aus dem Quelltext: Klassen, deren Block ein [Fact] oder [Theory] enthält.
# Dieselbe Menge, die der xunit-Runner findet (am 29.11.2026 gegen die 48 Klassen eines Laufs abgeglichen).
function Get-GuiTestKlassen {
    $ordner = Join-Path (Split-Path $PSScriptRoot -Parent) 'tests/Fussballturnierverwaltung.GuiTests'
    $klassenkopf = '(?m)^[ \t]*(?:public|internal)\s+(?:(?:sealed|static|abstract|partial)\s+)*class\s+(\w+)'
    $dateien = Get-ChildItem $ordner -Filter *.cs -Recurse | Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' }
    $klassen = foreach ($datei in $dateien) {
        $text = Get-Content $datei.FullName -Raw
        $koepfe = [regex]::Matches($text, $klassenkopf)
        for ($i = 0; $i -lt $koepfe.Count; $i++) {
            $ende = if ($i + 1 -lt $koepfe.Count) { $koepfe[$i + 1].Index } else { $text.Length }
            $block = $text.Substring($koepfe[$i].Index, $ende - $koepfe[$i].Index)
            if ($block -match '\[(Fact|Theory)') { $koepfe[$i].Groups[1].Value }
        }
    }
    $klassen | Sort-Object -Unique
}

# Ein Objekt je Testergebnis aus TRX-Dateien: Datei, Klasse, Test, Sekunden, Start, Ende
function Read-GuiTrx {
    param([Parameter(Mandatory)][string[]]$Dateien)
    $muster = '^' + [regex]::Escape($script:Namensraum) + '\.(\w+)\.'
    foreach ($datei in $Dateien) {
        $trx = [xml](Get-Content $datei -Raw)
        foreach ($ergebnis in $trx.TestRun.Results.UnitTestResult) {
            if ($ergebnis.testName -notmatch $muster) { continue }
            [pscustomobject]@{
                Datei    = Split-Path $datei -Leaf
                Klasse   = $Matches[1]
                Test     = $ergebnis.testName
                Sekunden = if ($ergebnis.duration) { [TimeSpan]::Parse($ergebnis.duration).TotalSeconds } else { 0 }
                Start    = [DateTimeOffset]::Parse($ergebnis.startTime)
                Ende     = [DateTimeOffset]::Parse($ergebnis.endTime)
            }
        }
    }
}
