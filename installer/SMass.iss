; SMass - bộ cài Windows (Inno Setup 6). Dựng tự động trên GitHub Actions (.github/workflows/build.yml).
; Dựng tay: ISCC.exe /DAppVersion=0.3.57 /DSourceExe=C:\duong\dan\SMass.exe installer\SMass.iss
; Lưu ý: file này PHẢI lưu dạng UTF-8 có BOM, nếu không chữ tiếng Việt bị lỗi dấu.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceExe
  #define SourceExe "..\publish\SMass.exe"
#endif

[Setup]
; AppId cố định: cài bản mới lên bản cũ thì tự thay, gỡ cài đặt chỉ còn một mục. KHÔNG đổi chuỗi này.
AppId={{B6F1D7A2-3C54-4E8B-9A1F-5D2E7C0A41B9}
AppName=SMass
AppVersion={#AppVersion}
AppVerName=SMass {#AppVersion}
AppPublisher=SMass - ứng dụng phi lợi nhuận phục vụ giáo xứ
VersionInfoVersion={#AppVersion}.0
; Cài riêng cho người dùng Windows hiện tại, KHÔNG cần quyền quản trị (máy nhà thờ thường không có).
; Ai muốn cài cho mọi tài khoản thì chọn ở hộp hỏi lúc mở bộ cài.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={code:DefaultDir}
DefaultGroupName=SMass
DisableProgramGroupPage=yes
OutputDir=..\setup-out
OutputBaseFilename=SMass-Setup
SetupIconFile=..\src\TrinhChieu\Assets\app.ico
UninstallDisplayIcon={app}\SMass.exe
UninstallDisplayName=SMass
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
; Đang mở SMass thì bộ cài nhờ Windows đóng app rồi cài, không mở lại tự động (tránh bật lên giữa giờ lễ).
CloseApplications=yes
RestartApplications=no

[Languages]
; 14.9e: hai ngôn ngữ. Windows tiếng Việt thì chọn sẵn Tiếng Việt, Windows tiếng Anh thì chọn sẵn English; máy khác mặc định Tiếng Việt.
Name: "vi"; MessagesFile: "compiler:Default.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[LangOptions]
vi.LanguageName=Ti<1EBF>ng Vi<1EC7>t
vi.LanguageID=$042A

; Chữ tiếng Việt cho các màn chính của bộ cài (chỉ các mục chắc chắn có trong Inno Setup 6). English dùng chữ có sẵn của Inno Setup.
[Messages]
vi.SetupAppTitle=Cài đặt SMass
vi.SetupWindowTitle=Cài đặt - %1
vi.UninstallAppTitle=Gỡ SMass
vi.UninstallAppFullTitle=Gỡ %1
vi.ButtonBack=< &Quay lại
vi.ButtonNext=&Tiếp >
vi.ButtonInstall=&Cài đặt
vi.ButtonCancel=Hủy
vi.ButtonFinish=&Xong
vi.ButtonBrowse=&Chọn...
vi.WelcomeLabel1=Cài đặt [name]
vi.WelcomeLabel2=Bộ cài này sẽ cài [name/ver] lên máy của bạn.%n%nThư viện bài hát, lễ đã soạn và cài đặt của bạn nằm trong thư mục Data ngay trong thư mục cài app; cài bản mới hoặc gỡ app KHÔNG làm mất chúng.%n%nNên đóng các cửa sổ khác trước khi tiếp tục. Không nên cài khi đang có thánh lễ.
vi.FinishedHeadingLabel=Đã cài xong [name]
vi.FinishedLabelNoIcons=Đã cài xong [name] trên máy của bạn.
vi.FinishedLabel=Đã cài xong [name] trên máy của bạn. Mở app bằng biểu tượng SMass trong menu Start hoặc trên màn hình nền.
en.WelcomeLabel2=This will install [name/ver] on your computer.%n%nYour song library, prepared Masses and settings are kept in the Data folder inside the install folder, so installing a new version or uninstalling the app does NOT delete them.%n%nClose other windows before you continue. Do not install while a Mass is in progress.

[CustomMessages]
vi.DesktopIcon=Tạo biểu tượng SMass trên màn hình nền
en.DesktopIcon=Create an SMass icon on the desktop
vi.IconGroup=Biểu tượng:
en.IconGroup=Icons:
vi.RunApp=Mở SMass ngay
en.RunApp=Open SMass now

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; GroupDescription: "{cm:IconGroup}"

[Dirs]
; Mọi dữ liệu người dùng nằm ở đây; cấp quyền ghi cho người dùng thường. Gỡ app không xoá thư mục này.
Name: "{app}\Data"; Permissions: users-modify; Flags: uninsneveruninstall

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "SMass.exe"; Flags: ignoreversion

[Icons]
Name: "{group}\SMass"; Filename: "{app}\SMass.exe"
Name: "{autodesktop}\SMass"; Filename: "{app}\SMass.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\SMass.exe"; Description: "{cm:RunApp}"; Flags: nowait postinstall skipifsilent

; Gỡ cài đặt chỉ xoá file chương trình. Cố ý KHÔNG xoá {app}\Data (thư viện, lễ đã soạn, cài đặt, nhật ký).

[Code]
function GetDriveType(Root: String): Cardinal;
  external 'GetDriveTypeW@kernel32.dll stdcall';

// Ưu tiên ổ cứng D, E, F (bỏ qua USB, đĩa CD, ổ mạng); không có thì ổ Windows (C).
function DefaultDir(Param: String): String;
var
  Drives: String;
  I: Integer;
begin
  Drives := 'DEF';
  for I := 1 to Length(Drives) do
    if (GetDriveType(Drives[I] + ':\') = 3) and DirExists(Drives[I] + ':\') then
    begin
      Result := Drives[I] + ':\SMass';
      Exit;
    end;
  Result := ExpandConstant('{sd}\SMass');
end;
