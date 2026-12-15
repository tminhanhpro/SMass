using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>Kết quả kiểm tra một file cơ sở dữ liệu thư viện (xem LibraryDb.CheckFile).</summary>
public sealed record DbCheck(bool Ok, int Schema, int Songs, string Message);

/// <summary>Thông tin một gói sao lưu, đọc từ manifest.json và đã kiểm tra nguyên vẹn. Problems rỗng = dùng được.</summary>
public sealed record BackupInfo(string ZipPath, DateTime CreatedLocal, string AppVersion, string Machine, int Songs, int Schema, string[] Items, string[] Problems)
{
    public bool Ok => Problems.Length == 0;
}

/// <summary>Một ổ có thể chép sao lưu vào (USB).</summary>
public sealed record DriveChoice(string Root, string Label, long FreeBytes)
{
    public string Display => (Root.TrimEnd('\\', '/') + (Label.Length > 0 ? " " + Label : "")).Trim();
}

/// <summary>Bước 3.9: sao lưu toàn bộ thư viện (danh sách bài, mùa, phần lễ, ngày hát), cài đặt, điệp khúc đã đánh dấu và thứ tự lễ ra USB
/// thành MỘT file .zip, và khôi phục từ file đó trên máy khác.
/// Gói gồm: library.db (bản chép nhất quán), settings.json, refrain.json, thư mục orders (thứ tự lễ, làm ở 4.2) và manifest.json
/// (ngày giờ, máy, phiên bản, số bài, dấu vân tay SHA-256 từng file).
/// An toàn: ghi ra file .tmp rồi đổi tên (rút USB giữa chừng không để lại gói hỏng), đọc lại kiểm tra ngay sau khi ghi,
/// khi khôi phục kiểm tra lại dấu vân tay và độ nguyên vẹn của cơ sở dữ liệu trước khi đụng vào dữ liệu hiện tại.
/// Khôi phục không đè ngay (cơ sở dữ liệu đang mở): gói được giải sẵn vào thư mục chờ, đến lần mở app sau (trước khi mở cơ sở dữ liệu)
/// dữ liệu cũ được dọn sang thư mục before-restore (giữ 3 bản) rồi dữ liệu mới vào chỗ.</summary>
public static partial class LibraryBackup
{
    public const int FormatVersion = 2;            // 2: có thể kèm file PowerPoint (3.9b)
    public const int KeepWithFilesOnDrive = 3;     // gói kèm file nặng nên giữ ít hơn
    const string WithFilesMark = "-kem-file";
    const string FilesPrefix = "files/";
    public const string FolderName = "SMass-Sao-luu";
    public const int KeepOnDrive = 10;
    public const int KeepBeforeRestore = 3;

    const string Manifest = "manifest.json";
    const string DbEntry = "library.db";

    public static string DefaultDataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu");

    static string PendingDir(string dataDir) => Path.Combine(dataDir, "restore-pending");
    static string BeforeDir(string dataDir) => Path.Combine(dataDir, "before-restore");

    sealed class ManifestFile
    {
        public int Format { get; set; }
        public string CreatedUtc { get; set; } = "";
        public string AppVersion { get; set; } = "";
        public string Machine { get; set; } = "";
        public int Songs { get; set; }
        public int Schema { get; set; }
        public Dictionary<string, string> Sha256 { get; set; } = new();
        /// <summary>Tên file trong gói -> đường dẫn gốc trên máy đã sao lưu.</summary>
        public Dictionary<string, string> Files { get; set; } = new();
    }

    // ---------- Chọn nơi lưu ----------

