; Installer for Otaku Millionaire Hot Seat (the C# program in this folder).
;
; Before compiling this script, build the Release program first. From this folder:
;   msbuild "Otaku Millionaire Hot Seat\Otaku Millionaire Hot Seat.csproj" /p:Configuration=Release
; (or open "Otaku Millionaire Hot Seat.slnx" in Visual Studio, choose Release and build).
; Then compile this script with Inno Setup. All paths below are relative to the folder this script
; is in, and the finished installer is written to the "Release" folder beside it.

#define MyAppName "Otaku Millionaire Hot Seat"
#define MyAppVersion "33.1.0"
#define MyAppPublisher "Golden Belt Otaku"
#define MyAppExeName "Otaku Millionaire Hot Seat.exe"
#define MyAppBuildDir "Otaku Millionaire Hot Seat\bin\CSharp\Release"
#define DoubleAmp(Value) StringChange(Value, "&", "&&")
#define EscapeConstArgument(Value) StringChange(StringChange(StringChange(Value, "%", "%25"), ",", "%2c"), "}", "%7d")

[Setup]
; NOTE: The value of AppId uniquely identifies this application. Do not use the same AppId value in installers for other applications.
; (To generate a new GUID, click Tools | Generate GUID inside the IDE.)
AppId={{24EFA810-0E80-4AFD-8FFD-5B78AB8CB242}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
;AppVerName={cm:NameAndVersion,{#EscapeConstArgument(MyAppName)},{#EscapeConstArgument(MyAppVersion)}}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
DefaultGroupName={#MyAppName}
; Remove the following line to run in administrative install mode (install for all users).
PrivilegesRequired=lowest
OutputDir=Release
OutputBaseFilename=Otaku Millionaire Hot Seat Setup
SolidCompression=yes
WizardStyle=modern dynamic

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#MyAppBuildDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#MyAppBuildDir}\{#MyAppExeName}.config"; DestDir: "{app}"; Flags: ignoreversion
; NOTE: Don't use "Flags: ignoreversion" on any shared system files.

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#DoubleAmp(MyAppName)}}"; Flags: nowait postinstall skipifsilent

