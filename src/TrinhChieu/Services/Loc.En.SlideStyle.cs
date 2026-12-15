namespace TrinhChieu.Services;

/// <summary>Phần 6c-3 (14.6c): bản dịch tiếng Anh cho hộp Giao diện chiếu (SlideStyleDialog): mẫu màu, màu, font, lề, ảnh nền. Lời mẫu trong ô xem trước (\"Con hân hoan bước vào nhà Chúa\"...) giữ tiếng Việt vì slide của lễ là tiếng Việt.</summary>
public static partial class Loc
{
    static void FillSlideStyle(Dictionary<string, string> d)
    {
        // mẫu màu
        d["Chọn mẫu màu"] = "Choose a color preset";
        d["Đêm (mặc định)"] = "Night (default)";
        d["Giấy trắng"] = "White paper";
        d["Giấy kem"] = "Cream paper";
        d["Tím Mùa Vọng"] = "Advent purple";

        // nhãn và ô nhập
        d["Màu nền"] = "Background";
        d["Màu chữ"] = "Text color";
        d["Màu ĐK"] = "Refrain";
        d["Mã màu, ví dụ FFFFFF"] = "Color code, e.g. FFFFFF";
        d["Chữ đậm"] = "Bold text";
        d["Chữ nghiêng"] = "Italic text";
        d["Căn đều hai bên (bỏ tích: căn giữa)"] = "Justify text (untick: center)";
        d["Chuyển trang mờ dần"] = "Fade between slides";
        d["Cỡ chữ cố định (bỏ tích: tự vừa khung)"] = "Fixed font size (untick: auto-fit)";
        d["Cỡ cố định (pt)"] = "Fixed size (pt)";
        d["Cỡ nhỏ nhất (pt)"] = "Smallest size (pt)";
        d["Giãn dòng"] = "Line spacing";
        d["Lề"] = "Margin";
        d["Mỏng"] = "Narrow";
        d["Rộng"] = "Wide";

        // ảnh nền
        d["Ảnh nền…"] = "Background image…";
        d["Bỏ ảnh nền"] = "Remove image";
        d["(không dùng ảnh nền)"] = "(no background image)";
        d["Chọn ảnh nền cho slide"] = "Choose a background image for the slides";
        d["Hình (png, jpg)"] = "Pictures (png, jpg)";
        d["Chọn file png hoặc jpg còn trên máy, nhỏ hơn 12 MB."] = "Choose a png or jpg file that is on this computer and smaller than 12 MB.";
        d["Không chọn được ảnh: "] = "Could not choose the image: ";

        // ghi chú và lỗi
        d["Tivi 32 inch đọc rõ từ khoảng 5 m khi chữ từ 28 pt trở lên. Cỡ nhỏ nhất chỉ dùng khi chữ tự vừa khung."] = "A 32-inch TV is easy to read from about 5 m when the text is 28 pt or larger. The smallest size is only used when the text auto-fits the frame.";
        d["Áp dụng cho slide tạo từ lúc này. Slide đã tạo và bài PowerPoint nhập vào giữ nguyên."] = "Applies to slides created from now on. Slides already made and imported PowerPoint songs stay as they are.";
        d["Mã màu phải gồm 6 ký tự 0-9 hoặc A-F."] = "A color code must have 6 characters, 0-9 or A-F.";
    }
}
