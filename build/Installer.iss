; Installer der Turnierverwaltung (#52), aufgerufen von Installer-Bauen.ps1 mit /DVersion, /DPaket und /DAusgabe.
; Ohne Adminrechte je Windows-Benutzer. Datenbank, Sicherungen und Einstellungen liegen außerhalb des Programmordners
; und bleiben beim Aktualisieren und Entfernen liegen.

[Setup]
AppId={{09E3905D-F52B-4B70-BE8D-DAE2E7BECD46}
AppName=Turnierverwaltung
AppVersion={#Version}
DefaultDirName={localappdata}\Programs\Turnierverwaltung
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
; Legt die App beim Start an (App.xaml.cs): Läuft sie, bittet Setup vor dem Aktualisieren oder Entfernen ums Schließen
AppMutex=Turnierverwaltung.App
SetupIconFile=..\src\Fussballturnierverwaltung.WinUi\Assets\AppIcon.ico
UninstallDisplayIcon={app}\Fussballturnierverwaltung.WinUi.exe
OutputDir={#Ausgabe}
OutputBaseFilename=Turnierverwaltung-Setup-{#Version}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[InstallDelete]
; Keine Reste eines älteren Stands in den Ordnern, die ganz aus dem Paket kommen
Type: filesandordirs; Name: "{app}\web"
Type: filesandordirs; Name: "{app}\pgsql"

[Files]
Source: "{#Paket}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{autoprograms}\Turnierverwaltung"; Filename: "{app}\Fussballturnierverwaltung.WinUi.exe"

[Run]
Filename: "{app}\Fussballturnierverwaltung.WinUi.exe"; Description: "Turnierverwaltung starten"; Flags: nowait postinstall skipifsilent

[Code]
// Nach einem Absturz läuft der eigene Datenbankserver weiter und hält seine Programmdateien offen
procedure DatenbankserverBeenden;
var
  PgCtl, Daten: String;
  Ergebnis: Integer;
begin
  PgCtl := ExpandConstant('{app}\pgsql\bin\pg_ctl.exe');
  Daten := ExpandConstant('{localappdata}\Turnierverwaltung\datenbankserver\daten');
  if FileExists(PgCtl) and FileExists(Daten + '\postmaster.pid') then
    Exec(PgCtl, 'stop -D "' + Daten + '" -m fast -w', '', SW_HIDE, ewWaitUntilTerminated, Ergebnis);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  DatenbankserverBeenden;
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    DatenbankserverBeenden;
end;
