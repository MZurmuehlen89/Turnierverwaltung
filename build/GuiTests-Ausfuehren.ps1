<#
.SYNOPSIS
    Baut die ungepackte Testvariante der App und führt die GUI-Tests aus (#494, #521).

.DESCRIPTION
    Die GUI-Tests steuern die echte App per UI Automation. Dafür wird die App ungepackt und eigenständig
    (WindowsPackageType=None, WindowsAppSDKSelfContained=true) nach artifacts/guitest gebaut – getrennt vom
    normalen MSIX-/F5-Build, der unberührt bleibt. Jeder Lauf bekommt eine eigene Datenbank im lokalen
    PostgreSQL (Anmeldung aus build/PostgreSQL-Einrichten.ps1), die am Ende wieder gelöscht wird; Datenpfad, Logs und Belege fehlgeschlagener Tests liegen
    unter artifacts/guitest/laeufe/<Lauf>.

    Während des Laufs Maus und Tastatur nicht benutzen: Die Tests klicken im Fenster der App.

.PARAMETER OhneBau
    Die Testvariante nicht neu bauen (spart rund eine Minute, wenn sich an der App nichts geändert hat).

.PARAMETER MitAnalyse
    Beim Bau der Testvariante die statische Analyse (Sonar, Roslynator) eingeschaltet lassen. Standard: aus (#732).

.PARAMETER XunitArgumente
    Weitere Argumente für den xunit-Runner, z. B. "-class Fussballturnierverwaltung.GuiTests.NavigationSmokeTests".

.EXAMPLE
    pwsh build/GuiTests-Ausfuehren.ps1
.EXAMPLE
    pwsh build/GuiTests-Ausfuehren.ps1 -OhneBau -method "*Bereich_OeffnetSichOhneFehler"
#>
param(
    [switch]$OhneBau,
    [switch]$MitAnalyse,
    [Parameter(ValueFromRemainingArguments)]
    [string[]]$XunitArgumente = @()
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$artefakte = Join-Path $repo 'artifacts\guitest'

if (-not $OhneBau) {
    Write-Host 'Baue die Testvariante der App (ungepackt, eigenständig) ...'
    # Ohne Sonar/Roslynator (#732): Die Befunde dieses Baus liest niemand; die Analyse läuft im Commit-Hook-Build
    # und im Review (Skill issue-abschluss). -MitAnalyse schaltet sie für den Ausnahmefall wieder zu.
    $analyse = if ($MitAnalyse) { 'true' } else { 'false' }
    dotnet build (Join-Path $repo 'src\Fussballturnierverwaltung.WinUi') -p:Platform=x64 `
        -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true -p:AnalyseAktiv=$analyse `
        --artifacts-path $artefakte -v q -nologo
    if ($LASTEXITCODE -ne 0) { throw "Bau der Testvariante fehlgeschlagen (Exitcode $LASTEXITCODE)." }
}

Write-Host 'Starte die GUI-Tests – Maus und Tastatur bitte nicht benutzen ...'
dotnet run --project (Join-Path $repo 'tests\Fussballturnierverwaltung.GuiTests') -- @XunitArgumente
exit $LASTEXITCODE
