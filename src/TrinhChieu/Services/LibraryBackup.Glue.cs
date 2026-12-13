using Microsoft.Data.Sqlite;

namespace TrinhChieu.Services;

/// <summary>Phần nối LibraryBackup với cơ sở dữ liệu thật (LibraryDb) và thư mục dữ liệu của app.</summary>
public static partial class LibraryBackup
{
    public static string AppVersion
    {
        get { var v = typeof(LibraryBackup).Assembly.GetName().Version; return $"{v?.Major}.{v?.Minor}.{v?.Build}"; }
    }

    /// <summary>Sao lưu thư viện thật ra ổ hoặc thư mục root. Trả về đường dẫn gói.</summary>
    public static string CreateNow(string root, bool withFiles = false, IProgress<(int Done, int Total)>? progress = null)
    {
        var db = LibraryDb.Instance;
        return Create(root, DefaultDataDir, db.SnapshotTo, db.Count(), LibraryDb.CurrentSchema, AppVersion,
            libraryFiles: withFiles ? db.AllFiles().Select(f => f.Path).ToList() : null, progress: progress);
    }

    /// <summary>Số file PowerPoint còn trên máy, số file đã mất và tổng dung lượng (để hỏi có kèm vào gói không).</summary>
    public static (int Count, int Missing, long Bytes) LibraryFilesSize()
    {
        int count = 0, missing = 0; long bytes = 0;
        foreach (var (_, path) in LibraryDb.Instance.AllFiles())
        {
            try { var fi = new FileInfo(path); if (fi.Exists) { count++; bytes += fi.Length; } else missing++; }
            catch { missing++; }
        }
        return (count, missing, bytes);
    }

    /// <summary>Nơi đặt file bài khi khôi phục: Tài liệu\SMass (người dùng nhìn thấy và sửa được).</summary>
    public static string RestoredFilesRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SMass");

    public static BackupInfo InspectFile(string zipPath) => Inspect(zipPath, LibraryDb.CheckFile, LibraryDb.CurrentSchema);

    public static BackupInfo StageFile(string zipPath) => Stage(zipPath, DefaultDataDir, LibraryDb.CheckFile, LibraryDb.CurrentSchema, RestoredFilesRoot, LibraryDb.RemapPaths);

    /// <summary>Áp dụng khôi phục đang chờ (gọi ở đầu Main, trước khi mở cơ sở dữ liệu).</summary>
    public static string? ApplyPendingNow() => ApplyPending(DefaultDataDir);

