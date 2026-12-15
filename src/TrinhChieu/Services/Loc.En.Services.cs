namespace TrinhChieu.Services;

/// <summary>Phần 7 (14.7): bản dịch tiếng Anh cho thông điệp do các dịch vụ (Services) trả về, làm từng phần.
/// 7a: kiểm tra bản mới (UpdateCheck), sao lưu/khôi phục thư viện (LibraryBackup), gói lễ (ServicePackage), ảnh QR (DonateQr),
/// bản làm việc khi sửa trong PowerPoint (WorkCopy), tiến trình đang giữ file (FileLockInfo), PIN, sao lưu file.
/// 7b: cơ sở dữ liệu thư viện (LibraryDb), sách hát (SongBookStore), chuyển .ppt (DeckConvert), chọn slide (DeckPick),
/// đồng bộ và đăng lên thư viện chung (LibrarySync), đo lệch tiếng/hình (LiveSync).
/// 7c: phát trực tiếp (thiết bị, địa chỉ và khoá luồng, bộ phát, tải máy, bố cục, nối lại, OBS, FFmpeg).
/// 7d: các dịch vụ còn lại, làm từng phần. 7d-1: PowerPoint (PowerPointService), chèn video (VideoSlide), sửa chữ (SlideEditor), ghi .pptx (PptxWriter).
/// 7d-2: lịch và ngày phụng vụ (LiturgyDay, LiturgyCalendar). 7d-3: thứ tự lễ (OrderStore), bài đọc (ReadingFetcher, ReadingImport).</summary>
public static partial class Loc
{
    static void FillServices(Dictionary<string, string> d)
    {
        FillServices7a(d);
        FillServices7b(d);
        FillServices7c(d);
        FillServices7d(d);
        FillServices7d4(d);
        FillServices7d4b(d);
    }

    static void FillServices7a(Dictionary<string, string> d)
    {
        // ---- Kiểm tra bản mới (UpdateCheck) ----
        d["Chưa có bản phát hành nào để so (hoặc bản mới nhất chưa đọc được)."] = "There is no release to compare with yet (or the latest release could not be read).";
        d["Có bản mới {0} (đang dùng {1})."] = "New version {0} is available (you are using {1}).";
        d["Đang dùng bản mới nhất ({0})."] = "You are using the latest version ({0}).";
        d["Chưa có bản phát hành nào trên GitHub (hoặc kho đang ở chế độ riêng tư)."] = "There is no release on GitHub yet (or the repository is private).";
        d["GitHub tạm từ chối vì hỏi quá nhiều lần. Thử lại sau ít phút."] = "GitHub temporarily refused because too many requests were made. Try again in a few minutes.";
        d["GitHub trả lỗi {0}. Thử lại sau."] = "GitHub returned error {0}. Try again later.";
        d["Quá thời gian chờ GitHub. Kiểm tra mạng rồi thử lại."] = "Timed out waiting for GitHub. Check your network and try again.";
        d["Không nối được Internet nên chưa kiểm tra được. App vẫn dùng bình thường."] = "Could not connect to the Internet, so the check could not be done. The app still works as usual.";
        d["Không đọc được thông tin bản mới: "] = "Could not read the new version information: ";

        // ---- Sao lưu / khôi phục thư viện (LibraryBackup) ----
        d["Ổ đích không đủ chỗ: cần khoảng {0} MB, còn {1} MB."] = "Not enough space on the destination drive: about {0} MB needed, {1} MB free.";
        d["Gói vừa ghi đọc lại không khớp: "] = "The backup just written does not match when read back: ";
        d["Đây không phải gói sao lưu của SMass (thiếu manifest.json)."] = "This is not an SMass backup (manifest.json is missing).";
        d["manifest.json trong gói bị hỏng."] = "manifest.json in the backup is damaged.";
        d["Gói này tạo bởi bản SMass mới hơn, hãy cập nhật app rồi thử lại."] = "This backup was made by a newer version of SMass. Update the app and try again.";
        d["Thư viện trong gói thuộc bản app mới hơn bản đang chạy, hãy cập nhật app rồi thử lại."] = "The library in this backup belongs to a newer app version than the one running. Update the app and try again.";
        d["Gói thiếu cơ sở dữ liệu thư viện (library.db)."] = "The backup is missing the library database (library.db).";
        d["Tên file lạ trong gói: "] = "Unexpected file name in the backup: ";
        d["Gói thiếu file "] = "The backup is missing the file ";
        d["Không đọc được {0}: {1}"] = "Could not read {0}: {1}";
        d["File {0} trong gói bị hỏng hoặc bị sửa (dấu vân tay không khớp)."] = "The file {0} in the backup is damaged or has been modified (checksum does not match).";
        d["Cơ sở dữ liệu trong gói không mở được hoặc bị lỗi: "] = "The database in the backup cannot be opened or is damaged: ";
        d["Thư viện trong gói thuộc bản app mới hơn bản đang chạy."] = "The library in this backup belongs to a newer app version than the one running.";
        d["Không mở được file sao lưu: "] = "Could not open the backup file: ";
        d["không rõ ngày"] = "date unknown";
        d[", {0} file thứ tự lễ"] = ", {0} Mass order files";
        d[" · máy {0}"] = " · computer {0}";
        d[" · bản SMass {0}"] = " · SMass version {0}";
        d["{0} bài trong thư viện"] = "{0} songs in the library";
        d[", có cài đặt"] = ", with settings";
        d[", có điệp khúc đã đánh dấu"] = ", with marked refrains";
        d["\nCó kèm {0} file PowerPoint."] = "\nIncludes {0} PowerPoint files.";
        d["\nKhông kèm file PowerPoint."] = "\nNo PowerPoint files included.";
        d["Gói có kèm file nhưng không đổi được đường dẫn."] = "The backup includes files but their paths could not be updated.";
        d["Đã khôi phục thư viện"] = "The library has been restored";
        d[" từ bản sao lưu {0}"] = " from the backup of {0}";
        d[" ({0} bài). Dữ liệu cũ của máy này được giữ ở {1}."] = " ({0} songs). This computer's previous data is kept in {1}.";
        d["Khôi phục không thành công, thư viện cũ của máy được giữ nguyên. Lý do: "] = "The restore did not succeed; this computer's previous library was left untouched. Reason: ";
        d["không ghi được vào ổ này (USB bị khóa ghi hoặc không đủ quyền). Gạt khóa ghi trên USB hoặc chọn nơi khác."] = "cannot write to this drive (the USB is write-protected or you lack permission). Slide the write-protect switch on the USB or choose another location.";
        d["không thấy ổ USB, có thể đã rút ra. Cắm lại rồi thử lại."] = "the USB drive was not found; it may have been unplugged. Plug it back in and try again.";
        d["gói lớn hơn 4 GB nên USB định dạng FAT32 không chứa được. Dùng USB exFAT/NTFS, hoặc bỏ chọn \"Kèm file PowerPoint\"."] = "the backup is larger than 4 GB, so a FAT32 USB cannot hold it. Use an exFAT/NTFS USB, or untick \"Include PowerPoint files\".";
        d["ổ đích đã đầy. Xóa bớt file trong USB hoặc dùng USB khác."] = "the destination drive is full. Delete some files on the USB or use another one.";

        // ---- Gói lễ (ServicePackage) ----
        d["Gói lễ khoảng {0} MB, gần hoặc quá 4 GB: USB định dạng FAT32 sẽ không chứa nổi. Hãy bỏ bớt hoặc nén video, hoặc dùng USB định dạng exFAT/NTFS."] = "The Mass package is about {0} MB, close to or over 4 GB: a FAT32 USB cannot hold it. Remove or compress some videos, or use an exFAT/NTFS USB.";
        d["Gói lễ khoảng {0} MB (thường do video): xuất và chép ra USB sẽ lâu. Nén video nhỏ lại nếu được."] = "The Mass package is about {0} MB (usually because of videos): exporting and copying to USB will take a while. Compress the videos if you can.";
        d["Đây không phải gói lễ"] = "This is not a Mass package";
        d["Gói lễ bị hỏng"] = "The Mass package is damaged";
        d["Gói từ bản app mới hơn"] = "This package comes from a newer version of the app";

        // ---- Ảnh mã QR đóng góp (DonateQr) ----
        d["Chỉ nhận ảnh .png, .jpg hoặc .bmp (ảnh chụp mã QR từ ứng dụng ngân hàng)."] = "Only .png, .jpg or .bmp images are accepted (a picture of the QR code from your banking app).";
        d["File ảnh rỗng."] = "The image file is empty.";
        d["Ảnh quá lớn ({0} MB). Mã QR chỉ cần vài trăm KB, hãy cắt sát mã rồi chọn lại."] = "The image is too large ({0} MB). A QR code needs only a few hundred KB; crop closely around the code and choose again.";
        d["Ảnh không vuông. Nên cắt sát mã QR để người quét thấy rõ và quét nhanh."] = "The image is not square. Crop closely around the QR code so it is easy to see and scan quickly.";

        // ---- Bản làm việc khi sửa trong PowerPoint (WorkCopy) ----
        d["Chưa tự lưu được: "] = "Could not auto-save yet: ";
        d["Chưa lưu được chỗ sửa trong PowerPoint: "] = "Could not save your edits from PowerPoint yet: ";
        d["File gốc đã bị đổi ở nơi khác trong lúc bạn sửa nên SMass KHÔNG đè. Bản sửa của bạn được lưu thành: {0}"] = "The original file was changed elsewhere while you were editing, so SMass did NOT overwrite it. Your edited copy was saved as: {0}";
        d["File gốc đã bị đổi ở nơi khác và không lưu được bản sửa cạnh nó. Bản sửa vẫn còn ở: "] = "The original file was changed elsewhere and the edited copy could not be saved next to it. Your edited copy is still at: ";
        d["Không ghi đè được file gốc."] = "Could not overwrite the original file.";
        d[" Bản sửa vẫn còn nguyên, bấm Lưu lại sau khi xử lý. ("] = " Your edits are still safe; click Save again once it is sorted out. (";
        d["File gốc đã bị đổi ở nơi khác nên SMass không đè. Bản sửa của bạn được lưu thành: "] = "The original file was changed elsewhere, so SMass did not overwrite it. Your edited copy was saved as: ";
        d["Đã khôi phục chỗ sửa dở vào file gốc, bản cũ được giữ lại (tối đa 3 bản)"] = "The unfinished edits were restored into the original file; the old version was kept (up to 3 copies)";
        d["Chưa khôi phục được (bản sửa vẫn còn nguyên ở "] = "Could not restore yet (your edits are still intact at ";

        // ---- Tiến trình đang giữ file (FileLockInfo), PIN, sao lưu file ----
        d["SMass (chính app này)"] = "SMass (this app itself)";
        d["tiến trình "] = "process ";
        d["Đang bị giữ bởi: "] = "Held by: ";
        d["PIN phải gồm 4 đến 8 chữ số"] = "The PIN must be 4 to 8 digits";
        d["Không thấy file để sao lưu"] = "The file to back up was not found";
    }

