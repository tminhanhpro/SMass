namespace TrinhChieu.Services;

/// <summary>Phần 4 (14.4): bản dịch tiếng Anh cho màn Cài đặt (4 thẻ: Giao diện, Màn xuất &amp; Livestream, Thư viện chung, Giới thiệu)
/// và màn Dán lời và sao lưu (mẫu, xem trước, sao lưu ra USB, khôi phục). Thông điệp do các dịch vụ trả về
/// (kiểm tra bản mới, mô tả gói sao lưu, lỗi...) sẽ dịch ở bước 14.7.</summary>
public static partial class Loc
{
    static void FillSettings(Dictionary<string, string> d)
    {
        // ---- khung và các thẻ ----
        d["Giao diện"] = "Appearance";
        d["Màn xuất & Livestream"] = "Output screens & Livestream";
        d["Thư viện chung"] = "Shared library";
        d["Giới thiệu"] = "About";

        // ---- thẻ Giao diện ----
        d["MÃ PIN BẢO VỆ THƯ VIỆN"] = "LIBRARY PROTECTION PIN";
        d["Đặt hoặc đổi PIN"] = "Set or change PIN";
        d["CHẾ ĐỘ"] = "MODE";
        d["Theo Windows"] = "Follow Windows";
        d["BỘ THEME CÔNG GIÁO"] = "CATHOLIC THEMES";
        d["CỠ CHỮ GIAO DIỆN"] = "INTERFACE TEXT SIZE";
        d["Vừa"] = "Medium";
        d["Lớn"] = "Large";
        d["Rất lớn"] = "Extra large";
        d["BỘ FONT CỦA SMASS (CHO POWERPOINT)"] = "SMASS FONT SET (FOR POWERPOINT)";
        d["PowerPoint chỉ thấy font đã cài vào Windows. Bấm Cài để dùng font Be Vietnam Pro trong PowerPoint; cài riêng cho tài khoản Windows hiện tại, không cần quyền quản trị. App tự dùng font đóng gói nên không cần cài để xem trong app."]
            = "PowerPoint only sees fonts installed in Windows. Click Install to use the Be Vietnam Pro font in PowerPoint; it is installed for the current Windows account only and needs no administrator rights. The app uses its own bundled font, so you do not need to install it to view slides in the app.";
        d["Cài bộ font của SMass"] = "Install the SMass fonts";
        d["Gỡ bộ font"] = "Remove the fonts";
        d["Máy này không cài được font riêng cho người dùng (cần Windows 10 bản 1809 trở lên)."] = "This computer cannot install fonts for a single user (needs Windows 10 version 1809 or later).";
        d["✔  Đã cài bộ font Be Vietnam Pro."] = "✔  The Be Vietnam Pro fonts are installed.";
        d["Chưa cài. Bài PowerPoint dùng font Be Vietnam Pro sẽ bị PowerPoint đổi sang font khác."] = "Not installed. PowerPoint will replace Be Vietnam Pro with another font in songs that use it.";
        d["VIDEO TRONG LỄ"] = "VIDEO DURING MASS";
        d["Phím Tới phát video (áp dụng cho video chèn từ bây giờ)"] = "The Next key plays the video (applies to videos inserted from now on)";
        d["Bật: ở slide video, phím Tới đầu tiên phát video, phím Tới kế tiếp mới sang slide sau. Tắt: phải bấm vào hình video để phát. Nếu PowerPoint báo \"sửa chữa\" khi mở slide video, hãy tắt ô này rồi chèn lại video."]
            = "On: on a video slide, the first Next key plays the video and the following Next key moves to the next slide. Off: you must click the video picture to play it. If PowerPoint reports a \"repair\" when opening a video slide, turn this box off and insert the video again.";
        d["PHÍM VỀ ĐIỆP KHÚC"] = "REFRAIN KEY";
        d["Chỉ hiện các phím chữ chưa có tác dụng khác (không trùng phím chiếu của PowerPoint và phím của app). Có hiệu lực khi đang GO."]
            = "Only letter keys with no other use are listed (not the PowerPoint show keys or the app's own keys). Works while GO is on.";
        d["Phím này đã có tác dụng khác"] = "This key already has another use";
        d["Tự đổi theo lịch phụng vụ"] = "Follows the liturgical calendar";
        d["Hiện tại: {0}"] = "Now: {0}";
        d["Vọng, Chay"] = "Advent, Lent";
        d["CN III Vọng, IV Chay"] = "3rd Sun. of Advent, 4th Sun. of Lent";
        d["Giáng Sinh, Phục Sinh"] = "Christmas, Easter";
        d["Hiện Xuống, Tử đạo"] = "Pentecost, Martyrs";
        d["Đức Mẹ"] = "Our Lady";
        d["Tự chọn"] = "Optional";
        d["An táng"] = "Funerals";

        // ---- thẻ Màn xuất và Livestream (phần lớn là khung chờ các giai đoạn sau) ----
        d["MÀN XUẤT (TỰ NHẬN DIỆN)"] = "OUTPUT SCREENS (AUTO-DETECTED)";
        d["Tivi 1 · HDMI"] = "TV 1 · HDMI";
        d["Tivi 2 · HDMI"] = "TV 2 · HDMI";
        d["Tivi 3"] = "TV 3";
        d["Nhận diện"] = "Identify";
        d["Máy yếu hoặc chỉ có 1 cổng: xuất 1 màn"] = "Weak computer or only 1 port: use 1 screen";
        d["Hình chờ giáo xứ"] = "Parish waiting picture";
        d["Chọn hình"] = "Choose picture";
        d["LIVESTREAM"] = "LIVESTREAM";
        d["Qua OBS"] = "Through OBS";
        d["App tự phát"] = "App streams by itself";
        d["Địa chỉ OBS (ws://127.0.0.1:4455)"] = "OBS address (ws://127.0.0.1:4455)";
        d["Mật khẩu OBS WebSocket"] = "OBS WebSocket password";
        d["Lưu và thử kết nối"] = "Save and test connection";
        d["Khóa luồng YouTube"] = "YouTube stream key";
        d["Khóa luồng Facebook"] = "Facebook stream key";
        d["Máy quay · Micro · Chất lượng"] = "Camera · Microphone · Quality";
        d["Kiểm tra kết nối"] = "Test connection";
        d["Phát trực tiếp"] = "Go live";
        d["Giai đoạn 5.1"] = "Phase 5.1";
        d["Giai đoạn 7.3"] = "Phase 7.3";
        d["Giai đoạn 7.4"] = "Phase 7.4";
        d["Giai đoạn 7.5"] = "Phase 7.5";
        d["Giai đoạn 7.6"] = "Phase 7.6";
        d["Giai đoạn 8"] = "Phase 8";
        d["{0}: sẽ làm ở {1}"] = "{0}: coming in {1}";
        d["Chọn hình chờ giáo xứ (nên 16:9)"] = "Choose the parish waiting picture (16:9 recommended)";
        d["Hình ảnh"] = "Images";
        d["Đã đổi hình giáo xứ. Lần hiện kế tiếp sẽ dùng hình mới"] = "Parish picture changed. The next time it is shown it will use the new picture";
        d["Không dùng được hình này: "] = "This picture cannot be used: ";
        d["Đang thử..."] = "Testing...";
        d["Đã kết nối OBS "] = "Connected to OBS ";
        d["Không kết nối được: mở OBS, vào Tools > WebSocket Server Settings, bật server. "] = "Could not connect: open OBS, go to Tools > WebSocket Server Settings and turn the server on. ";

        // ---- thẻ Thư viện chung (khung chờ) ----
        d["ĐĂNG BÀI"] = "PUBLISH A SONG";
        d["Tên giáo xứ"] = "Parish name";
        d["[Tên bài] · mùa · phần lễ"] = "[Song title] · season · Mass part";
        d["Đăng lên"] = "Publish";
        d["ĐỒNG BỘ"] = "SYNC";
        d["[ ] Mùa Vọng  [ ] Giáng Sinh"] = "[ ] Advent  [ ] Christmas";
        d["[ ] Đáp ca  [ ] Hiệp lễ"] = "[ ] Responsorial Psalm  [ ] Communion";
        d["Đồng bộ phần đã chọn"] = "Sync selected parts";
        d["Đồng bộ tất cả"] = "Sync everything";
        d["Tiến độ: [số bài đã tải]"] = "Progress: [number of songs downloaded]";
        d["TRÙNG BÀI ĐÃ SỬA: [TÊN BÀI]"] = "EDITED SONG CONFLICT: [SONG TITLE]";
        d["Bản trên máy: [ngày sửa]"] = "This computer's version: [date edited]";
        d["Bản chung: [ngày sửa]"] = "Shared version: [date edited]";
        d["Giữ bản máy"] = "Keep this computer's version";
        d["Lấy bản chung"] = "Take the shared version";
        d["Giữ cả hai"] = "Keep both";
        d["Báo lỗi bài"] = "Report a song error";
        d["Ẩn bài"] = "Hide song";

        // ---- thẻ Giới thiệu ----
        d["ỨNG DỤNG PHI LỢI NHUẬN PHỤC VỤ GIÁO XỨ"] = "A NON-PROFIT APP SERVING PARISHES";
        d["SMass · Trình chiếu nhà thờ · phiên bản {0}.{1}.{2}"] = "SMass · Church Presentation · version {0}.{1}.{2}";
        d["Hướng dẫn một trang"] = "One-page guide";
        d["Gửi báo lỗi"] = "Send an error report";
        d["Kiểm tra cơ sở dữ liệu"] = "Check the database";
        d["Đang kiểm tra..."] = "Checking...";
        d["Không mở được cửa sổ báo lỗi: "] = "Could not open the error report window: ";
        d["BẢN MỚI"] = "NEW VERSION";
        d["Kiểm tra bản mới"] = "Check for a new version";
        d["Mở trang tải"] = "Open the download page";
        d["Bỏ qua bản này"] = "Skip this version";
        d["Tự kiểm tra khi mở app (tối đa mỗi ngày một lần; chỉ báo, không tải và không cài gì)"] = "Check automatically when the app opens (at most once a day; it only tells you, and downloads and installs nothing)";
        d["App không bao giờ tự cập nhật. Khi màn chiếu đang bật hoặc đang livestream thì không kiểm tra và không báo."] = "The app never updates itself. While the show screen is on or a livestream is running, it does not check or notify.";
        d["Đang hỏi GitHub..."] = "Asking GitHub...";
        d[" Trang tải có bộ cài SMass-Setup.exe (khuyên dùng)."] = " The download page has the SMass-Setup.exe installer (recommended).";
        d[" Trang tải có file SMass.exe."] = " The download page has the SMass.exe file.";
        d[" App không tự cài: tải về và cài khi rảnh, không cài trong giờ lễ. Cài lên bản cũ không làm mất thư viện và lễ đã soạn."] = " The app does not install it by itself: download and install it when you have time, not during Mass. Installing over the old version does not lose your library or prepared Masses.";
        d[" ĐANG CHIẾU hoặc LIVESTREAM: để xong lễ hãy cài."] = " A SHOW or LIVESTREAM is running: install after Mass.";
        d["Không mở được trình duyệt. Trang tải: "] = "Could not open the browser. Download page: ";
        d["Sẽ không nhắc bản {0} nữa. Bản mới hơn vẫn được nhắc."] = "You will not be reminded about version {0} again. Newer versions will still be announced.";
        d["Sẽ tự kiểm tra bản mới khi mở app (mỗi ngày một lần)"] = "The app will check for a new version when it opens (once a day)";
        d["Đã tắt tự kiểm tra bản mới"] = "Automatic checking for new versions is off";
        d["Đóng góp (không bao giờ hiện lên màn chiếu)"] = "Donations (never shown on the projection screen)";
        d["[QR ngân hàng]"] = "[Bank QR code]";
        d["Dòng chữ dưới mã QR (ví dụ: tên chủ tài khoản, ngân hàng)"] = "Text under the QR code (for example: account holder, bank)";
        d["Chọn ảnh QR…"] = "Choose QR picture…";
        d["Bỏ ảnh QR"] = "Remove QR picture";
        d["Đóng góp hoàn toàn tự nguyện; app miễn phí và đủ chức năng dù không đóng góp. App không giữ số tài khoản nào: hãy chọn đúng ảnh QR do ứng dụng ngân hàng của giáo xứ hoặc người nhận tạo ra. Mã này chỉ hiện ở màn Giới thiệu trên máy điều khiển, không có trên màn chiếu, livestream hay điện thoại điều khiển."]
            = "Donations are entirely voluntary; the app is free and fully functional even without donating. The app stores no account number: choose the QR picture created by the parish's or the recipient's banking app. This code only appears on the About screen of the control computer, never on the projection screen, livestream or the phone remote.";
        d["DỰ ÁN VÀ GIẤY PHÉP"] = "PROJECT AND LICENSES";
        d["SMass là phần mềm phi lợi nhuận, chạy offline, dùng các thành phần mã nguồn mở: Avalonia (MIT), QRCoder (MIT), Microsoft.Data.Sqlite (MIT) và font Be Vietnam Pro (SIL Open Font License 1.1). Chi tiết font: thư mục Assets/Fonts trong mã nguồn. FFmpeg và PowerPoint không đi kèm app; người dùng tự cài theo giấy phép của họ."]
            = "SMass is non-profit software that works offline and uses open-source components: Avalonia (MIT), QRCoder (MIT), Microsoft.Data.Sqlite (MIT) and the Be Vietnam Pro font (SIL Open Font License 1.1). Font details: the Assets/Fonts folder in the source code. FFmpeg and PowerPoint are not included with the app; users install them under their own licenses.";
        d["đổi mã QR đóng góp"] = "change the donation QR code";
        d["bỏ mã QR đóng góp"] = "remove the donation QR code";
        d["Chọn ảnh mã QR đóng góp (ảnh chụp mã từ ứng dụng ngân hàng, nên cắt vuông sát mã)"] = "Choose the donation QR picture (a screenshot of the code from a banking app, cropped square around the code)";
        d["Đã đổi mã QR đóng góp. Hãy quét thử bằng điện thoại cho chắc."] = "The donation QR code was changed. Please scan it with a phone to be sure.";
        d["Đã bỏ ảnh QR đóng góp."] = "The donation QR picture was removed.";
        d["Không bỏ được ảnh QR: "] = "Could not remove the QR picture: ";
    }

