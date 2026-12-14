namespace TrinhChieu.Services;

/// <summary>12.18d: bài tập mẫu "Hát Lên Mừng Chúa" cho Hướng dẫn nhanh. Lời do app tự viết ngắn để tập (không phải bài hát có bản quyền).
/// File nằm ở %AppData%\TrinhChieu\huong-dan, tạo lại nếu bị xoá; bài được thêm vào thư viện một lần.</summary>
public static class GuideSample
{
    public const string Title = "Hát Lên Mừng Chúa (bài tập mẫu)";

    const string Lyrics =
@"Hát Lên Mừng Chúa

ĐK: Hát lên, hát lên mừng Chúa,
cùng nhau ca ngợi Người muôn đời.

1. Này đây cả đoàn con tụ họp,
dâng lên Chúa lời ca tạ ơn.
Người luôn yêu thương và dẫn dắt,
chúng con vững bước theo Chúa đi.

2. Xin Chúa ban cho đời bình an,
cho muôn nhà hòa thuận yêu thương.
Lời Người soi sáng bước đường con,
suốt đời xin hát mừng Danh Người.";

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "huong-dan", "Hat-Len-Mung-Chua.pptx");

    /// <summary>Tạo file mẫu nếu chưa có và thêm vào thư viện nếu chưa có. Trả về (đường dẫn, true nếu vừa thêm vào thư viện).</summary>
    public static (string Path, bool AddedToLibrary) Ensure()
    {
        string path = FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!File.Exists(path))
        {
            var t = LyricSplitter.Templates.First(x => x.Name == "Bài hát");
            var res = LyricSplitter.Split(Lyrics, t, Title);
            PptxWriter.Write(path, res.Slides);
        }
        var db = LibraryDb.Instance;
        if (db.FindSongByPath(path) != null) return (path, false);
        long id = db.AddSong(Title);
        db.AddFile(id, path);
        db.SetParts(id, new[] { "Nhập lễ" });
        return (path, true);
    }
}
