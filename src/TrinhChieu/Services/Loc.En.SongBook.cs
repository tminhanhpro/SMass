namespace TrinhChieu.Services;

/// <summary>Phần 6c-1 (14.6c): bản dịch tiếng Anh cho hộp Sách hát, hộp Bài mới (tạo bài trong thư viện) và hộp Xem trước bài (nhấn \"Xem trước\" trên thẻ bài). Thông điệp từ SongBookStore, SongExport, DeckConvert dịch ở 14.7.</summary>
public static partial class Loc
{
    static void FillSongBook(Dictionary<string, string> d)
    {
        // ---- hộp Sách hát ----
        d["Tìm sách"] = "Search books";
        d["Tên sách mới"] = "New book name";
        d["Tìm theo tên bài hoặc lời"] = "Search by song title or lyrics";
        d["Tìm trong cả thư viện (để thêm bài vào sách)"] = "Search the whole library (to add songs to the book)";
        d["Tạo sách"] = "Create book";
        d["Xoá sách"] = "Delete book";
        d["Bài mới…"] = "New song…";
        d["Đổi tên bài"] = "Rename song";
        d["Xoá bài khỏi thư viện"] = "Remove song from library";
        d["Thêm vào sách"] = "Add to book";
        d["Bỏ khỏi sách"] = "Remove from book";
        d["Xuất sách này"] = "Export this book";
        d["Thêm vào lễ"] = "Add to Mass";
        d["Gõ tên rồi bấm \"Tạo sách\"."] = "Type a name, then click \"Create book\".";
        d["Đang hiện 300 bài đầu, gõ thêm để lọc."] = "Showing the first 300 songs; type more to filter.";
        d["Chưa có bài. Tích \"Tìm trong cả thư viện\" để thêm."] = "No songs yet. Tick \"Search the whole library\" to add some.";
        d["xoá sách \"{0}\""] = "delete the book \"{0}\"";
        d["Đã tạo bài mới và thêm vào sách \"{0}\"."] = "The new song was created and added to the book \"{0}\".";
        d["Đã tạo bài mới trong thư viện (chưa có sách nào được chọn)."] = "The new song was created in the library (no book is selected).";
        d["Không tạo được bài: "] = "Could not create the song: ";
        d["Đổi tên"] = "Rename";
        d["Đã đổi tên thành \"{0}\". File .pptx giữ nguyên tên cũ."] = "Renamed to \"{0}\". The .pptx file keeps its old name.";
        d["Không đổi được tên: "] = "Could not rename: ";
        d["Hãy chọn một bài."] = "Please choose a song.";
        d["Hãy chọn một sách."] = "Please choose a book.";
        d["Hãy chọn một sách và một bài."] = "Please choose a book and a song.";
        d["Đã thêm \"{0}\" vào sách \"{1}\"."] = "Added \"{0}\" to the book \"{1}\".";
        d["Đã bỏ \"{0}\" khỏi sách (bài vẫn còn trong thư viện)."] = "Removed \"{0}\" from the book (the song stays in the library).";
        d["File của bài này không còn trên máy."] = "This song's file is no longer on this computer.";
        d["Chọn thư mục để xuất sách"] = "Choose a folder to export the book to";
        d["Đã xuất {0} file"] = "Exported {0} files";
        d[", {0} file không còn trên máy"] = ", {0} files are no longer on this computer";
        d[", {0} file chép lỗi"] = ", {0} files failed to copy";
        d["Không xuất được: "] = "Could not export: ";
        d["Đã xoá \"{0}\" khỏi thư viện. File .pptx trên máy không bị xoá."] = "Removed \"{0}\" from the library. The .pptx file on this computer is not deleted.";

        // ---- hộp Bài mới ----
        d["Bài mới"] = "New song";
        d["Tên bài"] = "Song title";
        d["Dán hoặc gõ lời. Dòng trống là sang slide mới; dòng bắt đầu bằng ĐK là điệp khúc"] = "Paste or type the lyrics. A blank line starts a new slide; a line starting with ĐK is the refrain";
        d["Tạo bài"] = "Create song";
        d["Chưa có slide"] = "No slides yet";
        d["{0} slide"] = "{0} slides";
        d["Cần có tên bài và lời để tạo slide."] = "A song title and lyrics are needed to create the slides.";

        // ---- hộp Xem trước bài ----
        d["SLIDE {0}/{1}"] = "SLIDE {0}/{1}";
        d["Slide này không có chữ để sửa (có thể toàn hình)."] = "This slide has no text to edit (it may be all pictures).";
        d["Đã lưu lúc {0:HH:mm:ss}"] = "Saved at {0:HH:mm:ss}";
        d["Đang nhờ PowerPoint tạo ảnh các trang..."] = "Asking PowerPoint to make images of the pages...";
        d["Không tạo được ảnh. Máy cần có PowerPoint."] = "Could not make the images. This computer needs PowerPoint.";
        d["{0} trang."] = "{0} pages.";
        d["Không tạo được ảnh xem trước."] = "Could not make the preview images.";
        d["Bài này không còn file trên máy."] = "This song no longer has a file on this computer.";
        d["Sửa chữ ngay trong từng slide, tự lưu sau khi ngừng gõ (file được sao lưu một lần trước khi sửa, giữ 3 bản cũ)."] = "Edit the text right inside each slide; it saves automatically after you stop typing (the file is backed up once before editing, keeping 3 old copies).";
        d["Lời đọc từ file (chỉ để xem; sửa chữ ở màn chiếu bằng nhấn đúp trên xem trước)."] = "Lyrics read from the file (view only; to edit text, double-click the preview on the show screen).";
        d["File không có chữ (có thể toàn hình)."] = "The file has no text (it may be all pictures).";
        d["File .ppt hoặc .pps cũ chưa chuyển được sang .pptx nên chỉ xem được. Cần có PowerPoint để chuyển."] = "This old .ppt or .pps file could not be converted to .pptx, so it can only be viewed. PowerPoint is needed to convert it.";
        d["Không đọc được file (hỏng hoặc không phải .pptx, .ppsx)."] = "Could not read the file (damaged, or not a .pptx or .ppsx).";
    }
}
