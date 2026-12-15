namespace TrinhChieu.Services;

/// <summary>13.3: sửa trên BẢN LÀM VIỆC. PowerPoint mở bản chép trong %AppData%\TrinhChieu\work, không bao giờ giữ file gốc,
/// nên việc lưu đè file gốc không còn vướng "file đang được dùng" (OneDrive, USB, diệt virus, hai tiến trình PowerPoint...).
/// Lưu / GO: app bảo PowerPoint lưu bản làm việc, sao lưu file gốc (giữ 3 bản), rồi chép bản làm việc đè file gốc.
/// File gốc bị đổi từ nơi khác trong lúc sửa thì KHÔNG đè: bản sửa được lưu thành file mới cạnh file gốc.</summary>
public static class WorkCopy
{
    public sealed record CommitResult(bool Ok, bool Changed, string Message, string? SavedAs = null);

    sealed class Session
    {
        public string Original = "";
        public string Work = "";
        public (long, long) OrigStamp;   // dấu của file gốc lần đồng bộ gần nhất
        public (long, long) WorkStamp;   // dấu của bản làm việc lần đồng bộ gần nhất
        public FileSystemWatcher? Watcher;
        public System.Threading.Timer? Debounce;
        public bool BackedUp;            // mỗi phiên sửa chỉ sao lưu một lần ở lần tự lưu đầu tiên
    }

    /// <summary>13.3: bật/tắt việc tự chép về file gốc khi PowerPoint lưu bản làm việc (Ctrl+S). Phép thử tắt để kiểm từng bước.</summary>
    public static bool AutoCommit = true;

    /// <summary>Tự chép xong (hoặc lỗi): (file gốc, kết quả). Gọi từ luồng nền.</summary>
    public static event Action<string, CommitResult>? AutoCommitted;