    /// <summary>Các ổ USB đang cắm (ổ tháo rời, đã sẵn sàng). Ổ cứng ngoài Windows coi là ổ cố định nên không có ở đây: dùng nút chọn thư mục.</summary>
    public static IReadOnlyList<DriveChoice> UsbDrives()
    {
        var l = new List<DriveChoice>();
        try
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Removable || !d.IsReady) continue;
                    string label = "";
                    try { label = d.VolumeLabel ?? ""; } catch { /* không đọc được nhãn ổ thì bỏ qua */ }
                    l.Add(new DriveChoice(d.RootDirectory.FullName, label, d.AvailableFreeSpace));
                }
                catch { /* ổ vừa rút giữa chừng */ }
            }
        }
        catch (Exception ex) { Logger.Error("Không liệt kê được ổ USB", ex); }
        return l;
    }

    /// <summary>Thư mục chứa các gói sao lưu trong ổ/thư mục đã chọn.</summary>
    public static string FolderIn(string root) => Path.Combine(root, FolderName);

    public static string NewFileName(DateTime nowLocal) => $"SMass-sao-luu-{nowLocal:yyyyMMdd-HHmmss}.zip";

    /// <summary>Các gói sao lưu trong ổ/thư mục, mới nhất đứng đầu.</summary>
    public static IReadOnlyList<string> ListIn(string root)
    {
        try
        {
            string dir = FolderIn(root);
            if (!Directory.Exists(dir)) return Array.Empty<string>();
            return Directory.GetFiles(dir, "SMass-sao-luu-*.zip").OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();
        }
        catch { return Array.Empty<string>(); }
    }

    // ---------- Sao lưu ----------

    /// <summary>Tạo gói sao lưu trong root\SMass-Sao-luu. snapshotDb chép cơ sở dữ liệu ra file chỉ định (nhất quán dù app đang ghi).
    /// Trả về đường dẫn gói. Lỗi thì ném ngoại lệ (dùng FriendlyError để đổi ra câu dễ hiểu); không để lại file dở.</summary>
    public static string Create(string root, string dataDir, Action<string> snapshotDb, int songs, int schema, string appVersion, DateTime? now = null,
        IReadOnlyList<string>? libraryFiles = null, IProgress<(int Done, int Total)>? progress = null)
    {
        DateTime stamp = now ?? DateTime.Now;
        string dir = FolderIn(root);
        Directory.CreateDirectory(dir);
        string final = Path.Combine(dir, NewFileName(stamp));
        bool withFiles = libraryFiles != null;
        string mark = withFiles ? WithFilesMark : "";
        final = Path.Combine(dir, $"SMass-sao-luu-{stamp:yyyyMMdd-HHmmss}{mark}.zip");
        if (File.Exists(final)) final = Path.Combine(dir, $"SMass-sao-luu-{stamp:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}{mark}.zip");
        string tmpZip = final + ".tmp";
        string work = Path.Combine(Path.GetTempPath(), "SMass", "backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            string dbCopy = Path.Combine(work, DbEntry);
            snapshotDb(dbCopy);

            var sources = new List<(string Entry, string Path)> { (DbEntry, dbCopy) };
            sources.AddRange(DataFiles(dataDir));
            var originals = new Dictionary<string, string>();
            int n = 0;
            foreach (var path in libraryFiles ?? Array.Empty<string>())
            {
                if (!File.Exists(path) || !IsDeck(path)) continue;   // file đã mất: bỏ qua, số lượng báo ở giao diện
                string entry = $"{FilesPrefix}{++n:D5}/{Path.GetFileName(path)}";
                sources.Add((entry, path));
                originals[entry] = path;
            }

            long need = sources.Sum(s => SafeLength(s.Path)) + (1 << 20);
            try
            {
                var di = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root))!);
                if (di.IsReady && di.AvailableFreeSpace < need)
                    throw new IOException(Loc.TF("Ổ đích không đủ chỗ: cần khoảng {0} MB, còn {1} MB.", Mb(need), Mb(di.AvailableFreeSpace)));
            }
            catch (IOException) { throw; }
            catch { /* không đọc được dung lượng trống (ví dụ ổ mạng) thì cứ ghi, lỗi đầy ổ sẽ báo sau */ }

            var man = new ManifestFile
            {
                Format = withFiles ? 2 : 1,
                CreatedUtc = stamp.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
                AppVersion = appVersion,
                Machine = Environment.MachineName,
                Songs = songs,
                Schema = schema,
                Files = originals,
            };

            using (var fs = new FileStream(tmpZip, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false))
            {
                for (int i = 0; i < sources.Count; i++)
                {
                    var (entry, path) = sources[i];
                    man.Sha256[entry] = AddFile(zip, entry, path);
                    progress?.Report((i + 1, sources.Count));
                }
                var me = zip.CreateEntry(Manifest, CompressionLevel.Optimal);
                using var ms = me.Open();
                JsonSerializer.Serialize(ms, man, new JsonSerializerOptions { WriteIndented = true });
            }

            // Đọc lại ngay: hỏng thì báo luôn, không để người dùng tin là đã có bản sao lưu
            var back = Inspect(tmpZip, _ => new DbCheck(true, schema, songs, ""), int.MaxValue, verifyDb: false);
            if (!back.Ok) throw new InvalidDataException(Loc.T("Gói vừa ghi đọc lại không khớp: ") + back.Problems[0]);

            File.Move(tmpZip, final);
            Logger.Info($"Đã sao lưu thư viện ({songs} bài) -> {final}");
            Prune(dir);
            return final;
        }
        catch
        {
            try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { /* ổ đã rút */ }
            throw;
        }
        finally { try { Directory.Delete(work, true); } catch { /* thư mục tạm */ } }
    }

    static long SafeLength(string p) { try { return new FileInfo(p).Length; } catch { return 0; } }
    static long Mb(long bytes) => Math.Max(1, bytes / (1024 * 1024));

    /// <summary>Các file dữ liệu ngoài cơ sở dữ liệu: settings.json, refrain.json và mọi file trong thư mục orders (thứ tự lễ).</summary>
    static IEnumerable<(string Entry, string Path)> DataFiles(string dataDir)
    {
        foreach (var name in new[] { "settings.json", "refrain.json" })
        {
            string p = Path.Combine(dataDir, name);
            if (File.Exists(p)) yield return (name, p);
        }
        string orders = Path.Combine(dataDir, "orders");
        if (Directory.Exists(orders))
            foreach (var f in Directory.GetFiles(orders, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
                yield return ("orders/" + Path.GetRelativePath(orders, f).Replace('\\', '/'), f);
    }

    static string AddFile(ZipArchive zip, string entry, string path)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var e = zip.CreateEntry(entry, IsDeck(entry) ? CompressionLevel.Fastest : CompressionLevel.Optimal);   // pptx vốn đã nén
        e.LastWriteTime = File.GetLastWriteTime(path);
        using var o = e.Open();
        var buf = new byte[81920];
        int n;
        while ((n = input.Read(buf, 0, buf.Length)) > 0) { sha.AppendData(buf, 0, n); o.Write(buf, 0, n); }
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    static void Prune(string dir)
    {
        try
        {
            var all = Directory.GetFiles(dir, "SMass-sao-luu-*.zip").OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();
            bool Heavy(string f) => Path.GetFileNameWithoutExtension(f).EndsWith(WithFilesMark, StringComparison.Ordinal);
            foreach (var old in all.Where(f => !Heavy(f)).Skip(KeepOnDrive).Concat(all.Where(Heavy).Skip(KeepWithFilesOnDrive)))
            {
                try { File.Delete(old); } catch (Exception ex) { Logger.Error("Không xoá được gói sao lưu cũ " + old, ex); }
            }
            foreach (var junk in Directory.GetFiles(dir, "SMass-sao-luu-*.zip.tmp"))
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(junk) > TimeSpan.FromHours(1)) { try { File.Delete(junk); } catch { } }
        }
        catch { /* dọn dẹp không bao giờ được làm hỏng việc sao lưu */ }
    }

    // ---------- Kiểm tra gói ----------

    static string Sha(Stream s)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buf = new byte[81920];
        int n;
        while ((n = s.Read(buf, 0, buf.Length)) > 0) sha.AppendData(buf, 0, n);
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }

    /// <summary>Mở gói, đọc manifest, kiểm tra từng file (dấu vân tay) và cơ sở dữ liệu bên trong. Không đụng dữ liệu hiện tại.
    /// currentSchema: phiên bản cấu trúc cơ sở dữ liệu của app này; gói từ bản app mới hơn thì từ chối.
    /// verifyDb=false chỉ dùng ngay sau khi ghi gói (đã tự chép từ cơ sở dữ liệu đang chạy).</summary>
    public static BackupInfo Inspect(string zipPath, Func<string, DbCheck> checkDb, int currentSchema, bool verifyDb = true)
    {
        var problems = new List<string>();
        var items = new List<string>();
        ManifestFile? man = null;
        string tmp = Path.Combine(Path.GetTempPath(), "SMass", "inspect-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            var me = zip.GetEntry(Manifest);
            if (me == null) problems.Add(Loc.T("Đây không phải gói sao lưu của SMass (thiếu manifest.json)."));
            else
            {
                try { using var s = me.Open(); man = JsonSerializer.Deserialize<ManifestFile>(s); }
                catch { problems.Add(Loc.T("manifest.json trong gói bị hỏng.")); }
            }
            if (man != null)
            {
                if (man.Format > FormatVersion) problems.Add(Loc.T("Gói này tạo bởi bản SMass mới hơn, hãy cập nhật app rồi thử lại."));
                if (man.Schema > currentSchema) problems.Add(Loc.T("Thư viện trong gói thuộc bản app mới hơn bản đang chạy, hãy cập nhật app rồi thử lại."));
                if (!man.Sha256.ContainsKey(DbEntry)) problems.Add(Loc.T("Gói thiếu cơ sở dữ liệu thư viện (library.db)."));
                foreach (var (name, want) in man.Sha256)
                {
                    if (!SafeEntryName(name)) { problems.Add(Loc.T("Tên file lạ trong gói: ") + name); continue; }
                    var e = zip.GetEntry(name);
                    if (e == null) { problems.Add(Loc.T("Gói thiếu file ") + name); continue; }
                    string got;
                    try { using var s = e.Open(); got = Sha(s); }
                    catch (Exception ex) { problems.Add(Loc.TF("Không đọc được {0}: {1}", name, ex.Message)); continue; }
                    if (got != want) problems.Add(Loc.TF("File {0} trong gói bị hỏng hoặc bị sửa (dấu vân tay không khớp).", name));
                    else items.Add(name);
                }
                if (verifyDb && problems.Count == 0)
                {
                    Directory.CreateDirectory(tmp);
                    string dbTmp = Path.Combine(tmp, DbEntry);
                    zip.GetEntry(DbEntry)!.ExtractToFile(dbTmp, true);
                    var chk = checkDb(dbTmp);
                    if (!chk.Ok) problems.Add(Loc.T("Cơ sở dữ liệu trong gói không mở được hoặc bị lỗi: ") + chk.Message);
                    else
                    {
                        if (chk.Schema > currentSchema) problems.Add(Loc.T("Thư viện trong gói thuộc bản app mới hơn bản đang chạy."));
                        man.Songs = chk.Songs;   // số bài thật đọc từ cơ sở dữ liệu, không tin con số ghi tay
                    }
                }
            }
        }
        catch (Exception ex)
        {
            problems.Add(Loc.T("Không mở được file sao lưu: ") + ex.Message);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }

        DateTime created = DateTime.MinValue;
        if (man != null && DateTime.TryParse(man.CreatedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var u))
            created = u.ToLocalTime();
        return new BackupInfo(zipPath, created, man?.AppVersion ?? "", man?.Machine ?? "", man?.Songs ?? 0, man?.Schema ?? 0,
            items.OrderBy(x => x, StringComparer.Ordinal).ToArray(), problems.ToArray());
    }

    /// <summary>Chỉ nhận tên file an toàn trong gói: library.db, settings.json, refrain.json, orders/... (không có .. hay đường dẫn tuyệt đối).</summary>
    static bool SafeEntryName(string name)
    {
        if (name is DbEntry or "settings.json" or "refrain.json") return true;
        bool deck = name.StartsWith(FilesPrefix, StringComparison.Ordinal) && IsDeck(name) && name.Split('/').Length == 3;   // chỉ nhận .ppt/.pptx
        if (!deck && (!name.StartsWith("orders/", StringComparison.Ordinal) || name.Length <= 7)) return false;
        if (name.Contains('\\') || name.Contains(':') || name.StartsWith("/")) return false;
        return name.Split('/').All(part => part.Length > 0 && part != "." && part != "..");
    }

    static bool IsDeck(string name) => name.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".ppt", StringComparison.OrdinalIgnoreCase);

    /// <summary>Mô tả ngắn một gói để hiện cho người dùng.</summary>
    public static string Describe(BackupInfo i)
    {
        string when = i.CreatedLocal == DateTime.MinValue ? Loc.T("không rõ ngày") : i.CreatedLocal.ToString("dd/MM/yyyy HH:mm");
        string orders = i.Items.Count(x => x.StartsWith("orders/", StringComparison.Ordinal)) is var n and > 0 ? Loc.TF(", {0} file thứ tự lễ", n) : "";
        string from = i.Machine.Length > 0 ? Loc.TF(" · máy {0}", i.Machine) : "";
        string ver = i.AppVersion.Length > 0 ? Loc.TF(" · bản SMass {0}", i.AppVersion) : "";
        return $"{when}{from}{ver}\n" + Loc.TF("{0} bài trong thư viện", i.Songs) + orders +
               (i.Items.Contains("settings.json") ? Loc.T(", có cài đặt") : "") + (i.Items.Contains("refrain.json") ? Loc.T(", có điệp khúc đã đánh dấu") : "") + "." +
               (i.Items.Count(x => x.StartsWith(FilesPrefix, StringComparison.Ordinal)) is var f and > 0
                   ? Loc.TF("\nCó kèm {0} file PowerPoint.", f) : Loc.T("\nKhông kèm file PowerPoint."));
    }

    // ---------- Khôi phục ----------

    /// <summary>Kiểm tra gói rồi giải sẵn vào thư mục chờ restore-pending. Dữ liệu hiện tại chưa bị đụng tới: việc thay thế xảy ra ở lần mở app sau (ApplyPending).
    /// Gói không đạt thì ném InvalidDataException với lý do.</summary>
    public static BackupInfo Stage(string zipPath, string dataDir, Func<string, DbCheck> checkDb, int currentSchema,
        string? filesRoot = null, Action<string, IReadOnlyDictionary<string, string>>? remapDb = null)
    {
        var info = Inspect(zipPath, checkDb, currentSchema);
        if (!info.Ok) throw new InvalidDataException(info.Problems[0]);
        string pend = PendingDir(dataDir);
        try { if (Directory.Exists(pend)) Directory.Delete(pend, true); } catch { /* sẽ ghi đè */ }
        Directory.CreateDirectory(pend);
        using (var zip = ZipFile.OpenRead(zipPath))
        {
            foreach (var name in info.Items.Where(x => !x.StartsWith(FilesPrefix, StringComparison.Ordinal)))
            {
                string dest = Path.Combine(pend, name.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                zip.GetEntry(name)!.ExtractToFile(dest, true);
            }
        }
        try { RestoreDecks(zipPath, pend, filesRoot ?? Path.Combine(dataDir, "files"), remapDb); }
        catch { CancelPending(dataDir); throw; }
        File.WriteAllText(Path.Combine(pend, "pending.json"), JsonSerializer.Serialize(new
        {
            from = zipPath,
            created = info.CreatedLocal.ToString("o", CultureInfo.InvariantCulture),
            songs = info.Songs,
            items = info.Items,
        }));
        Logger.Info($"Đã chuẩn bị khôi phục từ {zipPath} ({info.Songs} bài), sẽ áp dụng ở lần mở app sau");
        return info;
    }

    /// <summary>3.9b: giải các file PowerPoint trong gói vào một thư mục MỚI (không bao giờ đè file đang có) rồi đổi đường dẫn
    /// trong cơ sở dữ liệu và refrain.json đang chờ. Máy này đã có đúng file đó ở chỗ cũ (nội dung giống hệt) thì dùng luôn, không chép thêm.</summary>
    static void RestoreDecks(string zipPath, string pend, string filesRoot, Action<string, IReadOnlyDictionary<string, string>>? remapDb)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        ManifestFile man;
        using (var s = zip.GetEntry(Manifest)!.Open()) man = JsonSerializer.Deserialize<ManifestFile>(s)!;
        if (man.Files.Count == 0) return;
        if (remapDb == null) throw new InvalidOperationException(Loc.T("Gói có kèm file nhưng không đổi được đường dẫn."));
        string dest = Path.Combine(filesRoot, "Khoi-phuc-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..4]);
        var map = new Dictionary<string, string>();
        try
        {
            foreach (var (entry, original) in man.Files)
            {
                if (!man.Sha256.TryGetValue(entry, out var want) || !SafeEntryName(entry)) continue;
                if (SameFile(original, want)) continue;
                string target = Path.Combine(dest, entry[FilesPrefix.Length..].Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                zip.GetEntry(entry)!.ExtractToFile(target, false);
                map[original] = target;
            }
            if (map.Count == 0) return;
            remapDb(Path.Combine(pend, DbEntry), map);
            RemapRefrain(Path.Combine(pend, "refrain.json"), map);
            OrderStore.RemapPaths(Path.Combine(pend, "orders"), map);
        }
        catch
        {
            try { if (Directory.Exists(dest)) Directory.Delete(dest, true); } catch { }
            throw;
        }
    }

    static bool SameFile(string path, string sha)
    {
        try
        {
            if (!File.Exists(path)) return false;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Sha(fs) == sha;
        }
        catch { return false; }
    }

    static void RemapRefrain(string file, IReadOnlyDictionary<string, string> map)
    {
        if (!File.Exists(file)) return;
        try
        {
            var all = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(file));
            if (all == null) return;
            foreach (var (from, to) in map)
                if (all.Remove(from.ToLowerInvariant(), out var v)) all[Path.GetFullPath(to).ToLowerInvariant()] = v;
            File.WriteAllText(file, JsonSerializer.Serialize(all));
        }
        catch (Exception ex) { Logger.Error("Không đổi được đường dẫn trong refrain.json", ex); }
    }

    /// <summary>Có việc khôi phục đang chờ không.</summary>
    public static bool HasPending(string dataDir) => File.Exists(Path.Combine(PendingDir(dataDir), "pending.json"));

    /// <summary>Hủy việc khôi phục đang chờ (chưa áp dụng).</summary>
    public static void CancelPending(string dataDir)
    {
        try { if (Directory.Exists(PendingDir(dataDir))) Directory.Delete(PendingDir(dataDir), true); }
        catch (Exception ex) { Logger.Error("Không hủy được khôi phục đang chờ", ex); }
    }

    static readonly string[] Live = { "library.db", "library.db-wal", "library.db-shm", "settings.json", "refrain.json" };

    /// <summary>GỌI ĐẦU TIÊN khi mở app, trước khi bất kỳ phần nào mở cơ sở dữ liệu hay đọc cài đặt.
    /// Có khôi phục đang chờ thì: dọn dữ liệu hiện tại sang before-restore\ngày-giờ (giữ 3 bản), đưa dữ liệu trong gói vào chỗ.
    /// Lỗi giữa chừng thì trả dữ liệu cũ về chỗ cũ. Trả về câu thông báo cho người dùng, hoặc null nếu không có gì chờ.</summary>
    public static string? ApplyPending(string dataDir)
    {
        string pend = PendingDir(dataDir);
        if (!File.Exists(Path.Combine(pend, "pending.json"))) return null;
        string before = Path.Combine(BeforeDir(dataDir), DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        var moved = new List<(string From, string To)>();
        try
        {
            Directory.CreateDirectory(before);
            // 1) dọn dữ liệu hiện tại sang before (chờ tối đa ~10 giây nếu bản app cũ chưa kịp đóng file)
            foreach (var name in Live)
            {
                string src = Path.Combine(dataDir, name);
                if (!File.Exists(src)) continue;
                string dst = Path.Combine(before, name);
                Retry(() => File.Move(src, dst));
                moved.Add((src, dst));
            }
            string ordersNow = Path.Combine(dataDir, "orders");
            if (Directory.Exists(ordersNow))
            {
                string dst = Path.Combine(before, "orders");
                Retry(() => Directory.Move(ordersNow, dst));
                moved.Add((ordersNow, dst));
            }
            // 2) đưa dữ liệu trong gói vào chỗ
            foreach (var f in Directory.GetFiles(pend, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(pend, f);
                if (rel == "pending.json") continue;
                string dest = Path.Combine(dataDir, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Move(f, dest, true);
            }
            int songs = 0; string when = "";
            try
            {
                using var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(pend, "pending.json")));
                songs = d.RootElement.GetProperty("songs").GetInt32();
                if (DateTime.TryParse(d.RootElement.GetProperty("created").GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var c))
                    when = c.ToString("dd/MM/yyyy HH:mm");
            }
            catch { /* chỉ để hiện thông báo */ }
            try { Directory.Delete(pend, true); } catch { }
            PruneBefore(dataDir);
            string msg = Loc.T("Đã khôi phục thư viện") + (when.Length > 0 ? Loc.TF(" từ bản sao lưu {0}", when) : "") + Loc.TF(" ({0} bài). Dữ liệu cũ của máy này được giữ ở {1}.", songs, before);
            Logger.Info(msg);
            return msg;
        }
        catch (Exception ex)
        {
            Logger.Error("Khôi phục thất bại, đang trả dữ liệu cũ về chỗ cũ", ex);
            foreach (var name in Live)
            {
                try { string p = Path.Combine(dataDir, name); if (File.Exists(p)) File.Delete(p); } catch { }
            }
            try { string o = Path.Combine(dataDir, "orders"); if (Directory.Exists(o)) Directory.Delete(o, true); } catch { }
            for (int i = moved.Count - 1; i >= 0; i--)
            {
                try
                {
                    var (from, to) = moved[i];
                    if (Directory.Exists(to)) Directory.Move(to, from); else if (File.Exists(to)) File.Move(to, from, true);
                }
                catch (Exception ex2) { Logger.Error("Không trả được " + moved[i].From, ex2); }
            }
            try { Directory.Delete(pend, true); } catch { }   // bỏ gói chờ để lần sau không lặp lại lỗi; chọn lại từ USB nếu muốn thử nữa
            return Loc.T("Khôi phục không thành công, thư viện cũ của máy được giữ nguyên. Lý do: ") + FriendlyError(ex);
        }
    }

    static void Retry(Action a)
    {
        for (int i = 0; ; i++)
        {
            try { a(); return; }
            catch (IOException) when (i < 20) { Thread.Sleep(500); }
            catch (UnauthorizedAccessException) when (i < 20) { Thread.Sleep(500); }
        }
    }

    static void PruneBefore(string dataDir)
    {
        try
        {
            string b = BeforeDir(dataDir);
            if (!Directory.Exists(b)) return;
            foreach (var old in Directory.GetDirectories(b).OrderByDescending(x => Path.GetFileName(x), StringComparer.Ordinal).Skip(KeepBeforeRestore))
                try { Directory.Delete(old, true); } catch { }
        }
        catch { }
    }

    // ---------- Câu báo lỗi dễ hiểu ----------

    public static string FriendlyError(Exception ex)
    {
        var e = ex.GetBaseException();
        if (e is UnauthorizedAccessException) return Loc.T("không ghi được vào ổ này (USB bị khóa ghi hoặc không đủ quyền). Gạt khóa ghi trên USB hoặc chọn nơi khác.");
        if (e is DirectoryNotFoundException or DriveNotFoundException) return Loc.T("không thấy ổ USB, có thể đã rút ra. Cắm lại rồi thử lại.");
        if (e is InvalidDataException) return e.Message;
        if (e is IOException big && (big.HResult & 0xFFFF) == 223) return Loc.T("gói lớn hơn 4 GB nên USB định dạng FAT32 không chứa được. Dùng USB exFAT/NTFS, hoặc bỏ chọn \"Kèm file PowerPoint\".");
        if (e is IOException io && (io.HResult & 0xFFFF) is 112 or 39) return Loc.T("ổ đích đã đầy. Xóa bớt file trong USB hoặc dùng USB khác.");
        return e.Message;
    }
}
