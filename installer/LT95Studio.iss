#define MyAppName "LT95 Studio"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "LT95 Studio"
#define MyAppExeName "LT95Studio.exe"

[Setup]
AppId={{8F9B3A2E-4C71-4D56-9E12-7A8B9C0D1E95}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=e:\01_Claw\Antigravity\LT95
OutputBaseFilename=LT95Studio-Setup-{#MyAppVersion}
SetupIconFile=e:\01_Claw\Antigravity\LT95\LT95Studio.WinUI\Assets\AppIcon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=force
CloseApplicationsFilter=*.exe

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
LaunchAfterInstall=立即启动 LT95 Studio
CreateDesktopIcon=创建桌面快捷方式
AutoStartTask=开机随系统自动启动（最小化到系统托盘）
AppWelcome=欢迎安装 LT95 Studio（狼途 LT95 / T95 Pro 现代桌面控制中心）

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "附加任务:"
Name: "autostart"; Description: "{cm:AutoStartTask}"; GroupDescription: "附加任务:"; Flags: unchecked

[Files]
Source: "e:\01_Claw\Antigravity\LT95\LT95Studio.WinUI\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\卸载 {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "SOFTWARE\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "LT95Studio"; ValueData: """{app}\{#MyAppExeName}"" --autorun"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchAfterInstall}"; Flags: nowait postinstall skipifsilent
