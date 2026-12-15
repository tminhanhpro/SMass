using System.IO.Compression;
using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>4.7: gói lễ, một file zip chứa thứ tự lễ, file bài, hình giáo xứ và danh sách font cần có.</summary>
public static class ServicePackage
{
    public sealed record Item(int Slot, string Entry, string FileName);
    public sealed record Manifest(int Version, ServiceOrder Order, List<Item> Files, List<string> Fonts);
    /// <summary>Bài trong gói trùng tên file với bài trong máy nhưng nội dung khác.</summary>
    public sealed record Clash(int Slot, string Title, string LocalPath);

    static string AppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    static string Parish => Path.Combine(AppData, "TrinhChieu", "parish.img");

    public const long BigBytes = 700L * 1024 * 1024, Fat32Bytes = 3500L * 1024 * 1024;

    /// <summary>12.7c: tổng dung lượng các file bài còn trên máy (gần đúng dung lượng gói, vì file .pptx đã nén sẵn).</summary>
    public static long EstimateBytes(ServiceOrder order)
    {
        long total = 0;
        foreach (var s in order.Slots)
        {
            if (s.Empty || s.Path.Length == 0) continue;
            try { var f = new FileInfo(s.Path); if (f.Exists) total += f.Length; } catch { /* đường dẫn hỏng thì bỏ qua */ }
        }
        return total;
    }

    /// <summary>12.7c: lời nhắc trước khi xuất gói lớn (thường do video). Rỗng = ổn. USB định dạng FAT32 không chứa nổi file trên 4 GB.</summary>
    public static string SizeAdvice(long bytes)
    {
        long mb = bytes / 1024 / 1024;
        if (bytes > Fat32Bytes) return Loc.TF("Gói lễ khoảng {0} MB, gần hoặc quá 4 GB: USB định dạng FAT32 sẽ không chứa nổi. Hãy bỏ bớt hoặc nén video, hoặc dùng USB định dạng exFAT/NTFS.", mb);
        if (bytes > BigBytes) return Loc.TF("Gói lễ khoảng {0} MB (thường do video): xuất và chép ra USB sẽ lâu. Nén video nhỏ lại nếu được.", mb);
        return "";
    }

    /// <summary>Trả về tên các bài không còn file nên không vào gói.</summary>
    public static List<string> Export(ServiceOrder order, string target)
    {
        var files = new List<Item>();
        var fonts = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var missing = new List<string>();
        string tmp = target + ".tmp";
        File.Delete(tmp);
        using (var zip = ZipFile.Open(tmp, ZipArchiveMode.Create))
        {
            for (int i = 0; i < order.Slots.Count; i++)
            {
                var s = order.Slots[i];
                if (s.Empty) continue;
                if (!File.Exists(s.Path)) { missing.Add(s.Title); continue; }
                string name = Path.GetFileName(s.Path), entry = $"files/{i}/{name}";
                // 12.7c: file lớn (thường có video đã nén sẵn) thì không nén lại cho nhanh
                bool big = new FileInfo(s.Path).Length > 50L * 1024 * 1024;
                zip.CreateEntryFromFile(s.Path, entry, big ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
                files.Add(new Item(i, entry, name));
                // font cần có = font bài dùng mà file không tự nhúng (gói cũ ghi tất cả font bài dùng; khi mở gói vẫn lọc lại)
                fonts.UnionWith(FontChecker.Check(s.Path, new HashSet<string>()).Missing);
            }
            if (File.Exists(Parish)) zip.CreateEntryFromFile(Parish, "hinh/parish.img");
            Text(zip, "goi.json", JsonSerializer.Serialize(new Manifest(1, order, files, fonts.ToList())));
            Text(zip, "font-can-co.txt", string.Join(Environment.NewLine, fonts));
        }
        File.Move(tmp, target, true);
        return missing;
    }

    static void Text(ZipArchive zip, string name, string text)
    {
        using var w = new StreamWriter(zip.CreateEntry(name).Open());
        w.Write(text);
    }

    public static Manifest Read(ZipArchive zip)
    {
        var e = zip.GetEntry("goi.json") ?? throw new InvalidDataException(Loc.T("Đây không phải gói lễ"));
        using var r = new StreamReader(e.Open());
        var m = JsonSerializer.Deserialize<Manifest>(r.ReadToEnd());
        if (m?.Order?.Slots == null || m.Files == null) throw new InvalidDataException(Loc.T("Gói lễ bị hỏng"));
        if (m.Version > 1) throw new InvalidDataException(Loc.T("Gói từ bản app mới hơn"));
        return m;
    }

    /// <summary>13.5d: danh sách font mà gói ghi là cần có (đọc nhanh từ goi.json, chưa giải gì ra máy).</summary>
    public static List<string> FontsNeeded(string package)
    {
        using var zip = ZipFile.OpenRead(package);
        return Read(zip).Fonts ?? new List<string>();
    }

    static string HashOfEntry(ZipArchiveEntry e)
    {
        using var s = e.Open();
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(s)).ToLowerInvariant();
    }

