namespace TrinhChieu.Services;

/// <summary>Phần 5 (14.5): bản dịch tiếng Anh cho hộp thoại nhóm 1: Kiểm tra trước lễ, Hướng dẫn nhanh, Lịch phụng vụ (cùng Lễ riêng của giáo xứ),
/// Cảnh báo thoát, Mã PIN và Khôi phục chỗ sửa dở. Tên ngày phụng vụ, thứ ngày tháng, màu áo lễ và tên mùa trong Lịch phụng vụ dịch ở 14.8;
/// chữ do dịch vụ trả về (tóm tắt PowerPoint, kiểm tra OBS...) dịch ở 14.7.</summary>
public static partial class Loc
{
    static void FillDialogs(Dictionary<string, string> d)
    {
        // ---- Kiểm tra trước lễ ----
        d["Kiểm tra trước lễ"] = "Pre-Mass check";
        d["Màn hình"] = "Screen";
        d["File bài hát"] = "Song files";
        d["Phần chưa có bài"] = "Parts without a song";
        d["Cỡ chữ"] = "Text size";
        d["Font SMass"] = "SMass fonts";
        d["Ổ đĩa"] = "Disk";
        d["Pin"] = "Battery";
        d["Mạng"] = "Network";
        d[": không kiểm tra được"] = ": could not be checked";
        d["Đã thấy màn hình thứ hai"] = "A second screen was found";
        d["Chưa thấy tivi / máy chiếu"] = "No TV / projector found";
        d["Lễ đang soạn chưa có bài"] = "The Mass being prepared has no songs yet";
        d["Đủ file cho {0} bài"] = "All files present for {0} songs";
        d["THIẾU FILE: "] = "MISSING FILES: ";
        d["Phần nào cũng đã có bài"] = "Every part has a song";
        d["Chưa có bài: "] = "No song yet: ";
        d["{0} (slide {1})"] = "{0} (slide {1})";
        d["Không thấy slide chữ quá nhỏ hoặc tràn khung"] = "No slides with text that is too small or overflowing";
        d["Chữ quá nhỏ hoặc tràn: "] = "Text too small or overflowing: ";
        d["Không thiếu font (file .pptx, .ppsx)"] = "No fonts missing (.pptx, .ppsx files)";
        d["Thiếu font: "] = "Missing fonts: ";
        d["Bộ font SMass: bỏ qua (cần Windows 10 bản 1809 trở lên)"] = "SMass fonts: skipped (needs Windows 10 version 1809 or later)";
        d["Đã cài bộ font SMass cho PowerPoint"] = "The SMass fonts are installed for PowerPoint";
        d["CHƯA CÀI bộ font SMass: vào Cài đặt > Giao diện > Cài bộ font của SMass (chỉ cần nếu bài dùng font Be Vietnam Pro)"] = "SMass fonts NOT INSTALLED: go to Settings > Appearance > Install the SMass fonts (only needed if songs use the Be Vietnam Pro font)";
        d["Ổ đĩa còn trống {0:0.0} GB"] = "Disk has {0:0.0} GB free";
        d["Không đọc được nguồn điện"] = "Could not read the power status";
        d["Đang cắm điện"] = "Plugged in";
        d["CHƯA CẮM ĐIỆN"] = "NOT PLUGGED IN";
        d[" · pin {0}%"] = " · battery {0}%";
        d["Có kết nối mạng"] = "Network connected";
        d["Không có mạng (chiếu trong nhà thờ vẫn được)"] = "No network (showing in church still works)";
        d["…  Đang kiểm tra OBS"] = "…  Checking OBS";
        d["✖  OBS: không kiểm tra được"] = "✖  OBS: could not be checked";
        d["OBS: chưa bật (bỏ qua nếu không phát trực tiếp)"] = "OBS: not turned on (ignore this if you do not livestream)";

        // ---- Hướng dẫn nhanh ----
        d["Hướng dẫn nhanh"] = "Quick guide";
        d["Chọn loại buổi"] = "Choose the type of service";
        d["Ở màn Thư viện, phần soạn lễ: chọn mẫu Chúa nhật, Lễ cưới hoặc An táng."] = "On the Library screen, in the Mass planner: choose the Sunday, Wedding or Funeral template.";
        d["Chọn ngày lễ"] = "Pick the Mass date";
        d["Bấm ô \"Chọn ngày lễ\"; app hiện tên ngày phụng vụ và lọc đúng mùa."] = "Click the \"Pick the Mass date\" box; the app shows the liturgical day name and filters songs for the right season.";
        d["Mở thư viện bài hát"] = "Open the song library";
        d["Bấm \"Thư viện\" ở cuối thanh bên. Gõ tên hoặc lời để tìm, không cần dấu."] = "Click \"Library\" at the bottom of the side bar. Type a title or lyrics to search; accents are not needed.";
        d["Thêm bài vào Nhập lễ"] = "Add a song to the Entrance";
        d["Kéo thẻ bài vào ô, hoặc bấm \"Chọn câu\" trên ô để lấy từng câu và lặp ĐK."] = "Drag a song card into the slot, or click \"Pick verses\" on the slot to take single verses and repeat the refrain.";
        d["Thêm kinh"] = "Add a prayer";
        d["Bấm \"Kinh\" trên ô cần thêm, chọn kinh rồi bấm \"Thêm vào lễ\"."] = "Click \"Prayer\" on the slot, choose a prayer, then click \"Add to the Mass\".";
        d["Sửa chữ ngay trên trang"] = "Edit text right on the slide";
        d["Ở màn chiếu, nhấn đúp vào chữ trên khung xem trước. App tự lưu."] = "On the show screen, double-click the text in the preview. The app saves automatically.";
        d["Đổi giao diện chiếu"] = "Change the slide style";
        d["Bấm \"Giao diện chiếu\" để chọn màu và font. Áp cho slide tạo sau đó."] = "Click \"Slide style\" to choose colours and font. It applies to slides created afterwards.";
        d["Bắt đầu chiếu"] = "Start showing";
        d["Bấm \"▶ Đưa lên màn chiếu\", bật màn chiếu rồi bấm GO."] = "Click \"▶ Send to show screen\", turn the show screen on, then click GO.";
        d["Chuyển trang khi chiếu"] = "Turn slides while showing";
        d["Dùng phím → và ←. Bấm F1 để xem đủ phím tắt."] = "Use the → and ← keys. Press F1 to see all shortcuts.";
        d["Dừng chiếu"] = "Stop showing";
        d["Bấm Esc rồi xác nhận."] = "Press Esc, then confirm.";
        d["Chỉ chỗ"] = "Show me";
        d["Chuyển sang đúng màn hình và làm nút cần bấm nhấp nháy"] = "Go to the right screen and make the button to click blink";
        d["Tạo bài tập mẫu \"Hát Lên Mừng Chúa\""] = "Create the practice song \"Hát Lên Mừng Chúa\"";
        d["Thêm một bài hát ngắn vào thư viện để tập thêm bài vào lễ, chọn câu và sửa chữ"] = "Add a short song to the library to practise adding songs to the Mass, picking verses and editing text";
        d["Đã thêm bài tập mẫu vào thư viện. Ở màn Thư viện gõ \"Hat Len\" vào ô tìm để thấy bài."] = "The practice song was added to the library. On the Library screen type \"Hat Len\" in the search box to find it.";
        d["Bài tập mẫu đã có trong thư viện. Ở màn Thư viện gõ \"Hat Len\" vào ô tìm."] = "The practice song is already in the library. On the Library screen type \"Hat Len\" in the search box.";
        d["Không tạo được bài tập mẫu: "] = "Could not create the practice song: ";
        d["Bắt đầu nhanh {0}/{1}"] = "Quick start {0}/{1}";

        // ---- Lịch phụng vụ và Lễ riêng của giáo xứ ----
        d["Lịch phụng vụ"] = "Liturgical calendar";
        d["Tháng trước (PageUp)"] = "Previous month (PageUp)";
        d["Tháng sau (PageDown)"] = "Next month (PageDown)";
        d["Về ngày hôm nay (Home)"] = "Go to today (Home)";
        d["Hôm nay"] = "Today";
        d["hôm nay"] = "today";
        d["Mùa"] = "Season";
        d["Bậc lễ"] = "Rank";
        d["Năm phụng vụ"] = "Liturgical year";
        d["Ghi chú"] = "Note";
        d["Soạn lễ cho ngày này"] = "Plan the Mass for this day";
        d["Đặt ngày này làm ngày lễ đang soạn: app điền tên lễ và lọc đúng mùa"] = "Set this day as the Mass date being planned: the app fills in the Mass name and filters for the right season";
        d["Không đặt được ngày lễ: "] = "Could not set the Mass date: ";
        d["Bài đọc của ngày"] = "Readings of the day";
        d["Bài đọc đã nhập"] = "Readings entered";
        d["{0}: {1}"] = "{0}: {1}";
        d["{0}: (có chữ, chưa ghi tham chiếu)"] = "{0}: (text entered, no reference given)";
        d[" · nguồn: {0}"] = " · source: {0}";
        d["Bài đọc ngày này…"] = "Readings for this day…";
        d["Nhập tay bài đọc, Đáp ca, Alleluia và Tin Mừng của ngày đang chọn"] = "Enter by hand the readings, Responsorial Psalm, Alleluia and Gospel of the selected day";
        d["Không mở được: "] = "Could not open: ";
        d["Nhập bài đọc từ file…"] = "Import readings from a file…";
        d["Nhập bài đọc của nhiều ngày một lần từ file chữ .txt (mã UTF-8) hoặc .pptx, cho giáo xứ soạn sẵn cả năm hoặc không có mạng ở nhà thờ"] = "Import the readings of many days at once from a .txt (UTF-8) or .pptx file, for parishes that prepare the whole year ahead or have no network in church";
        d["Chọn file bài đọc (.txt hoặc .pptx)"] = "Choose a readings file (.txt or .pptx)";
        d["File bài đọc"] = "Readings file";
        d["Không lấy được đường dẫn file"] = "Could not get the file path";
        d["Không nhập được: "] = "Could not import: ";
        d["Lễ riêng của giáo xứ…"] = "Parish's own feasts…";
        d["Thêm hoặc sửa các lễ riêng của giáo xứ (ví dụ lễ bổn mạng), lặp lại mỗi năm"] = "Add or edit the parish's own feasts (for example the patron saint's feast), repeated every year";
        d["Lịch tính offline theo Lịch chung và lệ Việt Nam. Chưa có lễ nhớ các thánh; chủ dự án cần đối chiếu với lịch giấy của giáo phận."] = "The calendar is calculated offline from the General Calendar and Vietnamese norms. Memorials of the saints are not included yet; the project owner must check it against the diocese's printed calendar.";
        d["Lễ riêng của giáo xứ"] = "Parish's own feasts";
        d["Ngày"] = "Day";
        d["Tháng"] = "Month";
        d["Tên lễ, ví dụ Lễ bổn mạng giáo xứ"] = "Feast name, e.g. Parish patron's feast";
        d["+ Thêm lễ"] = "+ Add feast";
        d["Lưu"] = "Save";
        d["Lễ riêng lặp lại mỗi năm vào cùng ngày tháng (ví dụ lễ bổn mạng). Chủ dự án nhập theo lịch chính thức của giáo phận."] = "Parish feasts repeat every year on the same date (for example the patron saint's feast). The project owner enters them from the diocese's official calendar.";
        d["Ngày của lễ riêng"] = "Day of the parish feast";
        d["Tháng của lễ riêng"] = "Month of the parish feast";
        d["Tên lễ riêng"] = "Parish feast name";
        d["Màu áo lễ"] = "Vestment colour";
        d["Xoá lễ này khỏi danh sách (chỉ có hiệu lực sau khi bấm Lưu)"] = "Remove this feast from the list (takes effect only after you click Save)";
        d["Dòng {0}: ngày và tháng phải là số."] = "Row {0}: day and month must be numbers.";
        d["Dòng {0}: {1}"] = "Row {0}: {1}";
        d["Dòng {0}: ngày {1}/{2} đã có lễ riêng khác."] = "Row {0}: {1}/{2} already has another parish feast.";
        d["Không lưu được: "] = "Could not save: ";

        // ---- Cảnh báo thoát ----
        d["Cảnh báo thoát"] = "Exit warning";
        d["TIẾP TỤC SỬ DỤNG"] = "KEEP USING THE APP";
        d["THOÁT APP"] = "EXIT THE APP";
        d["⚠ BẠN MUỐN TẮT APP?"] = "⚠ DO YOU WANT TO CLOSE THE APP?";
        d["Nếu đang trong giờ lễ, hãy bấm TIẾP TỤC SỬ DỤNG."] = "If Mass is in progress, click KEEP USING THE APP.";
        d["App đang PHÁT TRỰC TIẾP. Thoát app là ngắt livestream."] = "The app is LIVESTREAMING. Closing the app stops the livestream.";

        // ---- Mã PIN ----
        d["Mã PIN"] = "PIN code";
        d["đổi hoặc bỏ PIN"] = "change or remove the PIN";
        d["Nhập PIN để {0}"] = "Enter the PIN to {0}";
        d["Sai quá nhiều lần, đợi 30 giây rồi thử lại."] = "Too many wrong attempts; wait 30 seconds and try again.";
        d["PIN không đúng."] = "Wrong PIN.";
        d["Quên PIN"] = "Forgot PIN";
        d["Đồng ý"] = "OK";
        d["Quên PIN: nhập mã đặt lại đã chép lúc đặt PIN"] = "Forgot PIN: enter the reset code you wrote down when you set the PIN";
        d["Đã bỏ PIN. Vào Cài đặt để đặt PIN mới."] = "The PIN was removed. Go to Settings to set a new PIN.";
        d["Mã đặt lại không đúng."] = "Wrong reset code.";
        d["Mất cả mã đặt lại: đóng app, xoá file %AppData%\\TrinhChieu\\pin.json rồi mở lại."] = "Lost the reset code too: close the app, delete the file %AppData%\\TrinhChieu\\pin.json, then open the app again.";
        d["Bỏ PIN"] = "Remove PIN";
        d["Đặt PIN mới (4 đến 8 chữ số)"] = "Set a new PIN (4 to 8 digits)";
        d["PIN phải gồm 4 đến 8 chữ số."] = "The PIN must have 4 to 8 digits.";
        d["Hai lần nhập không giống nhau."] = "The two entries do not match.";
        d["Không lưu được PIN: "] = "Could not save the PIN: ";
        d["PIN mới"] = "New PIN";
        d["Nhập lại PIN"] = "Re-enter the PIN";
        d["Đã bỏ PIN"] = "The PIN was removed";
        d["Lưu PIN"] = "Save PIN";
        d["Đã đặt PIN. Chép mã đặt lại này ra giấy, app chỉ hiện một lần:"] = "The PIN is set. Write this reset code on paper; the app shows it only once:";
        d["Đã chép xong"] = "I have written it down";

        // ---- Khôi phục chỗ sửa dở và thông báo ở cửa sổ chính ----
        d["Có chỗ sửa chưa lưu"] = "Unsaved edits found";
        d["Lần trước app tắt khi bạn đang sửa một file trong PowerPoint, chỗ sửa chưa được lưu vào file gốc:"] = "Last time the app closed while you were editing a file in PowerPoint, and the edits were not saved to the original file:";
        d["Lần trước app tắt khi bạn đang sửa {0} file trong PowerPoint, chỗ sửa chưa được lưu vào file gốc:"] = "Last time the app closed while you were editing {0} files in PowerPoint, and the edits were not saved to the original files:";
        d["  (file gốc đã bị đổi, bản sửa sẽ lưu thành file mới)"] = "  (the original file has changed; the edited copy will be saved as a new file)";
        d["… và {0} file nữa"] = "… and {0} more files";
        d["Khôi phục: chép chỗ sửa vào file gốc (app sao lưu file gốc trước, giữ 3 bản cũ). \"Để sau\" không đụng tới file nào, lần mở app sau sẽ hỏi lại."] = "Restore: copy the edits into the original file (the app backs up the original first and keeps 3 old copies). \"Later\" touches no file; the app will ask again next time it opens.";
        d["Khôi phục"] = "Restore";
        d["Bỏ chỗ sửa dở"] = "Discard the edits";
        d["Để sau"] = "Later";
        d["Đã bỏ chỗ sửa dở"] = "The unsaved edits were discarded";
        d["Đã khôi phục {0} file"] = "Restored {0} files";
        d["Có bản mới {0} (đang dùng {1}). Xem ở Cài đặt > Giới thiệu > Kiểm tra bản mới. App không tự cài, hãy cài ngoài giờ lễ."] = "A new version {0} is available (you have {1}). See Settings > About > Check for a new version. The app does not install it by itself; install it outside Mass hours.";
    }
}