    static void StartWatch(Session s)
    {
        if (!AutoCommit) return;
        try
        {
            var w = new FileSystemWatcher(Path.GetDirectoryName(s.Work)!, Path.GetFileName(s.Work))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName | NotifyFilters.CreationTime,
                EnableRaisingEvents = true
            };
            FileSystemEventHandler h = (_, _) => ScheduleAuto(s);
            w.Changed += h; w.Created += h;
            w.Renamed += (_, _) => ScheduleAuto(s);   // PowerPoint ghi file tạm rồi đổi tên
            s.Watcher = w;
        }
        catch (Exception ex) { Logger.Error("Không theo dõi được bản làm việc", ex); }
    }

    static void ScheduleAuto(Session s)
    {
        lock (Gate) { s.Debounce?.Dispose(); s.Debounce = new System.Threading.Timer(_ => RunAuto(s, 0), null, 1500, System.Threading.Timeout.Infinite); }
    }

    static void RunAuto(Session s, int attempt)
    {
        CommitResult r;
        lock (Gate)
        {
            if (!Sessions.TryGetValue(Key(s.Original), out var cur) || !ReferenceEquals(cur, s) || !File.Exists(s.Work)) return;
            if (Stamp(s.Work) == s.WorkStamp) return;   // chưa có gì mới
        }
        try
        {
            bool first;
            lock (Gate) { first = !s.BackedUp; }
            if (first) { BackupService.Backup(s.Original); lock (Gate) s.BackedUp = true; }
            r = Commit(s.Original);
        }
        catch (Exception ex) { r = new(false, false, Loc.T("Chưa tự lưu được: ") + ex.Message); }
        // PowerPoint có thể còn giữ file một lúc sau khi lưu: thử lại vài lần trước khi báo lỗi
        if (!r.Ok && r.SavedAs == null && attempt < 3)
        {
            lock (Gate) { s.Debounce?.Dispose(); s.Debounce = new System.Threading.Timer(_ => RunAuto(s, attempt + 1), null, 2000, System.Threading.Timeout.Infinite); }
            return;
        }
        if (r.Changed || !r.Ok)
        {
            try { AutoCommitted?.Invoke(s.Original, r); }
            catch (Exception ex) { Logger.Error("Báo tự lưu lỗi", ex); }
        }
    }

    static void StopWatch(Session s)
    {
        try { s.Debounce?.Dispose(); s.Watcher?.Dispose(); } catch { }
        s.Debounce = null; s.Watcher = null;
    }

    static readonly Dictionary<string, Session> Sessions = new();
    static readonly object Gate = new();

    public static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "work");

    static string Key(string path) => Path.GetFullPath(path).ToLowerInvariant();

    static (long, long) Stamp(string path)
    {
        try { var f = new FileInfo(path); return f.Exists ? (f.Length, f.LastWriteTimeUtc.Ticks) : (-1, 0); }
        catch { return (-1, 0); }
    }

    static string DirFor(string original)
    {
        string h = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(Key(original))))[..8];
        return Path.Combine(Root, h);
    }

    /// <summary>Đường dẫn bản làm việc nếu đang có phiên sửa cho file này, ngược lại null.</summary>
    public static string? WorkPathFor(string original)
    {
        lock (Gate) return Sessions.TryGetValue(Key(original), out var s) && File.Exists(s.Work) ? s.Work : null;
    }

    public static bool IsActive(string original) => WorkPathFor(original) != null;

    /// <summary>File còn đang bị chương trình nào giữ không (mở độc quyền không được).</summary>
    public static bool IsLocked(string path)
    {
        try { using var f = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None); return false; }
        catch (FileNotFoundException) { return false; }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }

    /// <summary>Người dùng đã đóng file trong PowerPoint: chép nốt chỗ đã lưu về file gốc rồi kết thúc phiên sửa.
    /// Chỉ gọi khi biết chắc file không còn mở. Ok = false và không có SavedAs thì phiên được giữ lại để không mất chỗ sửa.</summary>
    public static CommitResult Release(string original)
    {
        Session? s;
        lock (Gate) Sessions.TryGetValue(Key(original), out s);
        if (s == null) return new(true, false, "");
        try
        {
            if (File.Exists(s.Work) && Stamp(s.Work) != s.WorkStamp && !s.BackedUp)
            {
                BackupService.Backup(original);
                s.BackedUp = true;
            }
            var r = Commit(original);
            if (r.Ok || r.SavedAs != null) Discard(original);
            return r;
        }
        catch (Exception ex)
        {
            Logger.Error("Kết thúc phiên sửa lỗi: " + original, ex);
            return new(false, false, Loc.T("Chưa lưu được chỗ sửa trong PowerPoint: ") + ex.Message);
        }
    }

    /// <summary>Tạo (hoặc dùng lại) bản làm việc và trả đường dẫn để mở trong PowerPoint.
    /// Dùng lại khi bản làm việc còn chưa chép về (có thay đổi chưa lưu vào file gốc) hoặc file gốc chưa đổi.</summary>
    public static string Prepare(string original)
    {
        CleanOld();
        lock (Gate)
        {
            string key = Key(original);
            if (Sessions.TryGetValue(key, out var s) && File.Exists(s.Work))
            {
                bool origSame = Stamp(original) == s.OrigStamp;
                bool workDirty = Stamp(s.Work) != s.WorkStamp;
                if (origSame || workDirty) return s.Work;   // còn việc dở thì giữ, tránh mất chỗ đã sửa
            }
            string dir = DirFor(original);
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { /* PowerPoint còn giữ bản cũ thì thôi */ }
            Directory.CreateDirectory(dir);
            string work = Path.Combine(dir, Path.GetFileName(original));
            BackupService.CopyShared(original, work);
            File.SetLastWriteTimeUtc(work, File.GetLastWriteTimeUtc(original));
            var created = new Session { Original = original, Work = work, OrigStamp = Stamp(original), WorkStamp = Stamp(work) };
            if (Sessions.TryGetValue(key, out var old)) StopWatch(old);
            Sessions[key] = created;
            SaveManifest(created);
            StartWatch(created);
            Logger.Info($"Bản làm việc: {original} -> {work}");
            return work;
        }
    }

    /// <summary>Chép bản làm việc đè file gốc nếu bản làm việc có thay đổi. Không có phiên sửa thì không làm gì (Ok).
    /// Gọi SAU khi đã sao lưu file gốc và đã bảo PowerPoint lưu bản làm việc.</summary>
    public static CommitResult Commit(string original)
    {
        lock (Gate)
        {
            if (!Sessions.TryGetValue(Key(original), out var s)) return new(true, false, "");
            if (!File.Exists(s.Work)) { Sessions.Remove(Key(original)); return new(true, false, ""); }
            var work = Stamp(s.Work);
            if (work == s.WorkStamp) return new(true, false, "");   // chưa sửa gì kể từ lần đồng bộ trước

            if (Stamp(original) != s.OrigStamp)
            {
                // File gốc đã bị đổi từ nơi khác (đồng bộ đám mây, người khác sửa): không đè, giữ bản sửa thành file mới
                string dir = Path.GetDirectoryName(Path.GetFullPath(original))!;
                string name = $"{Path.GetFileNameWithoutExtension(original)} (bản sửa SMass {DateTime.Now:yyyyMMdd-HHmmss}){Path.GetExtension(original)}";
                string alt = Path.Combine(dir, name);
                try
                {
                    BackupService.CopyShared(s.Work, alt);
                    s.WorkStamp = work;
                    SaveManifest(s);
                    Logger.Error($"File gốc đã bị đổi trong lúc sửa, lưu bản sửa thành {alt}");
                    return new(false, false, Loc.TF("File gốc đã bị đổi ở nơi khác trong lúc bạn sửa nên SMass KHÔNG đè. Bản sửa của bạn được lưu thành: {0}", alt), alt);
                }
                catch (Exception ex)
                {
                    Logger.Error("Không lưu được bản sửa thành file mới", ex);
                    return new(false, false, Loc.T("File gốc đã bị đổi ở nơi khác và không lưu được bản sửa cạnh nó. Bản sửa vẫn còn ở: ") + s.Work);
                }
            }

            string tmp = original + ".smass-tmp";
            try
            {
                File.Copy(s.Work, tmp, true);
                File.Move(tmp, original, true);
                File.SetLastWriteTimeUtc(original, File.GetLastWriteTimeUtc(s.Work));
            }
            catch (Exception ex)
            {
                try { File.Delete(tmp); } catch { }
                Logger.Error("Chép bản làm việc đè file gốc lỗi: " + original, ex);
                string who = FileLockInfo.Describe(original);
                return new(false, false, Loc.T("Không ghi đè được file gốc.") + who + Loc.T(" Bản sửa vẫn còn nguyên, bấm Lưu lại sau khi xử lý. (") + ex.Message + ")");
            }
            s.OrigStamp = Stamp(original);
            s.WorkStamp = Stamp(s.Work);
            SaveManifest(s);
            Logger.Info($"Đã chép bản làm việc đè file gốc: {original}");
            return new(true, true, "");
        }
    }

    /// <summary>Bỏ phiên sửa (ví dụ sau khi khôi phục bản cũ đè file gốc). Bản làm việc xoá được thì xoá.</summary>
    public static void Discard(string original)
    {
        lock (Gate)
        {
            if (!Sessions.Remove(Key(original), out var gone)) return;
            StopWatch(gone);
            try { File.Delete(Path.Combine(DirFor(original), ManifestName)); } catch { }   // dù không xoá được thư mục cũng không bị coi là việc dở
            try { Directory.Delete(DirFor(original), true); } catch { /* PowerPoint còn giữ thì để lại, lần sau dọn */ }
        }
    }

    // ---- Việc dở sau khi app tắt đột ngột (13.3) ----
    const string ManifestName = "session.json";

    sealed class Manifest
    {
        public string Original { get; set; } = "";
        public long OrigLen { get; set; }
        public long OrigTicks { get; set; }
        public long WorkLen { get; set; }
        public long WorkTicks { get; set; }
    }

    /// <summary>Ghi dấu từng phiên sửa ra đĩa để lần mở app sau còn biết bản làm việc nào chưa chép về. Lỗi ghi không chặn việc sửa.</summary>
    static void SaveManifest(Session s)
    {
        try
        {
            var m = new Manifest { Original = s.Original, OrigLen = s.OrigStamp.Item1, OrigTicks = s.OrigStamp.Item2, WorkLen = s.WorkStamp.Item1, WorkTicks = s.WorkStamp.Item2 };
            string file = Path.Combine(Path.GetDirectoryName(s.Work)!, ManifestName);
            File.WriteAllText(file + ".tmp", System.Text.Json.JsonSerializer.Serialize(m));
            File.Move(file + ".tmp", file, true);
        }
        catch (Exception ex) { Logger.Error("Không ghi được dấu phiên sửa", ex); }
    }

    /// <summary>Một bản làm việc có chỗ sửa chưa chép về file gốc (app đã tắt giữa chừng).</summary>
    public sealed record Orphan(string Original, string Work, string Dir, bool OriginalChanged);

    /// <summary>Tìm các bản làm việc còn sửa dở từ lần chạy trước. Chỉ đọc, không đổi gì.</summary>
    public static List<Orphan> FindOrphans()
    {
        var list = new List<Orphan>();
        try
        {
            if (!Directory.Exists(Root)) return list;
            foreach (var d in Directory.GetDirectories(Root))
            {
                try
                {
                    string mf = Path.Combine(d, ManifestName);
                    if (!File.Exists(mf)) continue;
                    var m = System.Text.Json.JsonSerializer.Deserialize<Manifest>(File.ReadAllText(mf));
                    if (m == null || m.Original.Length == 0) continue;
                    lock (Gate) if (Sessions.ContainsKey(Key(m.Original))) continue;   // đang sửa trong lần chạy này
                    string work = Path.Combine(d, Path.GetFileName(m.Original));
                    if (!File.Exists(work) || !File.Exists(m.Original)) continue;
                    if (Stamp(work) == (m.WorkLen, m.WorkTicks)) continue;             // chưa sửa gì kể từ lần chép về cuối cùng
                    list.Add(new Orphan(m.Original, work, d, Stamp(m.Original) != (m.OrigLen, m.OrigTicks)));
                }
                catch (Exception ex) { Logger.Error("Không đọc được dấu phiên sửa: " + d, ex); }
            }
        }
        catch (Exception ex) { Logger.Error("Tìm bản làm việc còn dở lỗi", ex); }
        return list;
    }

    /// <summary>Khôi phục chỗ sửa dở. File gốc chưa bị đổi thì sao lưu rồi chép đè (giữ 3 bản cũ); đã bị đổi thì lưu thành file mới cạnh file gốc, không đè.</summary>
    public static CommitResult Recover(Orphan o)
    {
        try
        {
            if (o.OriginalChanged)
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(o.Original))!;
                string alt = Path.Combine(dir, $"{Path.GetFileNameWithoutExtension(o.Original)} (bản sửa SMass {DateTime.Now:yyyyMMdd-HHmmss}){Path.GetExtension(o.Original)}");
                BackupService.CopyShared(o.Work, alt);
                try { Directory.Delete(o.Dir, true); } catch { }
                return new(true, false, Loc.T("File gốc đã bị đổi ở nơi khác nên SMass không đè. Bản sửa của bạn được lưu thành: ") + alt, alt);
            }
            BackupService.Backup(o.Original);
            string tmp = o.Original + ".smass-tmp";
            try
            {
                File.Copy(o.Work, tmp, true);
                File.Move(tmp, o.Original, true);
                File.SetLastWriteTimeUtc(o.Original, File.GetLastWriteTimeUtc(o.Work));
            }
            catch { try { File.Delete(tmp); } catch { } throw; }
            try { Directory.Delete(o.Dir, true); } catch { }
            Logger.Info("Đã khôi phục bản sửa dở đè file gốc: " + o.Original);
            return new(true, true, Loc.T("Đã khôi phục chỗ sửa dở vào file gốc, bản cũ được giữ lại (tối đa 3 bản)"));
        }
        catch (Exception ex)
        {
            Logger.Error("Khôi phục bản sửa dở lỗi: " + o.Original, ex);
            return new(false, false, Loc.T("Chưa khôi phục được (bản sửa vẫn còn nguyên ở ") + o.Work + "). " + FileLockInfo.Describe(o.Original) + " " + ex.Message);
        }
    }

    /// <summary>Bỏ chỗ sửa dở.</summary>
    public static void DiscardOrphan(Orphan o)
    {
        try { Directory.Delete(o.Dir, true); }
        catch (Exception ex)
        {
            Logger.Error("Không xoá được bản làm việc dở: " + o.Dir, ex);
            try { File.Delete(Path.Combine(o.Dir, ManifestName)); } catch { }   // ít nhất để app không hỏi lại
        }
    }

    /// <summary>Dọn thư mục bản làm việc quá 14 ngày không đụng tới.</summary>
    static void CleanOld()
    {
        try
        {
            if (!Directory.Exists(Root)) return;
            foreach (var d in Directory.GetDirectories(Root))
            {
                bool inUse;
                lock (Gate) inUse = Sessions.Values.Any(x => x.Work.StartsWith(d, StringComparison.OrdinalIgnoreCase));
                if (!inUse && (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(d)).TotalDays > 14)
                    try { Directory.Delete(d, true); } catch { }
            }
        }
        catch { /* dọn dẹp lỗi cũng không sao */ }
    }

    public static void SelfTest(Action<string, bool> check)
    {
        string dir = Path.Combine(Path.GetTempPath(), "SMass", "wctest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string orig = Path.Combine(dir, "bai.pptx");
        bool oldAuto = AutoCommit;
        AutoCommit = false;   // các bước đầu kiểm từng lệnh bằng tay
        try
        {
            File.WriteAllText(orig, "ban dau");
            string w = Prepare(orig);
            check("bản làm việc: tạo bản chép cùng tên file, không phải file gốc", w != orig && Path.GetFileName(w) == "bai.pptx" && File.ReadAllText(w) == "ban dau");
            check("bản làm việc: chưa sửa thì Commit không làm gì", Commit(orig) is { Ok: true, Changed: false });
            File.WriteAllText(w, "da sua");
            File.SetLastWriteTimeUtc(w, DateTime.UtcNow.AddSeconds(5));
            check("bản làm việc: đã sửa thì chép đè file gốc", Commit(orig) is { Ok: true, Changed: true } && File.ReadAllText(orig) == "da sua");
            check("bản làm việc: không để lại file tạm", !File.Exists(orig + ".smass-tmp"));
            check("bản làm việc: sửa lần hai vẫn chép được", Prepare(orig) == w);
            File.WriteAllText(w, "sua lan hai");
            File.SetLastWriteTimeUtc(w, DateTime.UtcNow.AddSeconds(10));
            File.WriteAllText(orig, "nguoi khac sua");
            File.SetLastWriteTimeUtc(orig, DateTime.UtcNow.AddSeconds(20));
            var c = Commit(orig);
            check("bản làm việc: file gốc bị đổi ở nơi khác thì không đè, lưu thành file mới",
                !c.Ok && c.SavedAs != null && File.Exists(c.SavedAs) && File.ReadAllText(c.SavedAs) == "sua lan hai" && File.ReadAllText(orig) == "nguoi khac sua");
            Discard(orig);
            check("bản làm việc: Discard bỏ phiên sửa", !IsActive(orig));

            // app tắt giữa chừng: dấu phiên sửa còn trên đĩa, phiên trong bộ nhớ mất
            File.WriteAllText(orig, "goc 2");
            string w2 = Prepare(orig);
            File.WriteAllText(w2, "sua do");
            File.SetLastWriteTimeUtc(w2, DateTime.UtcNow.AddSeconds(30));
            lock (Gate) Sessions.Remove(Key(orig));   // giả lập khởi động lại
            var orph = FindOrphans().FirstOrDefault(x => string.Equals(x.Original, orig, StringComparison.OrdinalIgnoreCase));
            check("việc dở: tìm thấy bản làm việc chưa chép về sau khi khởi động lại", orph != null && !orph.OriginalChanged);
            if (orph != null)
            {
                var rec = Recover(orph);
                check("việc dở: khôi phục thì file gốc có chỗ sửa dở", rec is { Ok: true, Changed: true } && File.ReadAllText(orig) == "sua do");
                check("việc dở: khôi phục xong thì không bị hỏi lại", !FindOrphans().Any(x => string.Equals(x.Original, orig, StringComparison.OrdinalIgnoreCase)));
            }

            // tự chép về khi PowerPoint lưu bản làm việc
            AutoCommit = true;
            File.WriteAllText(orig, "goc 3");
            string w4 = Prepare(orig);
            string? seen = null;
            using var gotIt = new ManualResetEventSlim();
            Action<string, CommitResult> hook = (o, res) => { if (string.Equals(o, orig, StringComparison.OrdinalIgnoreCase) && res.Changed) { seen = o; gotIt.Set(); } };
            AutoCommitted += hook;
            File.WriteAllText(w4, "ctrl s");
            File.SetLastWriteTimeUtc(w4, DateTime.UtcNow.AddSeconds(90));
            bool fired = gotIt.Wait(8000);
            AutoCommitted -= hook;
            check("tự lưu: bấm Ctrl+S thì file gốc tự được cập nhật", fired && seen != null && File.ReadAllText(orig) == "ctrl s");
            Discard(orig);
            AutoCommit = false;

            // đóng file trong PowerPoint: phiên sửa phải kết thúc, không chặn việc sửa trong app
            File.WriteAllText(orig, "goc 4");
            string w5 = Prepare(orig);
            File.WriteAllText(w5, "sua roi dong");
            File.SetLastWriteTimeUtc(w5, DateTime.UtcNow.AddSeconds(120));
            var rel = Release(orig);
            check("đóng PowerPoint: chép chỗ đã lưu về file gốc và kết thúc phiên sửa", rel is { Ok: true, Changed: true } && !IsActive(orig) && File.ReadAllText(orig) == "sua roi dong");

            // lần thứ hai: bỏ đi
            string w3 = Prepare(orig);
            File.WriteAllText(w3, "sua do 2");
            File.SetLastWriteTimeUtc(w3, DateTime.UtcNow.AddSeconds(60));
            lock (Gate) Sessions.Remove(Key(orig));
            orph = FindOrphans().FirstOrDefault(x => string.Equals(x.Original, orig, StringComparison.OrdinalIgnoreCase));
            if (orph != null)
            {
                DiscardOrphan(orph);
                check("việc dở: bỏ đi thì không bị hỏi lại", !FindOrphans().Any(x => string.Equals(x.Original, orig, StringComparison.OrdinalIgnoreCase)));
            }
        }
        finally { AutoCommit = oldAuto; try { Directory.Delete(dir, true); } catch { } try { Discard(orig); } catch { } }
    }
}
