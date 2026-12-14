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
DefaultDirName={autopf}\SMass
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
Name: "default"; MessagesFile: "compiler:Default.isl"

; Chữ tiếng Việt cho các màn chính của bộ cài (chỉ các mục chắc chắn có trong Inno Setup 6).
[Messages]
SetupAppTitle=Cài đặt SMass
SetupWindowTitle=Cài đặt - %1
UninstallAppTitle=Gỡ SMass
UninstallAppFullTitle=Gỡ %1
ButtonBack=< &Quay lại
ButtonNext=&Tiếp >
ButtonInstall=&Cài đặt
ButtonCancel=Hủy
ButtonFinish=&Xong
ButtonBrowse=&Chọn...
WelcomeLabel1=Cài đặt [name]
WelcomeLabel2=Bộ cài này sẽ cài [name/ver] lên máy của bạn.%n%nThư viện bài hát, lễ đã soạn và cài đặt của bạn nằm ở thư mục riêng (%AppData%\TrinhChieu) nên cài bản mới hoặc gỡ app KHÔNG làm mất chúng.%n%nNên đóng các cửa sổ khác trước khi tiếp tục. Không nên cài khi đang có thánh lễ.
FinishedHeadingLabel=Đã cài xong [name]
FinishedLabelNoIcons=Đã cài xong [name] trên máy của bạn.
FinishedLabel=Đã cài xong [name] trên máy của bạn. Mở app bằng biểu tượng SMass trong menu Start hoặc trên màn hình nền.

[Tasks]
Name: "desktopicon"; Description: "Tạo biểu tượng SMass trên màn hình nền"; GroupDescription: "Biểu tượng:"

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "SMass.exe"; Flags: ignoreversion

[Icons]
Name: "{group}\SMass"; Filename: "{app}\SMass.exe"
Name: "{autodesktop}\SMass"; Filename: "{app}\SMass.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\SMass.exe"; Description: "Mở SMass ngay"; Flags: nowait postinstall skipifsilent

; Gỡ cài đặt chỉ xoá file chương trình. Cố ý KHÔNG xoá %AppData%\TrinhChieu (thư viện, lễ đã soạn, cài đặt, nhật ký).
