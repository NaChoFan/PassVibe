; Inno Setup 6.5+。由发布脚本传入 AppVersion、SourceDir 和 OutputDir。
#define Identity "NaChoFan.PassVibe"
#define InstallPath "{localappdata}\Programs\PassVibe"
#define SetupName "PassVibe-" + AppVersion + "-win-x64-setup"

[Setup]
AppId={#Identity}
AppName=通透律动 PassVibe
AppVersion={#AppVersion}
AppPublisher=NaChoFan
AppPublisherURL=https://github.com/NaChoFan/PassVibe
AppUpdatesURL=https://github.com/NaChoFan/PassVibe/releases/latest
VersionInfoProductName=PassVibe
VersionInfoDescription=PassVibe Setup
VersionInfoVersion={#AppVersion}.0
VersionInfoOriginalFileName={#SetupName}.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
DefaultDirName={#InstallPath}
UsePreviousAppDir=no
DisableDirPage=yes
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\PassVibe.exe
SetupIconFile=..\..\src\PassVibe\Views\PassVibe.ico
SetupMutex=Local\PassVibe.Setup
CloseApplications=no
RestartApplications=no
WizardStyle=modern
#ifdef SmokeTest
Compression=zip/1
#else
Compression=lzma2/normal
#endif
SolidCompression=yes
OutputDir={#OutputDir}
OutputBaseFilename={#SetupName}

[Languages]
Name: "zhcn"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Files]
; 仅更新安装目录内本次发布的文件，不清空目录，也不改动用户配置。
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[INI]
Filename: "{app}\PassVibe.installed"; Section: "PassVibe"; Key: "AppId"; String: "{#Identity}"

[UninstallDelete]
Type: files; Name: "{app}\PassVibe.installed"
Type: dirifempty; Name: "{app}"

[Icons]
Name: "{userprograms}\PassVibe"; Filename: "{app}\PassVibe.exe"; WorkingDir: "{app}"; Comment: "通透律动 PassVibe"

[Run]
Filename: "{app}\PassVibe.exe"; Description: "启动通透律动 PassVibe"; Flags: nowait postinstall skipifsilent

[Code]
const
  AppMutexName = 'Local\PassVibe.1';
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  ExitHint = '请右键单击系统托盘中的通透律动图标，选择“退出”后重试。';

var
  RestoreSession, Completed: Boolean;

function OpenProcess(Access, Inherit, ProcessId: Cardinal): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function WaitForSingleObject(Handle: THandle; Timeout: Cardinal): Cardinal;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';
function GetFileAttributesW(Path: String): Cardinal;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Root: String;
  Installed, Target: Int64;
  OwnerId: Integer;
  Owner: THandle;
begin
  Result := '';
  Root := ExpandConstant('{app}');
  { 禁用目录页仍可能收到 /DIR 参数，写文件前必须再校验一次。 }
  if not SameText(Root, ExpandConstant('{#InstallPath}')) then
  begin
    Result := '安装版仅支持当前用户的默认安装目录。';
    Exit;
  end;
  OwnerId := StrToIntDef(ExpandConstant('{param:UPDATEPID|0}'), 0);
  if DirExists(Root) then
  begin
    { 拒绝接管便携版目录。即使文件名相同，也必须有本安装程序的标记和卸载器。 }
    if ((GetFileAttributesW(Root) and $400) <> 0) or  { 不允许指向其他目录的重解析点 }
       (GetIniString('PassVibe', 'AppId', '', Root + '\PassVibe.installed') <> '{#Identity}') or
       (not FileExists(Root + '\unins000.exe')) or (not FileExists(Root + '\unins000.dat')) or
       (not GetPackedVersion(Root + '\PassVibe.dll', Installed)) then
    begin
      Result := '无法确认安装目录的来源，请先检查并移走原有文件。' + #13#10 + Root;
      Exit;
    end;
    RestoreSession := WizardSilent and (OwnerId > 0);
    if (not StrToVersion('{#AppVersion}', Target)) or (ComparePackedVersion(Installed, Target) > 0) then
    begin
      Result := '已安装更高版本，已停止降级。';
      Exit;
    end;
  end
  else if OwnerId > 0 then
  begin
    Result := '未找到需要升级的安装版，请手动安装。';
    Exit;
  end;

  { 应用内更新等待原进程正常退出并释放运行库。手动安装只提示用户，不结束进程。 }
  if RestoreSession then
  begin
    Owner := OpenProcess($00100000, 0, OwnerId);  { SYNCHRONIZE }
    if Owner <> 0 then
    try
      if WaitForSingleObject(Owner, 60000) <> 0 then
      begin
        Result := ExitHint;
        Exit;
      end;
    finally
      CloseHandle(Owner);
    end;
  end;
  if CheckForMutexes(AppMutexName) then
    Result := ExitHint;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssDone then
    Completed := True;
end;

procedure DeinitializeSetup;
var
  Arguments: String;
  Code: Integer;
begin
  { 只有已验证的应用内升级才恢复会话。普通静默安装和卸载均不启动应用。 }
  if not RestoreSession then Exit;
  if CheckForMutexes(AppMutexName) then Exit;
  Arguments := '';
  if not Completed then Arguments := '--update-failed';
  if not ExecAsOriginalUser(ExpandConstant('{app}\PassVibe.exe'), Arguments,
      ExpandConstant('{app}'), SW_SHOWNORMAL, ewNoWait, Code) then
    Log('无法重新打开 PassVibe，错误码 ' + IntToStr(Code));
end;

function InitializeUninstall: Boolean;
begin
  Result := not CheckForMutexes(AppMutexName);
  if not Result then
    SuppressibleMsgBox(ExitHint, mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
begin
  { 如果用户切换回便携版，保留指向另一副本的登录启动项。 }
  if (CurUninstallStep = usPostUninstall) and
     RegQueryStringValue(HKCU, RunKey, 'PassVibe', Command) and
     SameText(Command, ExpandConstant('"{app}\PassVibe.exe" --start-in-tray')) then
    RegDeleteValue(HKCU, RunKey, 'PassVibe');
end;
