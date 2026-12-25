<#
.SYNOPSIS
    Baut den Installer der Turnierverwaltung (#52) nach artifacts\installer.

.DESCRIPTION
    Stellt das Paket in artifacts\installer\paket zusammen und übersetzt build\Installer.iss:
    App und Web-Server (web\) eigenständig, PostgreSQL portabel (pgsql\), die Visual-C++-Laufzeit neben jedem der drei,
    die Anleitung aus docs\einrichtung.md als Anleitung.html.

    Braucht Inno Setup 6 (winget install JRSoftware.InnoSetup --scope user) und in Visual Studio die Komponente
    „Visual C++ v14 Redistributable-Update“. Das PostgreSQL-ZIP von EDB wird beim ersten Mal geladen (rund 390 MB) und in
    artifacts\installer\cache aufbewahrt.

    Ein hier gebauter Installer enthält die geschützten Bilder aus Seed\Bildmaterial\Privat: nicht öffentlich
    hochladen (kein Release, kein Artefakt in Actions).

.PARAMETER Version
    Version beider Programme und des Installers; Standard: das heutige Datum.

.PARAMETER LaufzeitOrdner
    Ordner mit vcruntime140.dll, msvcp140.dll usw.; Standard: aus der Visual-Studio-Installation.

.PARAMETER Iscc
    Pfad zu ISCC.exe; Standard: die übliche Installation von Inno Setup 6.
#>
param(
    [string]$Version = (Get-Date -Format 'yyyy.M.d'),
    [string]$LaufzeitOrdner,
    [string]$Iscc
)

$ErrorActionPreference = 'Stop'

# Ein neuer Stand braucht eine neue Prüfsumme. Ein Wechsel der Hauptversion braucht einen Umzug der Daten (eigenes Issue).
$postgresVersion = '18.7-1'
$postgresPruefsumme = 'EAD0BBC27FB678FA24DCF86B738981323042ABD073C744103BF7F3AED23F9A33'

$repo = Split-Path $PSScriptRoot
$ziel = Join-Path $repo 'artifacts\installer'
$paket = Join-Path $ziel 'paket'
$bau = Join-Path $ziel 'bau'
$postgresZip = Join-Path $ziel "cache\postgresql-$postgresVersion-windows-x64-binaries.zip"

# ── Voraussetzungen ────────────────────────────────
# Zuerst, damit ein fehlendes Werkzeug nicht erst nach Minuten auffällt

function Iscc-Finden {
    if ($Iscc) { return $Iscc }
    $orte = "$env:LOCALAPPDATA\Programs", ${env:ProgramFiles(x86)}, $env:ProgramFiles |
        ForEach-Object { Join-Path $_ 'Inno Setup 6\ISCC.exe' } | Where-Object { Test-Path $_ }
    if (-not $orte) { throw 'Inno Setup 6 fehlt: winget install JRSoftware.InnoSetup --scope user' }
    return @($orte)[0]
}

function Laufzeit-Finden {
    if ($LaufzeitOrdner) { return $LaufzeitOrdner }
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    $funde = if (Test-Path $vswhere) {
        & $vswhere -products '*' -find 'VC\Redist\MSVC\*\x64\Microsoft.VC*.CRT\vcruntime140.dll'
    }
    if (-not $funde) {
        throw 'Die weiterverteilbare C++-Laufzeit fehlt: im Visual Studio Installer unter „Einzelne Komponenten“ ' +
            '„Visual C++ v14 Redistributable-Update“ hinzufügen oder -LaufzeitOrdner angeben.'
    }
    return Split-Path (@($funde) | Sort-Object | Select-Object -Last 1)
}

function PostgreSQL-Holen {
    if (-not (Test-Path $postgresZip)) {
        New-Item -ItemType Directory -Force (Split-Path $postgresZip) | Out-Null
        $adresse = "https://get.enterprisedb.com/postgresql/$(Split-Path $postgresZip -Leaf)"
        Write-Host "Lade $adresse …"
        Invoke-WebRequest $adresse -OutFile "$postgresZip.teil"
        Move-Item "$postgresZip.teil" $postgresZip
    }
    $pruefsumme = (Get-FileHash $postgresZip -Algorithm SHA256).Hash
    if ($pruefsumme -ne $postgresPruefsumme) {
        throw "Die Prüfsumme von $postgresZip stimmt nicht: $pruefsumme statt $postgresPruefsumme. Datei löschen und neu laden."
    }
}

# ── Paket ──────────────────────────────────────────

function Veroeffentlichen([string]$projekt, [string]$ordner, [string[]]$schalter) {
    # Eigener artifacts-Pfad: Der eigenständige Bau lässt die obj-Ordner der Entwicklung unberührt
    dotnet publish (Join-Path $repo "src\$projekt") -c Release -r win-x64 --self-contained `
        -p:Version=$Version -p:AnalyseAktiv=false --artifacts-path $bau -o $ordner -v q -nologo @schalter
    if ($LASTEXITCODE -ne 0) { throw "Der Bau von $projekt ist fehlgeschlagen." }
}

# dotnet publish lässt bei der unverpackten WinUI-App die übersetzten XAML-Dateien (.xbf) und den Ordner Assets weg;
# ohne sie startet die App nicht
function Oberflaeche-Ergaenzen {
    $ausgabe = Join-Path $bau 'bin\Fussballturnierverwaltung.WinUi\release_win-x64'
    $xaml = Get-ChildItem $ausgabe -Recurse -Filter *.xbf
    if (-not $xaml) { throw "In $ausgabe liegen keine .xbf-Dateien." }
    foreach ($datei in $xaml) {
        $nach = Join-Path $paket ([System.IO.Path]::GetRelativePath($ausgabe, $datei.FullName))
        New-Item -ItemType Directory -Force (Split-Path $nach) | Out-Null
        Copy-Item $datei.FullName $nach
    }
    Copy-Item (Join-Path $ausgabe 'Assets') $paket -Recurse -Force
}

# Nur Programme, Bibliotheken und Daten des Servers samt Lizenzen; pgAdmin, StackBuilder (auch seine wx-Bibliotheken in
# bin) und Entwicklerdateien bleiben weg
function PostgreSQL-Entpacken([string]$ordner) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archiv = [System.IO.Compression.ZipFile]::OpenRead($postgresZip)
    try {
        $noetig = $archiv.Entries | Where-Object {
            $_.Name -and $_.FullName -match '^pgsql/(bin/(?!stackbuilder|wx)|lib/|share/|server_license|commandlinetools_3rd_party)'
        }
        foreach ($eintrag in $noetig) {
            $datei = Join-Path $ordner $eintrag.FullName
            New-Item -ItemType Directory -Force (Split-Path $datei) | Out-Null
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($eintrag, $datei, $true)
        }
    }
    finally { $archiv.Dispose() }
}

function Anleitung-Erzeugen([string]$datei) {
    $inhalt = (ConvertFrom-Markdown (Join-Path $repo 'docs\einrichtung.md')).Html
    Set-Content $datei -Encoding utf8 -Value @"
<!DOCTYPE html>
<html lang="de">
<meta charset="utf-8">
<title>Turnierverwaltung – Anleitung</title>
<style>
body { font: 16px/1.5 'Segoe UI', sans-serif; max-width: 48rem; margin: 2rem auto; padding: 0 1rem; }
pre { background: #f3f3f3; padding: .8rem; overflow-x: auto; }
code { font-family: Consolas, monospace; }
</style>
$inhalt
"@
}

$iscc = Iscc-Finden
$laufzeit = Laufzeit-Finden
PostgreSQL-Holen
if (-not (Test-Path (Join-Path $repo 'src\Fussballturnierverwaltung.Infrastructure\Seed\Bildmaterial\Privat'))) {
    Write-Warning 'Seed\Bildmaterial\Privat fehlt: Der Installer enthält keine Wappen und Logos.'
}

if (Test-Path $paket) { Remove-Item -Recurse -Force $paket }
Veroeffentlichen 'Fussballturnierverwaltung.WinUi' $paket '-p:Platform=x64', '-p:WindowsPackageType=None',
    '-p:WindowsAppSDKSelfContained=true'
Oberflaeche-Ergaenzen
Veroeffentlichen 'Fussballturnierverwaltung.Web' (Join-Path $paket 'web')
# Die Entwicklungsverbindung gehört nicht auf den Ziel-PC
Remove-Item (Join-Path $paket 'web\appsettings.Development.json') -ErrorAction SilentlyContinue
PostgreSQL-Entpacken $paket
foreach ($ordner in $paket, (Join-Path $paket 'web'), (Join-Path $paket 'pgsql\bin')) {
    Copy-Item (Join-Path $laufzeit '*.dll') $ordner -Force
}
Anleitung-Erzeugen (Join-Path $paket 'Anleitung.html')
Copy-Item (Join-Path $repo 'THIRD-PARTY-NOTICES.md') $paket

& $iscc /Qp "/DVersion=$Version" "/DPaket=$paket" "/DAusgabe=$ziel" (Join-Path $PSScriptRoot 'Installer.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup meldet einen Fehler.' }
Write-Host "Installer: $(Join-Path $ziel "Turnierverwaltung-Setup-$Version.exe")"
