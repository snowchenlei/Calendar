; Snow.Calendar.Desktop Inno Setup 安装包脚本
; 可通过 installer/build-installer.ps1 自动发布并编译，也可直接使用 ISCC.exe 编译：
;   ISCC.exe /DAppVersion=1.0.0 /DPublishDir="..\artifacts\publish\win-x64" /DRuntimeId=win-x64 "installer\Snow.Calendar.Desktop.iss"

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#ifndef RuntimeId
  #define RuntimeId "win-x64"
#endif

#ifndef PublishDir
  #define PublishDir "..\artifacts\publish\" + RuntimeId
#endif

#ifndef OutputDir
  #define OutputDir "..\artifacts\installer"
#endif

#define MyAppName "Snow.Calendar"
#define MyAppDisplayName "中华农历"
#define MyAppDirName "Snow.Calendar"
#define MyAppPublisher "Snow"
#define MyAppExeName "Snow.Calendar.Desktop.exe"
#define MyAppMutex "Local\Snow.Calendar.Desktop.SingleInstance"
#define StartupRunKey "Software\Microsoft\Windows\CurrentVersion\Run"
#define StartupApprovedKey "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"
#define StartupValueName "Snow.Calendar.Desktop"

[Setup]
; 固定 AppId，确保升级安装覆盖旧版本而不是产生重复卸载项
AppId={{8F6A1D3E-4C2B-4E91-9A7D-2E8C6F4B1095}
AppName={#MyAppDisplayName} ({#MyAppName})
AppVersion={#AppVersion}
AppVerName={#MyAppDisplayName} {#AppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppDirName}
DefaultGroupName={#MyAppDisplayName}
DisableProgramGroupPage=yes
; 默认按当前用户安装（免 UAC 管理员弹窗），用户也可在安装时切换为“所有用户”
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir={#OutputDir}
OutputBaseFilename=Snow.Calendar-Setup-{#AppVersion}-{#RuntimeId}
SetupIconFile=..\aspnet-core\Snow.Calendar.Desktop\Assets\CalendarTray.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppDisplayName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
AppMutex={#MyAppMutex}
CloseApplications=force
RestartApplications=no
#if RuntimeId == "win-x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#elif RuntimeId == "win-arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#endif

[Languages]
Name: "chinesesimplified"; MessagesFile: "Languages\ChineseSimplified.isl"

[Tasks]
Name: "autostart"; Description: "开机自动启动（登录 Windows 时在系统托盘静默运行）"; GroupDescription: "附加选项:"
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加选项:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppDisplayName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppDisplayName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; 与 StartupService 使用完全一致的键路径与值名，确保安装向导与应用内开关状态同步
Root: HKCU; Subkey: "{#StartupRunKey}"; ValueType: string; ValueName: "{#StartupValueName}"; ValueData: """{app}\{#MyAppExeName}"""; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "安装完成后立即启动 {#MyAppDisplayName}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#MyAppExeName}"; Flags: nowait; Check: ShouldRestartAfterSilentInstall

[Code]
function ShouldRestartAfterSilentInstall(): Boolean;
begin
  Result := WizardSilent and (CompareText(ExpandConstant('{param:restartapp|0}'), '1') = 0);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('autostart') then
  begin
    // 若此前在任务管理器中禁用过同名自启项，重新勾选安装时清除禁用标记
    RegDeleteValue(HKCU, '{#StartupApprovedKey}', '{#StartupValueName}');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    // 无论开机自启是通过安装向导还是应用内设置开启，卸载时都彻底清理
    RegDeleteValue(HKCU, '{#StartupRunKey}', '{#StartupValueName}');
    RegDeleteValue(HKCU, '{#StartupApprovedKey}', '{#StartupValueName}');
  end;
end;
