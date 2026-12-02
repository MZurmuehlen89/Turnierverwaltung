<#
.SYNOPSIS
    Führt Mutation Testing mit Stryker.NET auf der Fachlogik aus (#541).

.DESCRIPTION
    Stryker baut gezielt kleine Fehler in den Code ein (Mutanten) und prüft, ob mindestens ein Unit-Test rot wird.
    Welche Dateien mutiert werden, steht in tests/Fussballturnierverwaltung.Tests/stryker-config.json (Auslosungen,
    Spielplan, Tabelle, Simulation in Application, ohne die *Service-Klassen). Der Bericht landet unter
    <Ausgabe>/reports/mutation-report.html (+ .json), daneben stryker-konsole.log und lauf.json (Dauer).

    Ein voller Lauf dauert Stunden und lastet die CPU stark aus; dafür gibt es den Workflow
    .github/workflows/mutation-tests.yml (#753). Für die tägliche Arbeit -Seit nutzen: dann prüft Stryker nur Mutanten
    in Dateien, die sich seit dem angegebenen Commit geändert haben.

.PARAMETER Seit
    Nur seit diesem Commit/Branch geänderte Dateien testen (Stryker --since), z. B. "main" oder "HEAD~3".

.PARAMETER Mutieren
    Eigene Dateiauswahl (ein oder mehrere Muster) statt der aus stryker-config.json, z. B.
    "**/Tabelle/TabellenRechner.cs". Die Ausschlussmuster (!…) aus stryker-config.json gelten weiterhin.
    Mehrere Muster nur beim Aufruf in derselben PowerShell (./build/…): „pwsh build/…“ reicht keine Listen durch.

.PARAMETER Ausgabe
    Ausgabeordner. Standard: artifacts/stryker/<Zeitstempel>.

.PARAMETER Nebenlaeufigkeit
    Anzahl paralleler Testläufe (Stryker --concurrency). Standard ist die Hälfte der Kerne.

.PARAMETER Oeffnen
    Bericht nach dem Lauf im Browser öffnen.

.EXAMPLE
    pwsh build/Mutation-Ausfuehren.ps1 -Seit main
.EXAMPLE
    pwsh build/Mutation-Ausfuehren.ps1 -Mutieren "**/Tabelle/TabellenRechner.cs" -Oeffnen
#>
# Ohne Positionsparameter: ein zweites, durch „pwsh“ abgetrenntes Muster bände sonst still an -Seit
[CmdletBinding(PositionalBinding = $false)]
param(
    [string]$Seit,
    [string[]]$Mutieren,
    [string]$Ausgabe,
    [int]$Nebenlaeufigkeit,
    [switch]$Oeffnen
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Mutation-Gemeinsam.ps1')

if (-not $Ausgabe) { $Ausgabe = Join-Path $script:Repo 'artifacts' 'stryker' (Get-Date -Format 'yyyyMMdd_HHmmss') }
# Stryker läuft im Testprojekt; ein relativer Pfad soll sich trotzdem auf den Aufrufort beziehen
$Ausgabe = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Ausgabe)
New-Item -ItemType Directory -Force $Ausgabe | Out-Null

$argumente = @('--output', $Ausgabe)
if ($Seit) { $argumente += "--since:$Seit" }
if ($Mutieren) {
    # Eine eigene Auswahl ersetzt die gesamte Liste aus stryker-config.json, also auch deren Ausschlüsse
    foreach ($muster in @($Mutieren) + @(Get-MutationAusschluesse)) { $argumente += @('--mutate', $muster) }
}
if ($Nebenlaeufigkeit -gt 0) { $argumente += @('--concurrency', $Nebenlaeufigkeit) }
if ($Oeffnen) { $argumente += '--open-report' }

dotnet tool restore | Out-Null
# Lässt Tests aussetzen, die unter Strykers Instrumentierung zu langsam sind (Mutationslauf.cs im Testprojekt)
$vorher = $env:TURNIERVERWALTUNG_MUTATIONSLAUF
$env:TURNIERVERWALTUNG_MUTATIONSLAUF = '1'
$beginn = Get-Date
Push-Location $script:Testprojekt
try {
    # Stryker liest stryker-config.json aus dem aktuellen Verzeichnis. Das Konsolenprotokoll braucht die Auswertung
    # (Dubious-Meldungen stehen in keinem Bericht).
    dotnet stryker @argumente 2>&1 | Tee-Object -FilePath (Join-Path $Ausgabe 'stryker-konsole.log')
    $exitcode = $LASTEXITCODE
}
finally {
    Pop-Location
    # Sonst setzen spätere Testläufe derselben Shell still die Mutationslauf-Ausnahmen aus
    $env:TURNIERVERWALTUNG_MUTATIONSLAUF = $vorher
}

$ende = Get-Date
[ordered]@{
    Beginn   = $beginn.ToString('o')
    Ende     = $ende.ToString('o')
    Minuten  = [math]::Round(($ende - $beginn).TotalMinutes, 1)
    Exitcode = $exitcode
    Muster   = @($Mutieren)
    # Mutation-Aufteilen.ps1 -Aktualisieren lehnt Teilläufe ab
    Seit     = $Seit
} | ConvertTo-Json | Set-Content (Join-Path $Ausgabe 'lauf.json') -Encoding utf8

Write-Host "Bericht: $(Join-Path $Ausgabe 'reports' 'mutation-report.html')"
exit $exitcode
