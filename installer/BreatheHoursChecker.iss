#define AppName "Breathe Hours Checker"
#define AppPublisher "Paul Greenfield"
#define AppUrl "https://github.com/paul-greenfield-tg/BreatheHoursChecker"

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef PlaywrightVersion
  #define PlaywrightVersion "1.60.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\publish"
#endif
#ifndef BrowserDir
  #define BrowserDir "..\artifacts\chromium"
#endif

[Setup]
AppId={{7C2227F0-1A2E-459B-93A6-D364115E3595}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
AppUpdatesURL={#AppUrl}/releases
DefaultDirName={localappdata}\Programs\BreatheHoursChecker
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts\installer
OutputBaseFilename=BreatheHoursChecker-Setup-{#AppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes
CloseApplications=yes
UninstallDisplayIcon={app}\BreatheHoursChecker.exe
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#AppPublisher}
VersionInfoDescription={#AppName} installer

[Types]
Name: "full"; Description: "Full installation"
Name: "compact"; Description: "Application only"
Name: "custom"; Description: "Custom installation"; Flags: iscustom

[Components]
Name: "chromium"; Description: "Playwright Chromium browser (required unless the matching version is already installed)"; Types: full

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#BrowserDir}\*"; DestDir: "{app}\pw-browsers"; Flags: ignoreversion recursesubdirs createallsubdirs; Components: chromium

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\BreatheHoursChecker.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\BreatheHoursChecker.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\BreatheHoursChecker.exe"; Description: "Launch {#AppName}"; Flags: nowait postinstall skipifsilent

[Code]
var
  ChromiumSelectionInitialized: Boolean;

function MatchingChromiumIsInstalled: Boolean;
var
  InstalledVersion: AnsiString;
begin
  Result :=
    LoadStringFromFile(
      ExpandConstant('{app}\pw-browsers\breathe-playwright-version.txt'),
      InstalledVersion) and
    (Trim(InstalledVersion) = '{#PlaywrightVersion}');
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpSelectComponents) and not ChromiumSelectionInitialized then
  begin
    ChromiumSelectionInitialized := True;

    if MatchingChromiumIsInstalled then
      WizardSelectComponents('')
    else
      WizardSelectComponents('chromium');
  end;
end;
