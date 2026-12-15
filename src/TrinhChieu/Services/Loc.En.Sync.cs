namespace TrinhChieu.Services;

/// <summary>Phần 6b (14.6b): bản dịch tiếng Anh cho Điều khiển bằng điện thoại (mã QR), Thư viện chung (đồng bộ, bài trùng) và Đăng lên thư viện chung. Thông điệp từ LibrarySync, RemoteServer dịch ở 14.7.</summary>
public static partial class Loc
{
    static void FillSync(Dictionary<string, string> d)
    {
        d["Điều khiển bằng điện thoại"] = "Control with a phone";
        d["Máy chưa vào mạng Wi-Fi hoặc mạng dây nên chưa tạo được mã."] = "This computer is not on a Wi-Fi or wired network, so no code can be made yet.";
        d["Điện thoại vào cùng Wi-Fi với máy này rồi quét mã:"] = "Join the same Wi-Fi as this computer with the phone, then scan the code:";
        d["Ẩn mã QR chỉ xem"] = "Hide the view-only QR code";
        d["Mã QR chỉ xem (cho người phụ trách livestream, ca đoàn)"] = "View-only QR code (for the livestream operator, choir)";
        d["Mã này chỉ cho xem slide, tên bài, đồng hồ và danh sách lễ. Điện thoại quét mã này không điều khiển được gì, kể cả khi tự sửa địa chỉ. Bấm \"Ngắt mọi điện thoại\" thì cả hai mã đổi mới."] = "This code only lets people see the slides, song title, clock and Mass order. A phone that scans it cannot control anything, even by editing the address. Clicking \"Disconnect all phones\" changes both codes.";
        d["Điện thoại đang nối"] = "Connected phones";
        d["Chưa có điện thoại nào nối (hoặc đã quá 2 phút không thấy)."] = "No phone is connected (or none has been seen for over 2 minutes).";
        d["Chỉ xem (mã QR chỉ xem)"] = "View only (view-only QR code)";
        d["Chỉ xem"] = "View only";
        d["Điều khiển"] = "Control";
        d["Điện thoại"] = "Phone";
        d["Cho điều khiển"] = "Allow control";
        d["Máy này vào bằng mã QR chỉ xem. Muốn cho điều khiển, bảo họ quét mã QR điều khiển ở trên."] = "This phone joined with the view-only QR code. To allow control, ask them to scan the control QR code above.";
        d["Cho điện thoại này bấm được Tới, Lui, Màn đen... trên màn chiếu."] = "Let this phone press Next, Back, Black screen... on the show screen.";
        d["Điện thoại này chỉ xem được, bấm nút không có tác dụng."] = "This phone can only view; pressing buttons has no effect.";
        d["Ngắt"] = "Disconnect";
        d["Làm mới danh sách"] = "Refresh the list";
        d["Ngắt mọi điện thoại"] = "Disconnect all phones";
        d["Quét được mà không mở được trang? Windows Firewall đang chặn:\n1. Khi Windows hỏi, đánh dấu \"Private networks\" rồi bấm \"Allow access\".\n2. Lỡ bấm Cancel: mở Start, gõ \"Allow an app through Windows Firewall\" > Change settings > tìm SMass, đánh dấu Private.\n3. Wi-Fi nhà thờ phải để là mạng Private: Settings > Network & Internet > Wi-Fi > tên mạng > Private."] = "Scanned but the page will not open? Windows Firewall is blocking it:\n1. When Windows asks, tick \"Private networks\" and click \"Allow access\".\n2. If you clicked Cancel: open Start, type \"Allow an app through Windows Firewall\" > Change settings > find SMass and tick Private.\n3. The church Wi-Fi must be set as a Private network: Settings > Network & Internet > Wi-Fi > the network name > Private.";
        d["{0} · {1} · nối từ {2:HH:mm}, thấy lần cuối {3} giây trước"] = "{0} · {1} · connected since {2:HH:mm}, last seen {3} seconds ago";
        d["Thư viện chung"] = "Shared library";
        d["Địa chỉ máy chủ (https://...workers.dev)"] = "Server address (https://...workers.dev)";
        d["Tên giáo xứ"] = "Parish name";
        d["Mật khẩu đăng ký"] = "Registration password";
        d["Đăng ký"] = "Register";
        d["Đang xem danh sách..."] = "Reading the list...";
        d["Không có bài mới"] = "No new songs";
        d["Chọn bài muốn lấy:"] = "Choose the songs to download:";
        d["Lấy bài đã chọn"] = "Download the chosen songs";
        d["Báo lỗi"] = "Report an error";
        d["Ẩn"] = "Hide";
        d["Đã báo"] = "Reported";
        d["Bài trùng"] = "Duplicate song";
        d["Dùng bản chung (bản cũ được sao lưu)"] = "Use the shared version (the old one is backed up)";
        d["Giữ bản trong máy"] = "Keep this computer's version";
        d["Giữ cả hai"] = "Keep both";
        d["Để sau"] = "Later";
        d["Đăng lên thư viện chung"] = "Upload to shared library";
        d["Chưa đăng ký: bấm \"Đồng bộ tất cả\" để đăng ký trước."] = "Not registered: click \"Sync everything\" to register first.";
        d["Lọc theo tên file"] = "Filter by file name";
        d["Đăng bài đã chọn"] = "Publish the chosen songs";
        d["Chưa chọn bài nào"] = "No song chosen";
        d["\"{0}\" trên thư viện chung khác với bản trong máy:\n{1}"] = "\"{0}\" in the shared library differs from the version on this computer:\n{1}";
        d["Đang lấy {0}/{1}: {2}"] = "Downloading {0}/{1}: {2}";
        d["Xong: lấy {0} bài"] = "Done: downloaded {0} songs";
        d[", {0} bài không lấy"] = ", {0} songs not downloaded";
        d["Dừng sau {0} bài: {1}. Bấm đồng bộ lại để làm tiếp."] = "Stopped after {0} songs: {1}. Click sync again to continue.";
        d["Đang đăng: {0}"] = "Publishing: {0}";
        d["Không đồng bộ được: "] = "Could not sync: ";
        d["Không gửi được: "] = "Could not send: ";
        d["\nDừng: "] = "\nStopped: ";
    }
}