    static void FillPaste(Dictionary<string, string> d)
    {
        d["Dán lời và sao lưu"] = "Paste lyrics and back up";

        // ---- cột trái: dán lời ----
        d["DÁN LỜI TỰ CHIA SLIDE"] = "PASTE LYRICS, SLIDES ARE SPLIT AUTOMATICALLY";
        d["MẪU"] = "TEMPLATE";
        d["Tên bài (để trống thì lấy dòng đầu của lời)"] = "Song title (leave empty to use the first line of the lyrics)";
        d["[Dán lời vào đây, dòng trống là sang slide mới]"] = "[Paste the lyrics here; a blank line starts a new slide]";
        d["Tạo slide"] = "Create slides";
        d["Đoạn đầu là tựa bài (slide riêng). "] = "The first paragraph is the song title (its own slide). ";
        d["Không có slide tựa bài. "] = "There is no title slide. ";
        d["Đoạn bắt đầu bằng ĐK hoặc Điệp khúc được chèn lại sau mỗi câu. "] = "A paragraph starting with ĐK or Điệp khúc (refrain) is inserted again after each verse. ";
        d["Mỗi slide tối đa {0} dòng, đoạn dài hơn tự chia đều. "] = "Each slide has at most {0} lines; longer paragraphs are split evenly. ";
        d["Khi lưu, bài được gán phần lễ \"{0}\"."] = "When saved, the song is assigned the Mass part \"{0}\".";
        d["Đoạn đầu là điệp khúc nên chưa có tựa bài; app không tạo slide tựa. Muốn có tựa, thêm một đoạn tựa lên đầu."] = "The first paragraph is a refrain, so there is no song title; the app does not create a title slide. To have one, add a title paragraph at the top.";
        d["Có nhiều hơn một đoạn điệp khúc; đoạn đầu được dùng để chèn lại, các đoạn sau giữ nguyên chỗ."] = "There is more than one refrain paragraph; the first one is used for repeating, the others stay where they are.";
        d["Không thấy đoạn điệp khúc (bắt đầu bằng ĐK hoặc Điệp khúc) nên không chèn lại điệp khúc sau mỗi câu."] = "No refrain paragraph found (starting with ĐK or Điệp khúc), so the refrain is not repeated after each verse.";
        d["Có {0} slide, hơi nhiều: kiểm tra lại các dòng trống trong lời dán."] = "There are {0} slides, which is a lot: check the blank lines in the pasted lyrics.";
        d["Câu"] = "Verse";
        d["Đoạn"] = "Paragraph";
        d["Chưa có lời để chia. Dán lời vào ô bên trái (dòng trống là sang slide mới)."] = "There are no lyrics to split yet. Paste the lyrics in the box on the left (a blank line starts a new slide).";
        d["XEM TRƯỚC · {0} SLIDE"] = "PREVIEW · {0} SLIDES";
        d["Kiểm tra từng slide. Sai chỗ nào thì sửa lời (thêm hoặc bớt dòng trống) rồi bấm \"Xem trước\" lại. Hài lòng thì bấm \"Tạo slide\"."] = "Check each slide. If something is wrong, edit the lyrics (add or remove blank lines) and click \"Preview\" again. When you are happy, click \"Create slides\".";
        d["Dán lời ở bên trái rồi bấm \"Xem trước\": các slide sẽ hiện ở đây. Chỉ khi bấm \"Tạo slide\" app mới lưu file .pptx."] = "Paste the lyrics on the left and click \"Preview\": the slides appear here. The app only saves a .pptx file when you click \"Create slides\".";
        d["Chưa có lời để tạo slide"] = "There are no lyrics to make slides from";
        d["Đã hiện các slide ở bên phải. Xem lại rồi bấm \"Tạo slide\" lần nữa để lưu."] = "The slides are shown on the right. Check them, then click \"Create slides\" again to save.";
        d["Xem lại các slide rồi bấm Tạo slide lần nữa"] = "Check the slides, then click Create slides again";
        d["Nhập tên bài ở ô phía trên (mẫu này không có slide tựa nên app chưa biết tên bài)."] = "Enter the song title in the box above (this template has no title slide, so the app does not know the title).";
        d["Nhập tên bài trước"] = "Enter the song title first";
        d["Lưu file PowerPoint của bài"] = "Save the song's PowerPoint file";
        d["Không lưu được vào vị trí này (không phải thư mục trên máy). Chọn thư mục khác."] = "Cannot save to this location (it is not a folder on this computer). Choose another folder.";
        d["File này đã có trong thư viện nên giữ nguyên bài cũ (lời sẽ được đọc lại tự động)."] = "This file is already in the library, so the existing song is kept (the lyrics will be re-read automatically).";
        d["Đã thêm bài \"{0}\" vào thư viện (phần lễ {1})."] = "Added the song \"{0}\" to the library (Mass part: {1}).";
        d["Đã thêm bài \"{0}\" vào thư viện (chưa có mùa, phần lễ)."] = "Added the song \"{0}\" to the library (no season or Mass part yet).";
        d["Đã tạo {0} slide"] = "Created {0} slides";
        d[" (đè lên file cũ, bản cũ đã sao lưu)"] = " (overwrote the old file; the old copy was backed up)";
        d["\nFile: {0}\n{1}"] = "\nFile: {0}\n{1}";
        d["Không tạo được file: "] = "Could not create the file: ";
        d["Không tạo được file"] = "Could not create the file";

        // ---- cột phải: sao lưu và khôi phục ----
        d["SAO LƯU THƯ VIỆN"] = "LIBRARY BACKUP";
        d["Ổ USB"] = "USB DRIVE";
        d["Kèm file PowerPoint của bài"] = "Include the songs' PowerPoint files";
        d["Sao lưu ra USB"] = "Back up to USB";
        d["Khôi phục từ USB"] = "Restore from USB";
        d["KHÔI PHỤC TỪ GÓI NÀY?"] = "RESTORE FROM THIS PACKAGE?";
        d["Khôi phục và mở lại app"] = "Restore and reopen the app";
        d["Hủy"] = "Cancel";
        d["Gói sao lưu là một file .zip gồm: danh sách bài (tên, mùa, phần lễ, ngày đã hát, ⭐), cài đặt, điệp khúc đã đánh dấu và thứ tự lễ. Chọn kèm file PowerPoint thì máy khác khôi phục là mở được bài ngay, file nằm trong Tài liệu\\SMass. App giữ 10 gói không kèm file và 3 gói kèm file mới nhất trong USB."]
            = "A backup package is a .zip file containing: the song list (title, season, Mass part, dates sung, ⭐), settings, marked refrains and the Mass order. If you include the PowerPoint files, another computer can open the songs right after restoring; the files go in Documents\\SMass. The app keeps the 10 newest packages without files and the 3 newest packages with files on the USB.";
        d["XEM TRƯỚC"] = "PREVIEW";
        d["Quét lại"] = "Scan again";
        d["Chọn thư mục khác…"] = "Choose another folder…";
        d["Chưa thấy USB. Cắm USB vào rồi bấm \"Quét lại\". Với ổ cứng ngoài, bấm \"Chọn thư mục khác\"."] = "No USB drive found. Plug in a USB drive, then click \"Scan again\". For an external hard drive, click \"Choose another folder\".";
        d["Chọn ổ USB muốn lưu vào."] = "Choose the USB drive to save to.";
        d[" · còn trống {0} MB"] = " · {0} MB free";
        d["Sẽ lưu vào: "] = "Will be saved to: ";
        d["Lần sao lưu gần nhất: {0:dd/MM/yyyy HH:mm}"] = "Last backup: {0:dd/MM/yyyy HH:mm}";
        d["Lần sao lưu gần nhất: chưa sao lưu lần nào"] = "Last backup: never";
        d["{0} file, khoảng {1} MB"] = "{0} files, about {1} MB";
        d[" · {0} file không còn trên máy nên không kèm được"] = " · {0} files are no longer on this computer so they cannot be included";
        d["Chọn nơi lưu gói sao lưu (USB hoặc ổ cứng ngoài)"] = "Choose where to save the backup package (USB or external hard drive)";
        d["Chưa chọn nơi lưu. Cắm USB rồi bấm \"Quét lại\", hoặc bấm \"Chọn thư mục khác\"."] = "No save location chosen. Plug in a USB drive and click \"Scan again\", or click \"Choose another folder\".";
        d["Đang sao lưu, đừng rút USB..."] = "Backing up, do not unplug the USB drive...";
        d["Đang sao lưu {0}/{1}, đừng rút USB..."] = "Backing up {0}/{1}, do not unplug the USB drive...";
        d["Đã sao lưu {0} bài ({1} KB).\nFile: {2}\nBấm \"Safely Remove\" (Rút USB an toàn) trước khi rút USB ra."] = "Backed up {0} songs ({1} KB).\nFile: {2}\nClick \"Safely Remove\" (Eject) before unplugging the USB drive.";
        d["Đã sao lưu thư viện"] = "Library backed up";
        d["Không sao lưu được: "] = "Could not back up: ";
        d["Không sao lưu được"] = "Could not back up";
        d["Chọn gói sao lưu SMass (.zip)"] = "Choose a SMass backup package (.zip)";
        d["Gói sao lưu SMass"] = "SMass backup package";
        d["Đang kiểm tra gói sao lưu..."] = "Checking the backup package...";
        d["Không dùng được gói này:\n"] = "This package cannot be used:\n";
        d["Khôi phục sẽ THAY toàn bộ thư viện, cài đặt và thứ tự lễ hiện có trên máy này bằng nội dung của gói. "] = "Restoring will REPLACE the whole library, settings and Mass order on this computer with the contents of the package. ";
        d["Dữ liệu hiện tại không bị mất: app giữ lại 3 bản gần nhất trong thư mục before-restore (cạnh file library.db). "] = "Your current data is not lost: the app keeps the 3 most recent copies in the before-restore folder (next to library.db). ";
        d["Sau khi bấm, app tự đóng và mở lại. Đừng khôi phục khi đang chiếu lễ."] = "After you click, the app closes and reopens by itself. Do not restore during Mass.";
        d["Không đọc được gói: "] = "Could not read the package: ";
        d["khôi phục và thay toàn bộ thư viện"] = "restore and replace the whole library";
        d["Đã chuẩn bị khôi phục. Hãy đóng SMass rồi mở lại: thư viện từ gói sẽ vào chỗ ngay khi mở."] = "The restore is ready. Close SMass and open it again: the library from the package takes its place as soon as the app starts.";
        d["Không khôi phục được: "] = "Could not restore: ";
    }
}