    /// <summary>Chạy thử trên thư mục tạm, không đụng thư viện thật: sao lưu ra "USB" giả, khôi phục sang "máy" giả, so lại dữ liệu; gói bị sửa phải bị từ chối.</summary>
    public static void SelfTest(Action<string, bool> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "SMass", "bktest-" + Guid.NewGuid().ToString("N"));
        string a = Path.Combine(root, "A"), b = Path.Combine(root, "B"), usb = Path.Combine(root, "USB");
        try
        {
            Directory.CreateDirectory(a); Directory.CreateDirectory(b); Directory.CreateDirectory(usb);
            var dbA = new LibraryDb(Path.Combine(a, "library.db"));
            long id = dbA.AddSong("Đêm Thánh Vô Cùng", true);
            dbA.SetSeasons(id, new[] { "Giáng Sinh" });
            dbA.SetParts(id, new[] { "Nhập lễ" });
            dbA.AddSungDate(id, new DateOnly(2026, 12, 25));
            dbA.AddSong("Ave Maria");
            File.WriteAllText(Path.Combine(a, "settings.json"), "{\"Theme\":\"Do\"}");
            File.WriteAllText(Path.Combine(a, "refrain.json"), "{}");
            Directory.CreateDirectory(Path.Combine(a, "orders"));
            File.WriteAllText(Path.Combine(a, "orders", "le-1.json"), "[1]");

            string zip = Create(usb, a, dbA.SnapshotTo, dbA.Count(), LibraryDb.CurrentSchema, AppVersion);
            check("sao lưu: tạo được gói trong USB giả", File.Exists(zip) && zip.Contains(FolderName));
            var info = InspectFile(zip);
            check("sao lưu: gói đọc lại đạt, đúng 2 bài, có cài đặt và thứ tự lễ", info.Ok && info.Songs == 2 && info.Items.Contains("settings.json") && info.Items.Contains("orders/le-1.json"));

            // gói bị hỏng một chỗ phải bị từ chối
            string bad = Path.Combine(usb, "hong.zip");
            using (var src = new FileStream(zip, FileMode.Open, FileAccess.Read)) using (var dst = new FileStream(bad, FileMode.Create)) src.CopyTo(dst);
            using (var f = new FileStream(bad, FileMode.Open, FileAccess.ReadWrite)) { f.Seek(f.Length / 3, SeekOrigin.Begin); int x = f.ReadByte(); f.Seek(-1, SeekOrigin.Current); f.WriteByte((byte)(x ^ 0xFF)); }
            check("sao lưu: gói bị hỏng một byte bị từ chối", !InspectFile(bad).Ok);

            // máy B có thư viện khác, rồi khôi phục từ gói
            var dbB = new LibraryDb(Path.Combine(b, "library.db"));
            dbB.AddSong("Bài cũ của máy B");
            File.WriteAllText(Path.Combine(b, "settings.json"), "{\"Theme\":\"Tim\"}");
            SqliteConnection.ClearAllPools();
            Stage(zip, b, LibraryDb.CheckFile, LibraryDb.CurrentSchema);
            check("khôi phục: chuẩn bị xong nhưng thư viện cũ của máy chưa bị đụng", HasPending(b) && File.ReadAllText(Path.Combine(b, "settings.json")).Contains("Tim"));
            string? msg = ApplyPending(b);
            check("khôi phục: áp dụng ở lần mở app sau", msg != null && msg.StartsWith("Đã khôi phục"));
            var got = new LibraryDb(Path.Combine(b, "library.db")).List();
            check("khôi phục: bài, mùa, phần lễ, ngày hát, ⭐ giống bản gốc", got.Count == 2 && got.Any(x => x.Title == "Đêm Thánh Vô Cùng" && x.Favorite
                && x.Seasons.SequenceEqual(new[] { "Giáng Sinh" }) && x.Parts.SequenceEqual(new[] { "Nhập lễ" }) && x.LastSung == new DateOnly(2026, 12, 25)));
            check("khôi phục: cài đặt và thứ tự lễ về đúng, thư viện cũ được giữ ở before-restore",
                File.ReadAllText(Path.Combine(b, "settings.json")).Contains("Do") && File.Exists(Path.Combine(b, "orders", "le-1.json"))
                && Directory.GetDirectories(Path.Combine(b, "before-restore")).Length == 1);

            // 3.9b: gói kèm file, khôi phục sang máy chưa có file
            string c = Path.Combine(root, "C"), usb2 = Path.Combine(root, "USB2"), thu = Path.Combine(a, "bai");
            Directory.CreateDirectory(c); Directory.CreateDirectory(usb2); Directory.CreateDirectory(thu);
            string deck = Path.Combine(thu, "Dem.pptx");
            DeckText.WriteSample(deck, ("Arial", "Đêm thánh"));
            dbA.AddFile(id, deck);
            File.WriteAllText(Path.Combine(a, "refrain.json"), System.Text.Json.JsonSerializer.Serialize(
                new Dictionary<string, Dictionary<string, bool>> { [Path.GetFullPath(deck).ToLowerInvariant()] = new() { ["256"] = true } }));
            string zipF = Create(usb2, a, dbA.SnapshotTo, dbA.Count(), LibraryDb.CurrentSchema, AppVersion, libraryFiles: new[] { deck, deck + ".mat.pptx" });
            var inf = InspectFile(zipF);
            check("sao lưu kèm file: gói đạt, có đúng 1 file PowerPoint", inf.Ok && inf.Items.Count(x => x.StartsWith("files/", StringComparison.Ordinal)) == 1);
            File.Delete(deck);
            Stage(zipF, c, LibraryDb.CheckFile, LibraryDb.CurrentSchema, Path.Combine(root, "TaiLieu"), LibraryDb.RemapPaths);
            SqliteConnection.ClearAllPools();
            ApplyPending(c);
            var back = new LibraryDb(Path.Combine(c, "library.db")).List().SelectMany(x => x.Files).Single().Path;
            check("khôi phục kèm file: file được chép ra và thư viện trỏ đúng chỗ mới", back != deck && File.Exists(back) && back.Contains("Khoi-phuc-"));
            check("khôi phục kèm file: điệp khúc đánh dấu tay đi theo đường dẫn mới", File.ReadAllText(Path.Combine(c, "refrain.json")).Contains("Khoi-phuc-", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            Logger.Error("Tự kiểm tra sao lưu lỗi", ex);
            check("sao lưu/khôi phục chạy không lỗi: " + ex.Message, false);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(root, true); } catch { /* thư mục tạm */ }
        }
    }
}