    static void FillServices7b(Dictionary<string, string> d)
    {
        // ---- Cơ sở dữ liệu thư viện (LibraryDb) ----
        d["Thiếu tên nguồn bài đọc."] = "The reading source name is missing.";
        d["Phần bài đọc không hợp lệ: "] = "Invalid reading part: ";
        d["file rỗng hoặc không phải thư viện SMass"] = "the file is empty or is not an SMass library";
        d["Tên bài không được để trống"] = "The song title cannot be empty";
        d["Đường dẫn file trống"] = "The file path is empty";
        d["File này đã có trong thư viện hoặc bài không tồn tại: "] = "This file is already in the library or the song does not exist: ";
        d["Không có {0} \"{1}\" trong danh sách"] = "There is no {0} \"{1}\" in the list";
        d["mùa"] = "season";
        d["phần lễ"] = "Mass part";
        d["Thư viện: {0} bài ({1})"] = "Library: {0} songs ({1})";
        d["Thư viện: chưa mở được cơ sở dữ liệu (xem nhật ký lỗi)"] = "Library: the database could not be opened (see the error log)";

        // ---- Sách hát (SongBookStore) ----
        d["Hãy gõ tên sách"] = "Please type a book name";
        d["Đã có sách tên này"] = "A book with this name already exists";
        d["Không còn sách này"] = "This book no longer exists";

        // ---- Chuyển .ppt cũ sang .pptx (DeckConvert) ----
        d["File {0} cũ: đang chuyển sang .pptx để sửa được, vài giây..."] = "Old {0} file: converting to .pptx so it can be edited, a few seconds...";
        d["Đã chuyển thành {0} (cạnh file cũ, file cũ giữ nguyên). Từ nay bài này sửa được"] = "Converted to {0} (next to the old file, which is left unchanged). This song can now be edited";
        d["Đã chuyển thành bản .pptx để sửa, lưu trong %AppData%\\TrinhChieu\\converted"] = "Converted to a .pptx copy for editing, saved in %AppData%\\TrinhChieu\\converted";
        d["Chưa chuyển được sang .pptx nên bài này chỉ xem và chiếu được: "] = "Could not convert to .pptx, so this song can only be viewed and shown: ";

        // ---- Chọn slide (DeckPick) ----
        d["File thiếu slide"] = "The file is missing a slide";
        d["Chưa chọn slide nào"] = "No slide has been chosen";
        d["File thiếu "] = "The file is missing ";

        // ---- Thư viện chung: đồng bộ và đăng (LibrarySync) ----
        d["Địa chỉ phải bắt đầu bằng https://"] = "The address must start with https://";
        d["Mã giáo xứ không đúng"] = "The parish code is incorrect";
        d["Không đăng ký được: kiểm tra địa chỉ, tên và mật khẩu đăng ký"] = "Could not register: check the address, the name and the registration password";
        d["Máy chủ trả lời lạ"] = "The server gave an unexpected reply";
        d["File tải về bị lỗi"] = "The downloaded file is damaged";
        d["đã có trên thư viện"] = "already in the library";
        d["bị từ chối"] = "rejected";
        d[". CẢNH BÁO: "] = ". WARNING: ";
        d["đã đăng"] = "uploaded";
        d["đã cập nhật"] = "updated";

        // ---- Đo lệch tiếng/hình (LiveSync) ----
        d["Chưa chọn máy quay nên không có gì để đo."] = "No camera has been chosen, so there is nothing to measure.";
        d["Chưa chọn micro nên không có gì để đo."] = "No microphone has been chosen, so there is nothing to measure.";
        d["Không nghe thấy tiếng vỗ tay nổi rõ. Vỗ một cái thật to gần micro rồi đo lại."] = "No clear clap was heard. Clap once, loudly, near the microphone and measure again.";
        d["Máy quay không có hình ở đúng lúc vỗ tay. Đo lại."] = "The camera has no picture at the moment of the clap. Measure again.";
        d["Đo không được. Chi tiết đã ghi vào nhật ký."] = "The measurement failed. Details were written to the log.";
    }

