# Gemeinsame Grundlagen der Mutationsskripte (#753): Pfade und die Dateimenge laut stryker-config.json.
# Per Punkt-Aufruf einbinden: . (Join-Path $PSScriptRoot 'Mutation-Gemeinsam.ps1')

$script:Repo = Split-Path $PSScriptRoot -Parent
$script:Testprojekt = Join-Path $script:Repo 'tests' 'Fussballturnierverwaltung.Tests'
$script:ProjektName = 'Fussballturnierverwaltung.Application'
$script:Projektordner = Join-Path $script:Repo 'src' $script:ProjektName

function Get-MutationMuster {
    $datei = Join-Path $script:Testprojekt 'stryker-config.json'
    @((Get-Content $datei -Raw | ConvertFrom-Json).'stryker-config'.mutate)
}

function Get-MutationAusschluesse {
    @(Get-MutationMuster | Where-Object { $_.StartsWith('!') })
}

# Übersetzt ein mutate-Muster (**/, **, *) in einen regulären Ausdruck über den Pfad relativ zum Projektordner
function ConvertTo-MusterRegex([string]$Muster) {
    $ausdruck = [regex]::Escape($Muster).Replace('\*\*/', '(.*/)?').Replace('\*\*', '.*').Replace('\*', '[^/]*')
    "^$ausdruck`$"
}

# Alle Quelldateien des Projekts als Pfad relativ zum Projektordner, mit / als Trenner
function Get-ProjektDateien {
    Get-ChildItem $script:Projektordner -Filter *.cs -Recurse -File |
        ForEach-Object { [IO.Path]::GetRelativePath($script:Projektordner, $_.FullName).Replace('\', '/') } |
        Where-Object { $_ -notmatch '^(bin|obj)/' } |
        Sort-Object
}

# Pfad aus einem Stryker-Bericht (voller Pfad, Windows- oder Linux-Lauf) relativ zum Projektordner, mit /
function ConvertTo-ProjektPfad([string]$Pfad) {
    $Pfad.Replace('\', '/') -replace "^.*/$([regex]::Escape($script:ProjektName))/", ''
}

# Die Dateien, die ein Lauf mutiert: ein Einschlussmuster trifft, kein Ausschlussmuster. Ohne -Muster das Einschluss-
# muster aus stryker-config.json (voller Lauf); eigene Muster ersetzen es, die Ausschlüsse bleiben (#758).
function Get-MutationDateien([string[]]$Muster) {
    $einMuster = if ($Muster) { $Muster } else { @(Get-MutationMuster | Where-Object { -not $_.StartsWith('!') }) }
    # Eine Zeichenspanne „X.cs{5914..5981}“ (nur für Stryker) gehört nicht zum Dateipfad
    $ein = @($einMuster | ForEach-Object { ConvertTo-MusterRegex ($_ -replace '\{[\d.,]+\}$', '') })
    $aus = @(Get-MutationAusschluesse | ForEach-Object { ConvertTo-MusterRegex $_.Substring(1) })
    Get-ProjektDateien | Where-Object {
        $pfad = $_
        @($ein | Where-Object { $pfad -match $_ }).Count -gt 0 -and
        @($aus | Where-Object { $pfad -match $_ }).Count -eq 0
    }
}
