namespace TrinhChieu.Services;

/// <summary>Phần 1: bản dịch tiếng Anh cho cửa sổ chính, thanh trên của màn chiếu và menu ⋯.</summary>
public static partial class Loc
{
    static void FillShell(Dictionary<string, string> d)
    {
        // Cửa sổ chính
        d["SMass - Trình Chiếu Thánh Lễ"] = "SMass - Mass Presentation";
        d["Đang Lễ: không thoát được. Tắt nút \"Đang Lễ\" trước"] = "Mass mode is on: the app cannot be closed. Turn off the \"Mass mode\" button first";

        // Thanh trên của màn chiếu
        d["Tên lễ"] = "Mass name";
        d["Tên lễ đang soạn. Gõ xong bấm Enter"] = "Name of the Mass being prepared. Press Enter when done";
        d["Tên lễ đang soạn"] = "Name of the Mass being prepared";
        d["Đang Lễ: TẮT"] = "Mass mode: OFF";
        d["● Đang Lễ: BẬT"] = "● Mass mode: ON";
        d["Bật (đỏ) thì không thoát được app. Tắt (xanh) thì thoát bình thường"] = "When ON (red) the app cannot be closed. When OFF (green) it closes normally";
        d["Đang Lễ: đã khoá, không thoát được app"] = "Mass mode: locked, the app cannot be closed";
        d["Đã tắt Đang Lễ, có thể thoát app"] = "Mass mode is off, you can close the app";
        d["Mở lễ"] = "Open Mass";
        d["Mở một lễ đã lưu để soạn"] = "Open a saved Mass to edit";
        d["Lễ mới"] = "New Mass";
        d["Bắt đầu một lễ mới cùng mẫu. Lễ chưa lưu thì hỏi lại trước"] = "Start a new Mass from the same template. If the current Mass is unsaved, you will be asked first";
        d["Lưu lễ"] = "Save Mass";
        d["● Lưu lễ"] = "● Save Mass";
        d["Lưu lễ đang soạn"] = "Save the Mass being prepared";
        d["Lễ có thay đổi chưa lưu"] = "This Mass has unsaved changes";
        d["Lễ đã lưu"] = "Mass saved";
        d["Đổi giao diện Sáng/Tối và màu nhấn"] = "Switch Light/Dark theme and accent colour";
        d["Tập dượt"] = "Rehearse";
        d["Kiểm tra trước lễ"] = "Pre-Mass check";
        d["Cài đặt"] = "Settings";
        d["Điện thoại (QR)"] = "Phone (QR)";
        d["Phát trực tiếp"] = "Go live";
        d["Menu thêm"] = "More menu";
        d["Menu gom: kiểm tra buổi lễ, lịch phụng vụ, hướng dẫn nhanh, giao diện chiếu, gói lễ, sao lưu"] = "Menu with: Mass check, liturgical calendar, quick guide, slide style, Mass package, backup";
        d["Bấm để bắt đầu / dừng đếm thời lượng livestream"] = "Click to start / stop the livestream timer";

        // Hộp báo trên thanh trên
        d["Lễ đang soạn chưa lưu. Bấm Lưu lễ trước, hoặc bấm Lễ mới lần nữa để bỏ và làm lễ mới."] = "The current Mass is not saved. Click Save Mass first, or click New Mass again to discard it and start a new one.";
        d["Chưa có lễ nào được lưu. Soạn lễ rồi bấm Lưu lễ."] = "No Mass has been saved yet. Prepare a Mass, then click Save Mass.";
        d["Lễ đang soạn chưa lưu; mở lễ khác sẽ thay lễ này"] = "The current Mass is not saved; opening another Mass will replace it";
        d["Không mở được lễ: "] = "Could not open the Mass: ";
        d["… còn {0} lễ, mở ở màn Thư viện"] = "… {0} more Masses, open them in the Library screen";

        // Menu ⋯
        d["Kiểm tra buổi lễ"] = "Check the Mass";
        d["Lịch phụng vụ"] = "Liturgical calendar";
        d["Hướng dẫn nhanh"] = "Quick guide";
        d["Hướng dẫn một trang (để in)"] = "One-page guide (to print)";
        d["Giao diện chiếu"] = "Slide style";
        d["Xuất gói lễ đang soạn"] = "Export the Mass package";
        d["Mở gói lễ"] = "Open a Mass package";
        d["Sao lưu thư viện ra USB"] = "Back up the library to USB";
        d["Nhập thư viện từ bản sao lưu"] = "Import the library from a backup";
        d["Không làm được: "] = "Could not do this: ";
    }
}