    static void FillServices7c(Dictionary<string, string> d)
    {
        // 7c: phát trực tiếp (LiveSetup, LiveStream, LiveStreamer, LiveLoad, LiveLayout, LiveRecover, ObsClient, ObsPreCheck, FfmpegInfo, SelfLive, LiveRecording)
        d["thiết bị thu HDMI (máy quay chuyên nghiệp)"] = "HDMI capture device (professional camera)";
        d["điện thoại làm máy quay"] = "phone as a camera";
        d["máy quay máy tính"] = "computer camera";
        d["camera ảo (OBS hoặc phần mềm khác)"] = "virtual camera (OBS or other software)";
        d["micro"] = "microphone";
        d["tiếng từ thiết bị thu HDMI / đường line"] = "audio from the HDMI capture device / line input";
        d["Địa chỉ không được có dấu cách hay ký tự lạ. Chép lại đúng từ app trên điện thoại."] = "The address must not contain spaces or odd characters. Copy it again exactly from the phone app.";
        d["Địa chỉ chưa đúng. Ví dụ: rtsp://192.168.1.20:8554/live hoặc http://192.168.1.20:8080/video"] = "The address is not right. Example: rtsp://192.168.1.20:8554/live or http://192.168.1.20:8080/video";
        d["Chỉ nhận địa chỉ bắt đầu bằng rtsp://, rtsps://, http://, https:// hoặc rtmp://."] = "Only addresses starting with rtsp://, rtsps://, http://, https:// or rtmp:// are accepted.";
        d["Thiếu địa chỉ máy (ví dụ 192.168.1.20)."] = "The device address is missing (for example 192.168.1.20).";
        d["điện thoại qua mạng ({0})"] = "phone over the network ({0})";
        d["Chưa chọn máy quay."] = "No camera has been chosen.";
        d["Không đo được. Micro đang bị app khác dùng, hoặc đã rút."] = "Could not measure. The microphone is being used by another app, or has been unplugged.";
        d["Gần như không có tiếng (đỉnh {0} dB). Kiểm tra micro đã bật chưa, đã cắm đúng chưa, hoặc nút tắt tiếng trên mixer."] = "Almost no sound (peak {0} dB). Check that the microphone is on and plugged in properly, or the mute button on the mixer.";
        d["Tiếng RẤT NHỎ (đỉnh {0} dB). Tăng âm lượng micro hoặc đến gần hơn."] = "Sound is VERY QUIET (peak {0} dB). Turn the microphone volume up or move closer.";
        d["Tiếng vừa, nghe rõ (đỉnh {0} dB)."] = "Sound is fine and clear (peak {0} dB).";
        d["Tiếng to, vẫn còn chỗ dư (đỉnh {0} dB)."] = "Sound is loud with some headroom left (peak {0} dB).";
        d["Tiếng QUÁ TO, bị vỡ (đỉnh {0} dB). Giảm âm lượng micro."] = "Sound is TOO LOUD and distorted (peak {0} dB). Turn the microphone volume down.";
        d["Chưa chọn micro."] = "No microphone has been chosen.";
        d["Không dùng được {0}. Chi tiết đã ghi vào nhật ký."] = "Could not use the {0}. Details were written to the log.";
        d["Điện thoại từ chối vì sai tên hoặc mật khẩu. Kiểm tra lại trong app trên điện thoại."] = "The phone refused because of a wrong name or password. Check again in the phone app.";
        d["Không nối được tới điện thoại. Kiểm tra: điện thoại và máy tính cùng Wi-Fi, app camera trên điện thoại đang chạy và đang phát, địa chỉ và cổng đúng, Windows Firewall không chặn."] = "Could not connect to the phone. Check: the phone and computer are on the same Wi-Fi, the camera app on the phone is running and streaming, the address and port are right, and Windows Firewall is not blocking it.";
        d["Điện thoại có trả lời nhưng không có luồng ở địa chỉ này. Kiểm tra đoạn đuôi của địa chỉ (ví dụ /live hay /video)."] = "The phone replied but there is no stream at this address. Check the end of the address (for example /live or /video).";
        d["Không mở được {0}. Có thể đã rút ra, hoặc tên đã đổi: bấm \"Quét lại\" rồi chọn lại."] = "Could not open the {0}. It may have been unplugged or renamed: click \"Rescan\" and choose again.";
        d["{0} đang bị phần mềm khác dùng (Zoom, OBS, ứng dụng Camera...). Đóng chúng rồi thử lại."] = "The {0} is being used by other software (Zoom, OBS, the Camera app...). Close them and try again.";
        d["Windows không cho app dùng {0}. Vào Cài đặt Windows > Quyền riêng tư > {1} và bật cho ứng dụng trên máy tính."] = "Windows is not letting the app use the {0}. Go to Windows Settings > Privacy > {1} and allow desktop apps.";
        d["Micrô"] = "Microphone";
        d["Bản FFmpeg này không đọc được thiết bị của Windows (thiếu DirectShow). Dùng bản FFmpeg build cho Windows (gyan.dev hoặc BtbN)."] = "This FFmpeg cannot read Windows devices (DirectShow is missing). Use an FFmpeg build for Windows (gyan.dev or BtbN).";
        d["Chưa có địa chỉ máy chủ phát. Chọn YouTube hoặc Facebook, hoặc dán địa chỉ bắt đầu bằng rtmps://"] = "There is no streaming server address yet. Choose YouTube or Facebook, or paste an address starting with rtmps://";
        d["Địa chỉ máy chủ không được có dấu cách hay ký tự lạ. Chép lại đúng từ trang của YouTube hoặc Facebook."] = "The server address must not contain spaces or odd characters. Copy it again exactly from the YouTube or Facebook page.";
        d["Địa chỉ máy chủ chưa đúng. Ví dụ: rtmps://a.rtmps.youtube.com:443/live2"] = "The server address is not right. Example: rtmps://a.rtmps.youtube.com:443/live2";
        d["Địa chỉ máy chủ phải bắt đầu bằng rtmps:// (hoặc rtmp://)."] = "The server address must start with rtmps:// (or rtmp://).";
        d["Thiếu tên máy chủ trong địa chỉ."] = "The server name is missing from the address.";
        d["Chưa có khoá luồng. Lấy khoá trên trang tạo buổi phát của YouTube hoặc Facebook."] = "There is no stream key yet. Get the key from the YouTube or Facebook page where you create the broadcast.";
        d["Khoá luồng không được có dấu cách hay xuống dòng. Chép lại cho đủ, đừng chép thừa."] = "The stream key must not contain spaces or line breaks. Copy it again completely, without extra characters.";
        d["Ô khoá luồng đang chứa cả địa chỉ. Khoá luồng chỉ là chuỗi chữ và số (vd abcd-efgh-ijkl-mnop)."] = "The stream key box contains an address as well. A stream key is only a string of letters and digits (e.g. abcd-efgh-ijkl-mnop).";
        d["Địa chỉ rtmp:// không mã hoá: khoá luồng đi trên mạng dưới dạng rõ. Nên dùng rtmps:// nếu nơi phát có."] = "The rtmp:// address is not encrypted: the stream key travels over the network in plain form. Use rtmps:// if the platform offers it.";
        d["Không xác minh được chứng chỉ của máy chủ phát (RTMPS). Kiểm tra giờ và ngày của máy tính cho đúng. Nếu vẫn lỗi, bản FFmpeg này thiếu chứng chỉ gốc: dùng bản build của gyan.dev, hoặc tắt \"Kiểm tra chứng chỉ\" trong hộp phát (chỉ khi chắc địa chỉ đúng)."] = "Could not verify the streaming server's certificate (RTMPS). Check that the computer's date and time are correct. If it still fails, this FFmpeg lacks root certificates: use a build from gyan.dev, or turn off \"Check certificate\" in the streaming box (only if you are sure the address is right).";
        d["Máy chủ từ chối khoá luồng. Khoá sai, đã hết hạn, hoặc buổi phát chưa được tạo. Facebook: khoá chỉ dùng được một lần, hãy lấy khoá mới; YouTube: kiểm tra đã tạo buổi phát và chép đúng khoá."] = "The server rejected the stream key. The key is wrong, expired, or the broadcast has not been created. Facebook: a key works only once, get a new one; YouTube: check that the broadcast was created and the key copied correctly.";
        d["Không nối được tới máy chủ phát. Kiểm tra mạng có internet không, địa chỉ máy chủ có đúng không, và tường lửa hay modem có chặn cổng 443 (hoặc 1935) không."] = "Could not connect to the streaming server. Check that the internet works, the server address is right, and that a firewall or modem is not blocking port 443 (or 1935).";
        d["Máy chủ ngắt kết nối giữa chừng. Thường do mạng yếu hoặc buổi phát đã bị kết thúc phía YouTube/Facebook."] = "The server dropped the connection midway. This is usually a weak network, or the broadcast was ended on the YouTube/Facebook side.";
        d["Card NVIDIA không chạy được bộ mã hoá (NVENC). Cập nhật driver card, hoặc dùng mã hoá bằng CPU."] = "The NVIDIA card cannot run the encoder (NVENC). Update the graphics driver, or use CPU encoding.";
        d["Card Intel không chạy được bộ mã hoá (QSV). Cập nhật driver đồ hoạ, hoặc dùng mã hoá bằng CPU."] = "The Intel graphics cannot run the encoder (QSV). Update the graphics driver, or use CPU encoding.";
        d["Card AMD không chạy được bộ mã hoá (AMF). Cập nhật driver card, hoặc dùng mã hoá bằng CPU."] = "The AMD card cannot run the encoder (AMF). Update the graphics driver, or use CPU encoding.";
        d["Bản FFmpeg này không có bộ mã hoá H.264 cần dùng. Dùng bản FFmpeg đầy đủ (gyan.dev, bản \"full\" hoặc \"essentials\")."] = "This FFmpeg does not have the H.264 encoder that is needed. Use a full FFmpeg build (gyan.dev, the \"full\" or \"essentials\" version).";
        d["Phát không được. Chi tiết đã ghi vào nhật ký."] = "Could not stream. Details were written to the log.";
        d["Bộ phát đã đóng."] = "The streamer has been closed.";
        d["Đang phát rồi."] = "Already streaming.";
        d["Không tìm thấy FFmpeg."] = "FFmpeg was not found.";
        d[" Vẫn phát nhưng KHÔNG ghi dự phòng."] = " Streaming will continue but there will be NO backup recording.";
        d["Ổ đĩa chỉ còn {0} trống, bản ghi có thể bị cụt."] = "Only {0} of free space is left on the drive; the recording may be cut short.";
        d["Không chạy được FFmpeg. Kiểm tra lại đường dẫn FFmpeg."] = "Could not run FFmpeg. Check the FFmpeg path again.";
        d["Đang dừng phát..."] = "Stopping the stream...";
        d["Đang nối lại ({0})..."] = "Reconnecting ({0})...";
        d["Đang kết nối ({0})..."] = "Connecting ({0})...";
        d["Không chạy được FFmpeg"] = "Could not run FFmpeg";
        d["card NVIDIA"] = "NVIDIA card";
        d["card Intel"] = "Intel graphics";
        d["card AMD"] = "AMD card";
        d["Đang phát · {0} · {1}x{2}"] = "Streaming · {0} · {1}x{2}";
        d["Ghi dự phòng bị dừng (ổ đĩa đầy hoặc bị rút). Buổi phát vẫn chạy."] = "The backup recording stopped (the drive is full or was unplugged). The stream keeps running.";
        d["Máy không theo kịp: đang chạy lại ở 720p..."] = "The computer cannot keep up: restarting at 720p...";
        d["{0} không chạy được bộ mã hoá, chuyển sang CPU..."] = "{0} could not run the encoder, switching to CPU...";
        d["Luồng phát đã kết thúc."] = "The stream has ended.";
        d["Bộ phát gặp lỗi. Chi tiết đã ghi vào nhật ký."] = "The streamer ran into an error. Details were written to the log.";
        d["Máy chỉ có {0} nhân CPU: card lo việc mã hoá nhưng CPU vẫn phải ghép hình. Nếu thấy giật, chọn 720p. App sẽ tự hạ 720p nếu không theo kịp."] = "This computer has only {0} CPU cores: the graphics card does the encoding but the CPU still has to compose the picture. If it stutters, choose 720p. The app will lower to 720p by itself if it cannot keep up.";
        d["Máy này mã hoá bằng CPU và chỉ có {0} nhân nên 1080p dễ giật. Đã chọn 720p cho lần phát này. Muốn thử 1080p: chọn lại 1080p rồi bấm Bắt đầu một lần nữa (nếu giật app sẽ tự hạ 720p)."] = "This computer encodes with the CPU and has only {0} cores, so 1080p is likely to stutter. 720p was chosen for this stream. To try 1080p: choose 1080p again and click Start once more (if it stutters the app will lower to 720p by itself).";
        d["Máy yếu (CPU {0} nhân, không có card mã hoá): 1080p có thể giật. Nếu máy không theo kịp, app sẽ tự hạ xuống 720p."] = "Weak computer (CPU with {0} cores, no hardware encoder): 1080p may stutter. If the computer cannot keep up, the app will lower to 720p by itself.";
        d["Máy mã hoá bằng CPU ({0} nhân): 1080p có thể giật. Nếu máy không theo kịp, app sẽ tự hạ xuống 720p."] = "This computer encodes with the CPU ({0} cores): 1080p may stutter. If the computer cannot keep up, the app will lower to 720p by itself.";
        d["Máy chỉ có {0} nhân CPU và không có card mã hoá: 720p vẫn có thể giật. Đóng bớt phần mềm khác khi phát, hoặc dùng máy có card NVIDIA, Intel, AMD."] = "This computer has only {0} CPU cores and no hardware encoder: 720p may still stutter. Close other software while streaming, or use a computer with an NVIDIA, Intel or AMD card.";
        d["Máy (hoặc đường truyền) không theo kịp ở 1080p nên app đã tự hạ xuống 720p; luồng nối lại trong vài giây. Màn chiếu trong nhà thờ không bị ảnh hưởng. Lần sau sẽ chọn sẵn 720p."] = "The computer (or the connection) could not keep up at 1080p, so the app lowered to 720p by itself; the stream reconnects within a few seconds. The projector screen in the church is not affected. 720p will be preselected next time.";
        d["Đã ở 720p mà máy vẫn chưa theo kịp, hình phát có thể giật. Đóng bớt phần mềm khác, kiểm tra mạng, hoặc dùng máy có card mã hoá (NVIDIA, Intel, AMD). Màn chiếu trong nhà thờ vẫn được ưu tiên."] = "It is already at 720p and the computer still cannot keep up, so the picture may stutter. Close other software, check the network, or use a computer with a hardware encoder (NVIDIA, Intel, AMD). The projector screen in the church still has priority.";
        d["Chỉ thấy hình máy quay, không hiện slide. Dùng lúc giảng hoặc khi không cần lời."] = "Camera only, no slides shown. Use it during the homily or when no text is needed.";
        d["Slide phủ cả màn, không thấy máy quay. Dùng lúc hát hoặc đọc lời cần to rõ."] = "The slide fills the whole screen and the camera is not shown. Use it for singing or readings where the text must be big and clear.";
        d["Hình máy quay phủ cả màn, slide nằm trong một dải ở đáy. Vừa thấy người vừa thấy lời."] = "The camera fills the whole screen with the slide in a strip at the bottom. You see both the people and the text.";
        d["Không dựng được ảnh xem thử. Chi tiết đã ghi vào nhật ký."] = "Could not make the preview image. Details were written to the log.";
        d["Chưa từng lên sóng: báo lỗi ngay."] = "Never went live: reporting the error immediately.";
        d["Lỗi không thử lại được (khoá luồng hoặc cấu hình)."] = "An error that cannot be retried (stream key or settings).";
        d["Đã thử nối lại {0} lần liên tiếp mà không được."] = "Tried to reconnect {0} times in a row without success.";
        d["Mạng bị ngắt."] = "The network was interrupted.";
        d["Mất tín hiệu máy quay hoặc micro."] = "The camera or microphone signal was lost.";
        d["Luồng phát bị ngắt."] = "The stream was interrupted.";
        d[" Tự nối lại sau {0} giây (lần {1}"] = " Reconnecting automatically in {0} seconds (attempt {1}";
        d[", đã nối lại {0} lần trong buổi này"] = ", already reconnected {0} times in this service";
        d["OBS đóng kết nối (kiểm tra mật khẩu)"] = "OBS closed the connection (check the password)";
        d["OBS không nhận kết nối"] = "OBS did not accept the connection";
        d["OBS từ chối {0}"] = "OBS rejected {0}";
        d["OBS đã kết nối"] = "OBS is connected";
        d[" (phiên bản {0})"] = " (version {0})";
        d["OBS: chưa kết nối được. Mở OBS rồi kiểm tra Cài đặt > Livestream (địa chỉ, mật khẩu)"] = "OBS: could not connect. Open OBS, then check Settings > Stream (address, password)";
        d["OBS chưa có cảnh \"SMass\". Vào Phát trực tiếp > \"Tạo cảnh SMass\""] = "OBS has no \"SMass\" scene. Go to Live streaming > \"Create SMass scene\"";
        d["Cảnh SMass có nguồn slide"] = "The SMass scene has the slide source";
        d["Cảnh SMass thiếu nguồn \"SMass Slide\". Bấm lại \"Tạo cảnh SMass\""] = "The SMass scene is missing the \"SMass Slide\" source. Click \"Create SMass scene\" again";
        d["OBS: không đọc được danh sách cảnh"] = "OBS: could not read the list of scenes";
        d["Đã khai báo luồng phát trong OBS (khoá luồng không hiện ở đây)"] = "The stream is set up in OBS (the stream key is not shown here)";
        d["OBS chưa có luồng phát: vào OBS > Cài đặt > Luồng phát, điền máy chủ và khoá luồng"] = "OBS has no stream set up: go to OBS > Settings > Stream and fill in the server and stream key";
        d["OBS: không đọc được cài đặt luồng phát"] = "OBS: could not read the stream settings";
        d["OBS ĐANG PHÁT (chủ ý thì bỏ qua)"] = "OBS IS STREAMING (ignore this if it is intended)";
        d["OBS chưa phát (đúng, bấm Bắt đầu khi tới giờ lễ)"] = "OBS is not streaming (correct, click Start when it is time for Mass)";
        d["Chưa thấy FFmpeg. Chép ffmpeg.exe vào {0} (hoặc cài vào PATH) rồi kiểm tra lại."] = "FFmpeg was not found. Copy ffmpeg.exe into {0} (or install it in PATH) and check again.";
        d["File này không phải FFmpeg hoặc không chạy được: "] = "This file is not FFmpeg or cannot run: ";
        d["FFmpeg này không có bộ mã hoá H.264 (cần bản có libx264 hoặc NVENC/QSV/AMF)."] = "This FFmpeg has no H.264 encoder (a build with libx264 or NVENC/QSV/AMF is needed).";
        d["Không chạy được FFmpeg: "] = "Could not run FFmpeg: ";
        d["Không ghi được vào thư mục: "] = "Could not write to the folder: ";
        d["YouTube Studio > Phát trực tiếp > Phát trực tiếp bằng phần mềm: chép \"Khoá luồng\" (Stream key)."] = "YouTube Studio > Go live > Stream using streaming software: copy the \"Stream key\".";
        d["Facebook > Video trực tiếp > Phần mềm phát trực tiếp: chép \"Khoá luồng\"; khoá của Facebook chỉ dùng được một lần, mỗi buổi phải lấy khoá mới."] = "Facebook > Live video > Streaming software: copy the \"Stream key\"; a Facebook key works only once, so get a new key for every service.";
        d["máy quay"] = "camera";
        d["camera điện thoại"] = "phone camera";
        d["máy quay hoặc micro"] = "camera or microphone";
    }

