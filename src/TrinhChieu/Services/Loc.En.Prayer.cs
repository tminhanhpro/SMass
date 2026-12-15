namespace TrinhChieu.Services;

/// <summary>Phần 6c-2 (14.6c): bản dịch tiếng Anh cho hộp Thư viện Kinh (PrayerDialog) và hộp Soạn chữ cho một phần lễ (TextSlideDialog). Tên kinh và lời kinh do người dùng nhập nên giữ nguyên; tên sách mặc định \"Kinh chung\" được dịch khi hiện.</summary>
public static partial class Loc
{
    static void FillPrayer(Dictionary<string, string> d)
    {
        // ---- Thư viện Kinh ----
        d["Tìm theo tên hoặc lời (gõ không dấu được)"] = "Search by name or text (accents are optional)";
        d["Tên kinh (để trống: lấy dòng đầu)"] = "Prayer name (leave empty to use the first line)";
        d["Sách (để trống: {0})"] = "Book (leave empty for: {0})";
        d["Lời kinh. Dòng trống là sang slide mới"] = "Prayer text. A blank line starts a new slide";
        d["Tất cả sách"] = "All books";
        d["Kinh chung"] = "General prayers";
        d["Kéo một kinh thả vào tên sách để chuyển sách:"] = "Drag a prayer onto a book name to move it to that book:";
        d["Thả kinh vào đây để chuyển sang sách \"{0}\""] = "Drop a prayer here to move it to the book \"{0}\"";
        d["Kinh mới"] = "New prayer";
        d[" (thay bài đang có)"] = " (replaces the current item)";
        d["Thêm vào:"] = "Add to:";
        d["▶ Hiện danh sách"] = "▶ Show the list";
        d["◀ Thu gọn danh sách"] = "◀ Collapse the list";
        d["Sửa lời"] = "Edit text";
        d["Chuyển sang sách khác…"] = "Move to another book…";
        d["Gõ tên sách mới rồi bấm Lưu."] = "Type the new book name, then click Save.";
        d["Không thấy kinh vừa kéo."] = "Could not find the prayer you dragged.";
        d["\"{0}\" đã ở sách \"{1}\"."] = "\"{0}\" is already in the book \"{1}\".";
        d["Đã chuyển \"{0}\" sang sách \"{1}\"."] = "Moved \"{0}\" to the book \"{1}\".";
        d["Đã lưu vào thư viện Kinh."] = "Saved to the prayer library.";
        d["Hãy chọn kinh cần xoá."] = "Please choose the prayer to delete.";
        d["xoá kinh \"{0}\""] = "delete the prayer \"{0}\"";
        d["Đã xoá. Lễ đã soạn trước đó không đổi."] = "Deleted. Masses that were already prepared are not changed.";
        d["Hãy chọn hoặc gõ một kinh."] = "Please choose or type a prayer.";
        d["Hãy gõ lời kinh"] = "Please type the prayer text";

        // ---- Soạn chữ cho một phần lễ ----
        d["Tên (để trống: lấy dòng đầu)"] = "Name (leave empty to use the first line)";
        d["Gõ hoặc dán chữ. Dòng trống là sang slide mới"] = "Type or paste the text. A blank line starts a new slide";
        d["Nối thêm vào chữ đã soạn (không thay)"] = "Add to the text already written (do not replace)";
        d["Lưu ý: bài này đã được sửa sau khi soạn. Soạn lại ở đây sẽ dùng chữ cũ, không có các sửa đó."] = "Note: this item was edited after it was written. Writing it again here uses the old text, without those edits.";
        d["Ô này đang có bài \"{0}\". Đưa chữ vào lễ sẽ thay bài đó (file bài vẫn còn)."] = "This slot already has \"{0}\". Putting the text into the Mass replaces it (the song file is kept).";
        d["Đưa vào lễ"] = "Put into the Mass";
        d["Chưa có chữ để tạo slide."] = "There is no text to make slides from yet.";
    }
}
