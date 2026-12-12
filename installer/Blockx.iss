; Installationsdatei für Blockx (Inno Setup 6).
; Gebaut von installer/build-installer.ps1 in den GitHub-Workflows:
;   ISCC /DAppVersion=1.2.3 /DSourceExe=...\Blockx.exe /O<Ausgabeordner> Blockx.iss
;
; Installiert pro Benutzer nach %LOCALAPPDATA%\Programs\Blockx – ohne Administratorrechte. Der Ordner
; bleibt beschreibbar, damit der eingebaute Updater die Blockx.exe austauschen kann.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceExe
  #define SourceExe "..\publish\Blockx.exe"
#endif

[Setup]
; AppId nie ändern – auch src/Blockx/Services/Updater.cs (InstallerUninstallKey) nutzt sie.
AppId={{A61F2CCC-BF21-411B-AE7C-0F3F0304C5E5}
AppName=Blockx
AppVersion={#AppVersion}
AppVerName=Blockx {#AppVersion}
AppPublisher=Blockx
AppPublisherURL=https://github.com/irondrax/Blockx
AppSupportURL=https://github.com/irondrax/Blockx/issues
AppUpdatesURL=https://github.com/irondrax/Blockx/releases
VersionInfoVersion={#AppVersion}
VersionInfoProductName=Blockx
VersionInfoDescription=Blockx Setup
PrivilegesRequired=lowest
DefaultDirName={autopf}\Blockx
DisableProgramGroupPage=yes
DisableDirPage=auto
DisableReadyPage=yes
WizardStyle=modern
MinVersion=10.0
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\src\Blockx\Assets\Blockx.ico
UninstallDisplayIcon={app}\Blockx.exe
UninstallDisplayName=Blockx
OutputBaseFilename=Blockx-Setup
Compression=lzma2/max
SolidCompression=yes
; Läuft Blockx noch, bittet Setup darum, es zu beenden (Tray → Beenden). Blockx wird nicht hart
; beendet, damit es beim Beenden die Desktop-Symbole aufräumen kann.
AppMutex=Local\Blockx.SingleInstance
CloseApplications=no
SetupMutex=Blockx.Setup

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "autostart"; Description: "Blockx mit Windows starten"
Name: "desktopicon"; Description: "Verknüpfung auf dem Desktop anlegen"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "Blockx.exe"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Blockx"; Filename: "{app}\Blockx.exe"
Name: "{autodesktop}\Blockx"; Filename: "{app}\Blockx.exe"; Tasks: desktopicon

[Run]
; Autostart richtet Blockx selbst ein (geplante Aufgabe bei der Anmeldung, sonst Run-Eintrag – siehe
; src/Blockx/Services/Autostart.cs). Läuft ohne Fenster und beendet sich sofort wieder.
Filename: "{app}\Blockx.exe"; Parameters: "--enable-autostart"; Tasks: autostart; Flags: runhidden waituntilterminated
Filename: "{app}\Blockx.exe"; Description: "Blockx jetzt starten"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Reste des eingebauten Updaters
Type: files; Name: "{app}\Blockx.exe.old"
Type: files; Name: "{app}\Blockx.exe.new"

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value, DataDir: string;
  ResultCode: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    { Autostart entfernen – auch wenn er erst später in den Blockx-Einstellungen eingeschaltet wurde }
    Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /TN "Blockx" /F', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    if RegQueryStringValue(HKCU, RunKey, 'Blockx', Value)
       and (Pos(Lowercase(ExpandConstant('{app}')), Lowercase(Value)) > 0) then
      RegDeleteValue(HKCU, RunKey, 'Blockx');
  end;

  if CurUninstallStep = usPostUninstall then
  begin
    DataDir := ExpandConstant('{userappdata}\Blockx');
    if DirExists(DataDir) and not UninstallSilent then
    begin
      if MsgBox('Sollen auch deine Blöcke und Einstellungen gelöscht werden?' + #13#10 + DataDir + #13#10#13#10 +
                'Deine Dateien auf dem Desktop bleiben in jedem Fall erhalten.' + #13#10 +
                'Wähle „Nein“, wenn du Blockx später wieder installieren möchtest.',
                mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(DataDir, True, True, True);
    end;
  end;
end;