    static void FillServices7d(Dictionary<string, string> d)
    {
        // ---- PowerPoint (PowerPointService), chèn video (VideoSlide), sửa chữ (SlideEditor), ghi .pptx (PptxWriter) ----
        d["PowerPoint: bản này chỉ điều khiển PowerPoint trên Windows"] = "PowerPoint: this version only controls PowerPoint on Windows";
        d["Bản hiện tại chỉ điều khiển Microsoft PowerPoint trên Windows (bản Mac làm ở Giai đoạn 11).\nBạn vẫn xem được giao diện và dữ liệu mẫu."] = "This version only controls Microsoft PowerPoint on Windows (the Mac version is planned for Phase 11).\nYou can still look at the interface and the sample data.";
        d["Chỉ đọc được file PowerPoint trên Windows"] = "PowerPoint files can only be read on Windows";
        d["Không đọc được file: "] = "Could not read the file: ";
        d["Chỉ mở được PowerPoint trên Windows"] = "PowerPoint can only be opened on Windows";
        d["Không mở được PowerPoint: "] = "Could not open PowerPoint: ";
        d["Chỉ chuyển được file PowerPoint trên Windows"] = "PowerPoint files can only be converted on Windows";
        d["Đã chuyển"] = "Converted";
        d["Không chuyển được file sang .pptx"] = "Could not convert the file to .pptx";
        d["Chưa cài Microsoft PowerPoint"] = "Microsoft PowerPoint is not installed";
        d["Không thấy file: "] = "File not found: ";
        d["Đã mở trong PowerPoint"] = "Opened in PowerPoint";
        d["Chỉ lưu được PowerPoint trên Windows"] = "PowerPoint can only save on Windows";
        d["PowerPoint chưa mở. Bấm \"Sửa trong PowerPoint\" trước"] = "PowerPoint is not open. Click \"Edit in PowerPoint\" first";
        d["File đang mở ở chế độ chỉ đọc nên không lưu đè được"] = "The file is open read-only, so it cannot be overwritten";
        d["Đã lưu"] = "Saved";
        d["File này chưa mở trong PowerPoint. Bấm \"Sửa trong PowerPoint\" trước"] = "This file is not open in PowerPoint. Click \"Edit in PowerPoint\" first";
        d["Không phải Windows"] = "Not Windows";
        d["PowerPoint đang bận (đang mở hộp thoại hoặc đang gõ chữ). Bấm Enter hoặc Esc trong PowerPoint rồi bấm GO lại"] = "PowerPoint is busy (a dialog is open or text is being typed). Press Enter or Esc in PowerPoint, then click GO again";
        d["PowerPoint không chạy"] = "PowerPoint is not running";
        d["File đang mở ở chế độ chỉ đọc nên không lưu đè được. Đóng file trong PowerPoint rồi bấm \"Sửa trong PowerPoint\" lại"] = "The file is open read-only, so it cannot be overwritten. Close the file in PowerPoint, then click \"Edit in PowerPoint\" again";
        d["File không mở trong PowerPoint"] = "The file is not open in PowerPoint";
        d["PowerPoint: chưa tìm thấy"] = "PowerPoint: not found";
        d["Chưa tìm thấy Microsoft PowerPoint trên máy này. App cần PowerPoint (bản có bản quyền) để xem trước, sửa và chiếu bài.\nCách xử lý: (1) Cài Microsoft Office hoặc PowerPoint, mở PowerPoint một lần để kích hoạt, rồi bấm \"Kiểm tra lại\". (2) Nếu đã cài mà vẫn báo thiếu: Cài đặt Windows > Ứng dụng > Microsoft Office > Sửa đổi > Sửa chữa nhanh.\nTrong lúc này bạn vẫn xem được giao diện và dữ liệu mẫu."] = "Microsoft PowerPoint was not found on this computer. The app needs PowerPoint (a licensed copy) to preview, edit and present songs.\nWhat to do: (1) Install Microsoft Office or PowerPoint, open PowerPoint once to activate it, then click \"Check again\". (2) If it is installed but still reported missing: Windows Settings > Apps > Microsoft Office > Modify > Quick Repair.\nMeanwhile you can still look at the interface and the sample data.";
        d["PowerPoint: máy đang dùng phần mềm trình chiếu khác"] = "PowerPoint: this computer uses other presentation software";
        d["Máy này đã đăng ký một phần mềm trình chiếu khác (không phải Microsoft PowerPoint) cho tên \"PowerPoint\":\n"] = "This computer has registered other presentation software (not Microsoft PowerPoint) under the name \"PowerPoint\":\n";
        d["\nApp chỉ đảm bảo chạy với Microsoft PowerPoint. Hãy cài Microsoft PowerPoint rồi bấm \"Kiểm tra lại\"."] = "\nThe app is only guaranteed to work with Microsoft PowerPoint. Install Microsoft PowerPoint, then click \"Check again\".";
        d["(không rõ phiên bản)"] = "(unknown version)";
        d["2016/2019/2021/365 (bản 16)"] = "2016/2019/2021/365 (version 16)";
        d["2013 (bản 15)"] = "2013 (version 15)";
        d["2010 (bản 14)"] = "2010 (version 14)";
        d["2007 (bản 12)"] = "2007 (version 12)";
        d["(bản {0})"] = "(version {0})";
        d["Chỉ nhận video .mp4 (khuyên dùng), .m4v, .mov, .wmv, .avi."] = "Only .mp4 (recommended), .m4v, .mov, .wmv and .avi videos are accepted.";
        d["File video rỗng."] = "The video file is empty.";
        d["Video quá lớn ({0} MB, tối đa {1} MB). Hãy nén video nhỏ lại."] = "The video is too large ({0} MB, maximum {1} MB). Please compress it.";
        d["Video nặng ({0} MB): file lễ và gói lễ sẽ rất lớn, nên nén xuống dưới {1} MB."] = "Heavy video ({0} MB): the Mass file and Mass package will be very large; compress it to under {1} MB.";
        d["Nên dùng .mp4 (H.264 và AAC) vì PowerPoint phát ổn định nhất."] = "Use .mp4 (H.264 and AAC): PowerPoint plays it most reliably.";
        d["File .pptx thiếu "] = "The .pptx file is missing ";
        d["Slide không có spTree"] = "The slide has no spTree";
        d["Slide không có thẻ đóng"] = "The slide has no closing tag";
        d["Quan hệ của slide hỏng"] = "The slide relationships are damaged";
        d["[Content_Types].xml hỏng"] = "[Content_Types].xml is damaged";
        d["File thiếu phần "] = "The file is missing the part ";
        d["Không còn slide này trong file"] = "This slide is no longer in the file";
        d["Chưa có slide nào để ghi"] = "There are no slides to write";

        // ---- Ngày phụng vụ (LiturgyDay, LiturgyCalendar): tên ngày, lễ, bậc lễ, màu áo, ghi chú, năm A/B/C; mẫu câu có {0},{1}; kiểm lễ riêng ----
        d["Chúa nhật"] = "Sunday";
        d["Thứ Hai"] = "Monday";
        d["Thứ Ba"] = "Tuesday";
        d["Thứ Tư"] = "Wednesday";
        d["Thứ Năm"] = "Thursday";
        d["Thứ Sáu"] = "Friday";
        d["Thứ Bảy"] = "Saturday";
        d["Trắng"] = "White";
        d["Xanh"] = "Green";
        d["Ngày thường Tuần Thánh"] = "Holy Week weekday";
        d["Tam nhật Vượt qua"] = "Paschal Triduum";
        d["Lễ trọng"] = "Solemnity";
        d["Lễ trọng (bát nhật)"] = "Solemnity (octave)";
        d["Lễ kính"] = "Feast";
        d["Ngày đặc biệt"] = "Special day";
        d["Ngày thường (ưu tiên)"] = "Weekday (privileged)";
        d["Ngày thường (bát nhật)"] = "Weekday (octave)";
        d["Ngày thường"] = "Weekday";
        d["Lễ nhớ"] = "Memorial";
        d["Lễ nhớ tuỳ ý"] = "Optional memorial";
        d["Lễ Đức Maria, Mẹ Thiên Chúa"] = "Solemnity of Mary, Mother of God";
        d["Lễ Dâng Chúa Giêsu trong đền thánh"] = "Feast of the Presentation of the Lord";
        d["Lễ Ngai tòa thánh Phêrô, Tông đồ"] = "Feast of the Chair of St. Peter, Apostle";
        d["Lễ Thánh Giuse, Bạn Đức Mẹ Maria"] = "Solemnity of St. Joseph, Spouse of the Blessed Virgin Mary";
        d["Lễ Truyền Tin"] = "Solemnity of the Annunciation of the Lord";
        d["Lễ Thánh Máccô, Thánh sử"] = "Feast of St. Mark, Evangelist";
        d["Lễ Thánh Philípphê và Giacôbê, Tông đồ"] = "Feast of Sts. Philip and James, Apostles";
        d["Lễ Thánh Mátthia, Tông đồ"] = "Feast of St. Matthias, Apostle";
        d["Lễ Đức Maria thăm viếng bà Êlisabét"] = "Feast of the Visitation of the Blessed Virgin Mary";
        d["Lễ Sinh nhật thánh Gioan Tẩy Giả"] = "Solemnity of the Nativity of St. John the Baptist";
        d["Lễ Thánh Phêrô và Thánh Phaolô, Tông đồ"] = "Solemnity of Sts. Peter and Paul, Apostles";
        d["Lễ Thánh Tôma, Tông đồ"] = "Feast of St. Thomas, Apostle";
        d["Lễ Thánh Giacôbê, Tông đồ"] = "Feast of St. James, Apostle";
        d["Lễ Chúa Hiển Dung"] = "Feast of the Transfiguration of the Lord";
        d["Lễ Thánh Laurensô, Phó tế, Tử đạo"] = "Feast of St. Lawrence, Deacon and Martyr";
        d["Lễ Đức Mẹ hồn xác lên trời"] = "Solemnity of the Assumption of the Blessed Virgin Mary";
        d["Lễ Thánh Batôlômêô, Tông đồ"] = "Feast of St. Bartholomew, Apostle";
        d["Lễ Sinh nhật Đức Mẹ"] = "Feast of the Nativity of the Blessed Virgin Mary";
        d["Lễ Suy tôn Thánh Giá"] = "Feast of the Exaltation of the Holy Cross";
        d["Lễ Các Tổng lãnh Thiên thần Micae, Gabriel và Raphael"] = "Feast of Sts. Michael, Gabriel and Raphael, Archangels";
        d["Lễ Thánh Luca, Thánh sử"] = "Feast of St. Luke, Evangelist";
        d["Lễ Thánh Simon và Thánh Giuđa, Tông đồ"] = "Feast of Sts. Simon and Jude, Apostles";
        d["Lễ Các Thánh Nam Nữ"] = "Solemnity of All Saints";
        d["Lễ Cầu cho các tín hữu đã qua đời"] = "Commemoration of All the Faithful Departed";
        d["Lễ Cung hiến Đền thờ Latêranô"] = "Feast of the Dedication of the Lateran Basilica";
        d["Lễ Đức Maria Vô nhiễm Nguyên tội"] = "Solemnity of the Immaculate Conception of the Blessed Virgin Mary";
        d["Lễ Chúa Giáng Sinh"] = "Solemnity of the Nativity of the Lord (Christmas)";
        d["Lễ Thánh Stêphanô, Tử đạo tiên khởi"] = "Feast of St. Stephen, the First Martyr";
        d["Lễ Thánh Gioan, Tông đồ, Thánh sử"] = "Feast of St. John, Apostle and Evangelist";
        d["Lễ Các Thánh Anh Hài, Tử đạo"] = "Feast of the Holy Innocents, Martyrs";
        d["Chúa nhật Lễ Lá và Cuộc Thương Khó của Chúa"] = "Palm Sunday of the Passion of the Lord";
        d["Thứ Năm Tuần Thánh · Lễ Tiệc Ly"] = "Holy Thursday · Mass of the Lord's Supper";
        d["Sáng có Thánh lễ Truyền dầu (màu Trắng)"] = "Chrism Mass in the morning (white)";
        d["Thứ Sáu Tuần Thánh · Cuộc Khổ Nạn của Chúa"] = "Good Friday · The Passion of the Lord";
        d["Thứ Bảy Tuần Thánh"] = "Holy Saturday";
        d["Lễ Vọng Phục Sinh buổi tối dùng màu Trắng"] = "The Easter Vigil in the evening uses white";
        d["Chúa nhật Phục Sinh · Chúa Kitô Sống Lại"] = "Easter Sunday · The Resurrection of the Lord";
        d["Chúa nhật II Phục Sinh · Chúa Lòng Thương Xót"] = "Second Sunday of Easter · Divine Mercy Sunday";
        d["Lễ Chúa Thăng Thiên"] = "Solemnity of the Ascension of the Lord";
        d["Ở Việt Nam dời về Chúa nhật VII Phục Sinh"] = "In Vietnam moved to the Seventh Sunday of Easter";
        d["Lễ Chúa Thánh Thần Hiện Xuống"] = "Solemnity of Pentecost";
        d["Lễ Chúa Ba Ngôi"] = "Solemnity of the Most Holy Trinity";
        d["Lễ Mình và Máu Thánh Chúa Kitô"] = "Solemnity of the Most Holy Body and Blood of Christ";
        d["Ở Việt Nam cử hành vào Chúa nhật"] = "In Vietnam celebrated on Sunday";
        d["Lễ Thánh Tâm Chúa Giêsu"] = "Solemnity of the Most Sacred Heart of Jesus";
        d["Lễ Chúa Giêsu Kitô, Vua Vũ Trụ"] = "Solemnity of Our Lord Jesus Christ, King of the Universe";
        d["Chúa nhật cuối năm phụng vụ (tuần XXXIV)"] = "Last Sunday of the liturgical year (Week XXXIV)";
        d["Dời từ "] = "Moved from ";
        d["Lễ Thánh Gia Thất"] = "Feast of the Holy Family";
        d["Chúa nhật trong Tuần Bát nhật Giáng Sinh"] = "Sunday within the Octave of Christmas";
        d["Giáng Sinh rơi vào Chúa nhật nên lễ này vào 30/12"] = "Christmas falls on a Sunday, so this feast is on 30 December";
        d["Lễ Chúa Hiển Linh"] = "Solemnity of the Epiphany of the Lord";
        d["Ở Việt Nam dời về Chúa nhật từ 2 đến 8/1"] = "In Vietnam moved to the Sunday between 2 and 8 January";
        d["Lễ Chúa Giêsu chịu phép rửa"] = "Feast of the Baptism of the Lord";
        d["Chúa nhật Vui Mừng (Gaudete)"] = "Gaudete Sunday (Sunday of Joy)";
        d["Chúa nhật Hồng (Laetare)"] = "Laetare Sunday (Rose Sunday)";
        d["Thứ Tư lễ Tro"] = "Ash Wednesday";
        d["Ăn chay, kiêng thịt"] = "Fasting and abstinence from meat";
        d["Kiêng thịt"] = "Abstinence from meat";
        d["Lễ nhớ Đức Maria, Mẹ Hội Thánh"] = "Memorial of the Blessed Virgin Mary, Mother of the Church";
        d["Lễ nhớ Trái Tim Vô Nhiễm Đức Mẹ"] = "Memorial of the Immaculate Heart of Mary";
        d["Mùa Giáng Sinh"] = "Christmas Time";
        d["Chúa nhật Lễ Lá"] = "Palm Sunday";
        d["Thứ Sáu Tuần Thánh"] = "Good Friday";
        d["Chúa nhật Phục Sinh"] = "Easter Sunday";
        d["Mùa Phục Sinh"] = "Easter Time";
        d["Mùa Thường Niên"] = "Ordinary Time";
        d["{0} Tuần Thánh"] = "{0} of Holy Week";
        d["{0} trong Tuần Bát nhật Phục Sinh"] = "{0} in the Octave of Easter";
        d["Chúa nhật {0} Mùa Vọng"] = "{0} Sunday of Advent";
        d["{0} ngày {1}/12 trước Lễ Giáng Sinh"] = "{0}, December {1}, before Christmas";
        d["{0} tuần {1} Mùa Vọng"] = "{0} of Week {1} of Advent";
        d["Ngày {0}/12 trong Tuần Bát nhật Giáng Sinh"] = "December {0} in the Octave of Christmas";
        d["Ngày {0}/1 trước Lễ Hiển Linh"] = "January {0} before the Epiphany";
        d["{0} sau Lễ Hiển Linh"] = "{0} after the Epiphany";
        d["{0} sau lễ Tro"] = "{0} after Ash Wednesday";
        d["Chúa nhật {0} Mùa Chay"] = "{0} Sunday of Lent";
        d["{0} tuần {1} Mùa Chay"] = "{0} of Week {1} of Lent";
        d["Chúa nhật {0} Phục Sinh"] = "{0} Sunday of Easter";
        d["Chúa nhật {0} Mùa Phục Sinh"] = "{0} Sunday of Easter";
        d["{0} tuần {1} Phục Sinh"] = "{0} of Week {1} of Easter";
        d["Chúa nhật {0} Thường Niên"] = "{0} Sunday in Ordinary Time";
        d["{0} tuần {1} Thường Niên"] = "{0} of Week {1} in Ordinary Time";
        d["Dời từ {0}/{1}"] = "Moved from {0}/{1}";
        d["Tuần {0} Thường Niên"] = "Week {0} in Ordinary Time";
        d["Năm {0}"] = "Year {0}";
        d["Năm {0} · bài đọc ngày thường năm {1}"] = "Year {0} · weekday readings Year {1}";
        d["Chưa nhập tên lễ."] = "Please enter the name of the celebration.";
        d["Tên lễ dài quá 120 ký tự."] = "The name is longer than 120 characters.";
        d["Tháng phải từ 1 đến 12."] = "The month must be from 1 to 12.";
        d["Tháng {0} không có ngày {1}."] = "Month {0} has no day {1}.";
        d["Bậc lễ không hợp lệ."] = "Invalid rank.";
        d["Màu áo lễ không hợp lệ."] = "Invalid vestment colour.";
        // (hiển thị trong Lịch phụng vụ, 14.7d-2)
        d["{0}, ngày {1} tháng {2}, áo lễ màu {3}"] = "{0}, day {1} of month {2}, vestment colour {3}";
        d["{0} · áo lễ {1}"] = "{0} · vestments {1}";
        d["Áo lễ màu {0}"] = "Vestment colour {0}";
        // ---- Thứ tự lễ (OrderStore), bài đọc: tải về (ReadingFetcher) và nhập từ file (ReadingImport) ----
        d["Hãy gõ tên"] = "Please type a name";
        d["Tên này trùng mẫu có sẵn, hãy đặt tên khác"] = "This name matches a built-in template; please choose another name";
        d["Mẫu phải có ít nhất một ô"] = "A template must have at least one slot";
        d["Cấu trúc phải có ít nhất một phần"] = "A structure must have at least one part";
        d["Tối đa {0} phần"] = "At most {0} parts";
        d["Tên phần quá dài (tối đa {0} ký tự): {1}…"] = "Part name too long (maximum {0} characters): {1}…";
        d["Hãy gõ tên cấu trúc"] = "Please type a structure name";
        d["Ngày này đã tải gần đây, chưa tải lại."] = "This day was downloaded recently, so it was not downloaded again.";
        d["Nguồn \"{0}\" trả dữ liệu bất thường cho {1} ngày {2}; giữ bản cũ."] = "Source \"{0}\" returned unusual data for {1} on {2}; the old version was kept.";
        d["Nguồn \"{0}\" chưa có bài đọc ngày {1}; giữ bản cũ (nếu có)."] = "Source \"{0}\" has no readings for {1} yet; the old version (if any) was kept.";
        d["Đã tải {0} phần bài đọc ngày {1} từ \"{2}\"."] = "Downloaded {0} reading parts for {1} from \"{2}\".";
        d["Không tải được bài đọc ngày {0} từ \"{1}\": {2}. Giữ bản cũ; dùng ô nhập tay."] = "Could not download the readings for {0} from \"{1}\": {2}. The old version was kept; use manual entry.";
        d["File quá lớn (quá 5 MB). Hãy chia thành nhiều file nhỏ hơn."] = "File too large (over 5 MB). Please split it into several smaller files.";
        d["File không phải mã UTF-8. Hãy mở bằng Notepad, chọn Lưu thành, mã hoá UTF-8."] = "The file is not UTF-8. Open it in Notepad, choose Save As, and select UTF-8 encoding.";
        d["File quá lớn (quá 50 MB)."] = "File too large (over 50 MB).";
        d["Chưa đọc được file .ppt cũ. Hãy mở bằng PowerPoint và lưu thành .pptx."] = "Old .ppt files cannot be read yet. Open it in PowerPoint and save it as .pptx.";
        d["File không có chữ nào để nhập."] = "The file has no text to import.";
        d["Không đọc được file (hỏng hoặc không phải .pptx)."] = "Could not read the file (damaged or not a .pptx).";
        d["… còn nhiều lỗi nữa, hãy sửa các lỗi trên rồi nhập lại."] = "… there are more errors; fix the ones above and import again.";
        d["phần \"{0}\" ngày {1} để trống, bỏ qua."] = "part \"{0}\" for {1} is empty, skipped.";
        d["phần \"{0}\" dài quá {1} ký tự, bỏ qua (có thiếu dòng \"--\" hay \"==\" không?)."] = "part \"{0}\" is longer than {1} characters, skipped (is a \"--\" or \"==\" line missing?).";
        d["tham chiếu của \"{0}\" dài quá 200 ký tự, bỏ qua."] = "the reference of \"{0}\" is longer than 200 characters, skipped.";
        d["phần \"{0}\" ngày {1} bị ghi hai lần, lấy lần đầu."] = "part \"{0}\" for {1} appears twice; the first one is used.";
        d["có ký tự lạ (file nhị phân?), bỏ dòng này."] = "unusual characters (a binary file?), this line is skipped.";
        d["không hiểu ngày \"{0}\" (viết như 20/12/2026 hoặc 2026-12-20, phải có đủ năm); bỏ cả ngày này."] = "cannot understand the date \"{0}\" (write it like 20/12/2026 or 2026-12-20, the year is required); this whole date is skipped.";
        d["phần này nằm trước dòng \"==\" ngày nào; bỏ qua."] = "this part comes before any \"==\" date line; skipped.";
        d["tên phần \"{0}\" không đúng (dùng: Bài đọc 1, Đáp ca, Bài đọc 2, Alleluia, Tin Mừng); bỏ phần này."] = "the part name \"{0}\" is not valid (use: Bài đọc 1, Đáp ca, Bài đọc 2, Alleluia, Tin Mừng); this part is skipped.";
        d["chữ này không thuộc phần nào (thiếu dòng \"-- Tên phần\" ở trên); bỏ qua."] = "this text does not belong to any part (a \"-- Part name\" line is missing above); skipped.";
        d["Bài đọc 1"] = "Reading 1";
        d["Bài đọc 2"] = "Reading 2";
        d["Tin Mừng"] = "Gospel";
        d["Phần bài đọc không hợp lệ: "] = "Invalid reading part: ";
    }