    public static List<Clash> Clashes(string package)
    {
        using var zip = ZipFile.OpenRead(package);
        var m = Read(zip);
        var local = LibraryDb.Instance.FileList().Where(f => File.Exists(f.Path)).ToList();
        var res = new List<Clash>();
        foreach (var it in m.Files)
        {
            if (it.Slot < 0 || it.Slot >= m.Order.Slots.Count || zip.GetEntry(it.Entry) is not { } e) continue;
            string hash = HashOfEntry(e);
            if (local.Any(f => f.Hash == hash)) continue;
            var same = local.FirstOrDefault(f => Path.GetFileName(f.Path).Equals(Path.GetFileName(it.FileName), StringComparison.OrdinalIgnoreCase));
            if (same.Path != null) res.Add(new Clash(it.Slot, m.Order.Slots[it.Slot].Title, same.Path));
        }
        return res;
    }

    /// <summary>Không bao giờ đè file đang có: bài mới được giải vào thư mục riêng trong Tài liệu\SMass\Goi-le.
    /// keepLocal: với bài trùng tên thì dùng file trong máy.</summary>
    public static ServiceOrder Import(string package, bool keepLocal, List<Clash> clashes)
    {
        using var zip = ZipFile.OpenRead(package);
        var m = Read(zip);
        var local = LibraryDb.Instance.FileList().Where(f => File.Exists(f.Path)).ToList();
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SMass", "Goi-le", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        // Đường dẫn của máy kia không dùng được: xóa hết, chỉ ô nào có file mới được điền lại
        foreach (var s in m.Order.Slots) { s.Path = ""; s.SongId = 0; }
        var added = new List<string>();
        foreach (var it in m.Files)
        {
            if (it.Slot < 0 || it.Slot >= m.Order.Slots.Count || zip.GetEntry(it.Entry) is not { } e) continue;
            string name = Path.GetFileName(it.FileName), ext = Path.GetExtension(name).ToLowerInvariant();
            if (ext is not (".pptx" or ".ppt" or ".ppsx" or ".pps")) continue;
            string hash = HashOfEntry(e);
            string? use = local.FirstOrDefault(f => f.Hash == hash).Path;
            if (use == null && keepLocal) use = clashes.FirstOrDefault(c => c.Slot == it.Slot)?.LocalPath;
            if (use == null)
            {
                use = Path.Combine(root, it.Slot.ToString(), name);
                Directory.CreateDirectory(Path.GetDirectoryName(use)!);
                e.ExtractToFile(use);
                added.Add(use);
            }
            m.Order.Slots[it.Slot].Path = use;
        }
        if (added.Count > 0) LibraryDb.Instance.ImportFiles(added);
        var all = LibraryDb.Instance.FileList();
        foreach (var s in m.Order.Slots)
            s.SongId = all.FirstOrDefault(f => f.Path.Equals(s.Path, StringComparison.OrdinalIgnoreCase)).SongId;

        if (!File.Exists(Parish) && zip.GetEntry("hinh/parish.img") is { } img)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Parish)!);
            img.ExtractToFile(Parish);
        }

        var store = OrderStore.Instance;
        string baseName = m.Order.Name.Trim().Length > 0 ? m.Order.Name.Trim() : "Lễ từ gói";
        m.Order.Name = baseName;
        for (int n = 1; store.Exists(m.Order.Name); n++) m.Order.Name = $"{baseName} (từ gói {n})";
        store.Save(m.Order);
        return m.Order;
    }

    /// <summary>Phép thử cho nhắc dung lượng gói. Rỗng = đạt.</summary>
    public static string SelfTest()
    {
        var bad = new List<string>();
        if (SizeAdvice(100L * 1024 * 1024).Length != 0) bad.Add("100 MB không cần nhắc");
        if (SizeAdvice(BigBytes + 1).Length == 0) bad.Add("trên 700 MB phải nhắc");
        if (!SizeAdvice(Fat32Bytes + 1).Contains("FAT32")) bad.Add("gần 4 GB phải nhắc FAT32");
        if (EstimateBytes(new ServiceOrder()) != 0) bad.Add("lễ trống phải là 0");
        var o = new ServiceOrder();
        o.Slots.Add(new OrderSlot { Title = "x", Path = Path.Combine(Path.GetTempPath(), "smass-khong-co-" + Guid.NewGuid().ToString("N") + ".pptx") });
        if (EstimateBytes(o) != 0) bad.Add("file không còn phải tính 0");
        return string.Join("; ", bad);
    }
}
