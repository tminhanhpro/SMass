namespace TrinhChieu.Services;

/// <summary>Bản dịch tiếng Anh: popup chữ tràn khung, chọn nguồn file thay phần lễ (máy tính / thư viện).</summary>
public static partial class Loc
{
    static void FillFit(Dictionary<string, string> d)
    {
        d["Chữ tràn khung"] = "Text overflows the frame";
        d["Slide {0} có chữ tràn ra ngoài khung. Bạn muốn xử lý thế nào?"] = "Slide {0} has text overflowing its frame. What would you like to do?";
        d["Chữ nhỏ lại: app tự thu cỡ chữ cho vừa khung"] = "Smaller text: the app shrinks the font to fit the frame";
        d["Sang slide mới: đưa phần tràn sang slide liền sau"] = "New slide: move the overflow to a new slide right after this one";
        d["Để nguyên"] = "Leave as is";
        d["Đang xử lý chữ tràn…"] = "Fixing overflowing text…";
        d["Không xử lý được: "] = "Could not fix it: ";
        d["Slide này không có chữ tràn khung."] = "This slide has no overflowing text.";
        d["Đã thu nhỏ chữ cho vừa khung (còn khoảng {0}% cỡ cũ) và lưu file."] = "Text shrunk to fit the frame (about {0}% of the old size) and the file was saved.";
        d["Chữ quá nhiều nên đã thu hết mức mà vẫn chưa vừa: hãy rút ngắn chữ hoặc tách sang slide mới."] = "There is too much text: it was shrunk as far as possible and still does not fit. Shorten it or split it onto a new slide.";
        d["Chữ còn khoảng {0} pt, cuối nhà thờ có thể khó đọc."] = "The text is now about {0} pt, which may be hard to read from the back of the church.";
        d["Không tách được: một từ hoặc một dòng đã lớn hơn cả khung. Hãy chọn chữ nhỏ lại."] = "Cannot split: a single word or line is already bigger than the frame. Choose smaller text instead.";
        d["Đã đưa phần chữ tràn sang {0} slide mới liền sau và lưu file."] = "The overflow was moved to {0} new slide(s) right after this one and the file was saved.";
        d["File .ppt cũ chưa xử lý được."] = "Old .ppt files cannot be fixed yet.";
        d["Đoạn chữ này không ghép được với file: hãy sửa trong PowerPoint"] = "This paragraph could not be matched with the file: edit it in PowerPoint";
        d["Thay phần này bằng file khác"] = "Replace this part with another file";
        d["Lấy file thay thế từ đâu? (file tổng lễ giữ nguyên)"] = "Where should the replacement file come from? (the full-mass file stays unchanged)";
        d["Từ máy tính (PC)"] = "From this computer (PC)";
        d["Từ thư viện"] = "From the library";
    }
}