    /// <summary>14.7d-4a: chữ người dùng thấy ở font (AppFonts, FontChecker, FontInstaller), hướng dẫn một trang, trang điện thoại, bảng phím điệp khúc, kiểm tra cỡ chữ.</summary>
    static void FillServices7d4(Dictionary<string, string> d)
    {
        d[" Font Be Vietnam Pro có sẵn trong SMass: vào Cài đặt > Giao diện > \"Cài bộ font của SMass\"."] = " The Be Vietnam Pro font is bundled with SMass: go to Settings > Appearance > \"Install SMass fonts\".";
        d["File .ppt cũ chưa kiểm tra font được (cần mở bằng PowerPoint)"] = "Old .ppt files cannot be font-checked here (open them in PowerPoint)";
        d["Không đọc được file để kiểm tra font"] = "Could not read the file to check its fonts";
        d["Cần Windows 10 bản 1809 trở lên để cài font riêng cho người dùng."] = "Windows 10 version 1809 or later is needed to install fonts for the current user.";
        d["Không ghi đè được {0} vì đang được dùng. Hãy đóng PowerPoint rồi thử lại."] = "Cannot overwrite {0} because it is in use. Close PowerPoint and try again.";
        d["Đã cài bộ font SMass. Nếu PowerPoint đang mở thì đóng rồi mở lại để thấy font."] = "SMass fonts installed. If PowerPoint is open, close and reopen it to see the fonts.";
        d["Cài font không được: "] = "Could not install the fonts: ";
        d["Chỉ dùng được trên Windows."] = "Only available on Windows.";
        d["Gỡ chưa hết vì font đang được dùng ({0}). Hãy đóng PowerPoint rồi gỡ lại."] = "Not everything was removed because some fonts are in use ({0}). Close PowerPoint and remove them again.";
        d["Đã gỡ bộ font SMass."] = "SMass fonts removed.";
        d["Gỡ font không được: "] = "Could not remove the fonts: ";
        d["Không ghi được file hướng dẫn: "] = "Could not write the guide file: ";
        d["Đã mở hướng dẫn một trang bằng trình duyệt. Muốn in: trong trình duyệt bấm Ctrl+P, chọn khổ A4 hoặc \"Lưu thành PDF\"."] = "The one-page guide was opened in your browser. To print: press Ctrl+P in the browser, choose A4 or \"Save as PDF\".";
        d["Không mở được trình duyệt. File hướng dẫn nằm ở: "] = "Could not open the browser. The guide file is at: ";
        d["Tới (PowerPoint: N)"] = "Next (PowerPoint: N)";
        d["Lui (PowerPoint: P)"] = "Back (PowerPoint: P)";
        d["Màn đen (PowerPoint: B)"] = "Black screen (PowerPoint: B)";
        d["Màn trắng (PowerPoint: W)"] = "White screen (PowerPoint: W)";
        d["Xóa nét vẽ (PowerPoint: E)"] = "Erase ink (PowerPoint: E)";
        d["Hiện/ẩn mũi tên (PowerPoint: A)"] = "Show/hide arrow (PowerPoint: A)";
        d["Dừng/chạy lại tự động (PowerPoint: S)"] = "Stop/resume automatic advance (PowerPoint: S)";
        d["Tới slide ẩn kế tiếp (PowerPoint: H)"] = "Go to next hidden slide (PowerPoint: H)";
        d["Đặt thời gian chuyển slide (PowerPoint: T)"] = "Set slide timing (PowerPoint: T)";
        d["Dùng thời gian gốc (PowerPoint: O)"] = "Use original timings (PowerPoint: O)";
        d["Dùng chuột để chuyển slide (PowerPoint: M)"] = "Use the mouse to advance slides (PowerPoint: M)";
        d["Chỉ dùng được phím chữ A–Z"] = "Only letter keys A–Z can be used";
        d["slide {0}: "] = "slide {0}: ";
        d["chữ nhỏ ({0} pt)"] = "small text ({0} pt)";
        d["có thể tràn khung"] = "may overflow the box";
    }

    /// <summary>14.7d-4b: bảng phím tắt (KeysDialog, F1).</summary>
    static void FillServices7d4b(Dictionary<string, string> d)
    {
        d["Phím tắt"] = "Keyboard shortcuts";
        d["Khi chiếu"] = "While presenting";
        d["Khi soạn"] = "While editing";
        d["slide kế / slide trước"] = "next slide / previous slide";
        d["Số rồi Enter"] = "Number then Enter";
        d["đến slide"] = "go to that slide";
        d["slide đầu / slide cuối"] = "first slide / last slide";
        d["B hoặc ."] = "B or .";
        d["màn đen"] = "black screen";
        d["W hoặc ,"] = "W or ,";
        d["màn trắng"] = "white screen";
        d["về điệp khúc"] = "back to the refrain";
        d["Ctrl hoặc Shift + → / ←"] = "Ctrl or Shift + → / ←";
        d["bài sau / bài trước"] = "next song / previous song";
        d["bắt đầu chiếu"] = "start presenting";
        d["Nhấn đúp vào chữ"] = "Double-click the text";
        d["sửa chữ tại chỗ"] = "edit the text in place";
        d["Ctrl+Enter / Esc"] = "Ctrl+Enter / Esc";
        d["xong / huỷ dòng đang sửa"] = "finish / cancel the line being edited";
        d["mở Lịch phụng vụ để chọn ngày lễ (ở màn Thư viện, khi không đang gõ chữ)"] = "open the liturgical calendar to pick a feast day (in the Library, when not typing)";
        d["mở bảng này"] = "open this list";
    }
}
