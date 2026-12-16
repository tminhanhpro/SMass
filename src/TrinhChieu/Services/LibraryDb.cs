using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using TrinhChieu.Models;

namespace TrinhChieu.Services;

/// <summary>Kết quả nhập hàng loạt. Added: số bài mới; Duplicate: file đã có sẵn trong thư viện (cùng đường dẫn) nên bỏ qua; ContentDuplicates: file vẫn được nhập nhưng nội dung giống hệt một file khác trong thư viện; Failed: số file lỗi.</summary>
public sealed record ImportReport(int Found, int Added, int Duplicate, int ContentDuplicates, int Failed, string[] AddedTitles, string[] AddedPaths, string[] FailedPaths);

/// <summary>Một file nằm trong nhóm file trùng nội dung (3.4).</summary>
public sealed record DupFile(long FileId, long SongId, string Title, string Path, long Size);

/// <summary>3.5: một kết quả tìm. InTitle = khớp ở tên bài (không thì khớp ở lời). Snippet = một dòng lời để hiện dưới tên bài.</summary>
public sealed record SearchHit(SongRow Song, int Score, bool InTitle, string Snippet);

/// <summary>3.5: kết quả đọc lời. Done = số file đã xử lý; Lyrics = file có lời; OldPpt = file .ppt cũ chưa đọc được; Failed = file hỏng; Gone = file không còn trên máy.</summary>
public sealed record IndexReport(int Done, int Lyrics, int OldPpt, int Failed, int Gone);

public sealed record SongFile(long Id, long SongId, string Path, long Size, DateTime? Modified, string? Hash = null);

/// <summary>Một bài trong thư viện: tên, ⭐, các mùa, các phần lễ, các ngày đã hát, các file.</summary>
public sealed record SongRow(long Id, string Title, bool Favorite, string[] Seasons, string[] Parts, DateOnly[] SungDates, SongFile[] Files)
{
    public DateOnly? LastSung => SungDates.Length == 0 ? null : SungDates.Max();
}

/// <summary>Bước 3.1: cơ sở dữ liệu thư viện bằng SQLite (file library.db trong %AppData%\TrinhChieu).
/// Bảng: songs (bài, ⭐), files (file pptx của bài), song_seasons (nhiều mùa), song_parts (nhiều phần lễ), sung_dates (ngày đã hát).
/// Mọi hàm là đồng bộ; khi gọi từ giao diện thì bọc trong Task.Run. Xoá bài thì file, mùa, phần lễ, ngày hát của bài tự xoá theo.</summary>
public sealed class LibraryDb
{
    const int SchemaVersion = 4;
    /// <summary>Phiên bản cấu trúc cơ sở dữ liệu của bản app này (gói sao lưu từ bản mới hơn sẽ bị từ chối khi khôi phục).</summary>
    public const int CurrentSchema = SchemaVersion;
    readonly string _connStr;
    public string FilePath { get; }

    static LibraryDb? _instance;
    static readonly object Gate = new();

    /// <summary>Thư viện thật của người dùng.</summary>
    public static LibraryDb Instance
    {
        get
        {
            lock (Gate)
                return _instance ??= new LibraryDb(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "library.db"));
        }
    }

    public LibraryDb(string filePath)
    {
        FilePath = filePath;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
        _connStr = new SqliteConnectionStringBuilder { DataSource = filePath, ForeignKeys = true, Pooling = true }.ToString();
        Migrate();
    }

    SqliteConnection Open()
    {
        var c = new SqliteConnection(_connStr);
        c.Open();
        return c;
    }

    /// <summary>7.5: file được thay nội dung thì ghi lại dấu mới.</summary>
    public void SetHash(string path, string hash)
    {
        using var c = Open();
        Cmd(c, "UPDATE files SET hash=$h WHERE path=$p", null, ("$h", hash), ("$p", path)).ExecuteNonQuery();
    }

    /// <summary>4.7: mọi file trong thư viện, để so trùng khi mở gói lễ.</summary>
    public List<(long SongId, string Path, string? Hash)> FileList()
    {
        var l = new List<(long, string, string?)>();
        using var c = Open();
        using var r = Cmd(c, "SELECT song_id, path, hash FROM files").ExecuteReader();
        while (r.Read()) l.Add((r.GetInt64(0), r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2)));
        return l;
    }

    /// <summary>SHA-256 của nội dung file (chữ thường). Đọc không được thì trả null: file đó chỉ không được so trùng nội dung.</summary>
    public static string? HashOf(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
        }
        catch { return null; }
    }

    static SqliteCommand Cmd(SqliteConnection c, string sql, SqliteTransaction? tx = null, params (string, object?)[] args)
    {
        var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        if (tx != null) cmd.Transaction = tx;
        foreach (var (k, v) in args) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        return cmd;
    }

    void Migrate()
    {
        using var c = Open();
        long ver = Convert.ToInt64(Cmd(c, "PRAGMA user_version").ExecuteScalar());
        if (ver >= SchemaVersion) return;
        using var tx = c.BeginTransaction();
        if (ver < 1)
        {
            foreach (var sql in new[]
            {
                @"CREATE TABLE songs(
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    title TEXT NOT NULL,
                    title_plain TEXT NOT NULL,
                    favorite INTEGER NOT NULL DEFAULT 0,
                    created TEXT NOT NULL)",
                "CREATE INDEX ix_songs_plain ON songs(title_plain)",
                @"CREATE TABLE files(
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    song_id INTEGER NOT NULL REFERENCES songs(id) ON DELETE CASCADE,
                    path TEXT NOT NULL UNIQUE COLLATE NOCASE,
                    size INTEGER NOT NULL DEFAULT 0,
                    modified TEXT)",
                "CREATE INDEX ix_files_song ON files(song_id)",
                @"CREATE TABLE song_seasons(
                    song_id INTEGER NOT NULL REFERENCES songs(id) ON DELETE CASCADE,
                    season TEXT NOT NULL,
                    PRIMARY KEY(song_id, season))",
                @"CREATE TABLE song_parts(
                    song_id INTEGER NOT NULL REFERENCES songs(id) ON DELETE CASCADE,
                    part TEXT NOT NULL,
                    PRIMARY KEY(song_id, part))",
                @"CREATE TABLE sung_dates(
                    song_id INTEGER NOT NULL REFERENCES songs(id) ON DELETE CASCADE,
                    day TEXT NOT NULL,
                    PRIMARY KEY(song_id, day))",
            })
                Cmd(c, sql, tx).ExecuteNonQuery();
        }
        if (ver < 2)
        {
            // 3.4: dấu vân tay nội dung file (SHA-256) để báo file trùng dù khác tên, khác thư mục
            Cmd(c, "ALTER TABLE files ADD COLUMN hash TEXT", tx).ExecuteNonQuery();
            Cmd(c, "CREATE INDEX ix_files_hash ON files(hash)", tx).ExecuteNonQuery();
        }
        if (ver < 3)
        {
            // 3.5: lời bài hát đọc từ file pptx để tìm theo lời (body = chữ gốc để hiện, plain = không dấu để tìm)
            Cmd(c, @"CREATE TABLE file_text(
                    file_id INTEGER PRIMARY KEY REFERENCES files(id) ON DELETE CASCADE,
                    status TEXT NOT NULL,
                    stamp TEXT,
                    body TEXT NOT NULL,
                    plain TEXT NOT NULL)", tx).ExecuteNonQuery();
        }
        if (ver < 4)
        {
            // 13.6h: bài đọc tải về từ một nguồn (IReadingSource). Bài người dùng nhập tay nằm riêng ở orders\bai-doc nên không bao giờ bị đè.
            Cmd(c, @"CREATE TABLE readings(
                    day TEXT NOT NULL,
                    part TEXT NOT NULL,
                    ref TEXT NOT NULL,
                    body TEXT NOT NULL,
                    source TEXT NOT NULL,
                    fetched TEXT NOT NULL,
                    PRIMARY KEY(day, part))", tx).ExecuteNonQuery();
        }
        Cmd(c, $"PRAGMA user_version = {SchemaVersion}", tx).ExecuteNonQuery();
        tx.Commit();
    }

    // ---------- 13.6h: bài đọc tải về ----------

    /// <summary>Thay toàn bộ bài đọc tải về của một ngày bằng <paramref name="parts"/> (một giao dịch: lỗi giữa chừng thì ngày đó giữ bản cũ).
    /// Chỉ nhận đúng 5 phần chuẩn; phần có cả tham chiếu lẫn chữ đều trống thì bỏ. Danh sách rỗng thì xoá bản tải về của ngày đó.</summary>
    public void SaveFetchedDay(DateOnly day, IReadOnlyList<Reading> parts, string source, DateTime fetchedUtc)
    {
        if (string.IsNullOrWhiteSpace(source)) throw new ArgumentException(Loc.T("Thiếu tên nguồn bài đọc."));
        foreach (var r in parts)
            if (!ReadingStore.Parts.Contains(r.Part)) throw new ArgumentException(Loc.T("Phần bài đọc không hợp lệ: ") + r.Part);
        string d = day.ToString("yyyy-MM-dd");
        using var c = Open();
        using var tx = c.BeginTransaction();
        Cmd(c, "DELETE FROM readings WHERE day=$d", tx, ("$d", d)).ExecuteNonQuery();
        foreach (var r in parts.GroupBy(x => x.Part).Select(g => g.Last()))
        {
            string rf = (r.Ref ?? "").Trim(), tx2 = (r.Text ?? "").Trim();
            if (rf.Length == 0 && tx2.Length == 0) continue;
            Cmd(c, "INSERT INTO readings(day, part, ref, body, source, fetched) VALUES($d,$p,$r,$b,$s,$f)", tx,
                ("$d", d), ("$p", r.Part), ("$r", rf), ("$b", tx2), ("$s", source.Trim()), ("$f", fetchedUtc.ToUniversalTime().ToString("o"))).ExecuteNonQuery();
        }
        tx.Commit();
    }

    /// <summary>Bài đọc tải về của một ngày, theo thứ tự cố định các phần; mỗi dòng mang tên nguồn.</summary>
    public IReadOnlyList<Reading> GetFetchedDay(DateOnly day)
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT part, ref, body, source FROM readings WHERE day=$d", null, ("$d", day.ToString("yyyy-MM-dd")));
        using var rd = cmd.ExecuteReader();
        var list = new List<Reading>();
        while (rd.Read()) list.Add(new Reading(day.ToString("yyyy-MM-dd"), rd.GetString(0), rd.GetString(1), rd.GetString(2), rd.GetString(3)));
        return list.OrderBy(r => Array.IndexOf(ReadingStore.Parts, r.Part)).ToList();
    }

    /// <summary>Giờ (UTC) tải gần nhất của một ngày; null nếu ngày đó chưa tải (để lần tải nền sau không tải lại trong cùng một ngày).</summary>
    public DateTime? FetchedStamp(DateOnly day)
    {
        using var c = Open();
        var v = Cmd(c, "SELECT MAX(fetched) FROM readings WHERE day=$d", null, ("$d", day.ToString("yyyy-MM-dd"))).ExecuteScalar();
        return v is string s && DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t : null;
    }

    /// <summary>Các ngày đã có bài đọc tải về (từ ngày <paramref name="since"/> trở đi nếu có).</summary>
    public IReadOnlyList<DateOnly> FetchedDays(DateOnly? since = null)
    {
        using var c = Open();
        using var cmd = since is { } f
            ? Cmd(c, "SELECT DISTINCT day FROM readings WHERE day>=$f ORDER BY day", null, ("$f", f.ToString("yyyy-MM-dd")))
            : Cmd(c, "SELECT DISTINCT day FROM readings ORDER BY day");
        using var rd = cmd.ExecuteReader();
        var list = new List<DateOnly>();
        while (rd.Read()) if (DateOnly.TryParse(rd.GetString(0), out var d)) list.Add(d);
        return list;
    }

    /// <summary>Xoá bài đọc tải về của các ngày trước <paramref name="before"/> (dọn bớt; không đụng bài nhập tay). Trả số dòng đã xoá.</summary>
    public int PruneFetchedBefore(DateOnly before)
    {
        using var c = Open();
        return Cmd(c, "DELETE FROM readings WHERE day<$b", null, ("$b", before.ToString("yyyy-MM-dd"))).ExecuteNonQuery();
    }

    // ---------- 3.9: sao lưu ----------

    /// <summary>Chép nguyên vẹn cơ sở dữ liệu sang file khác bằng VACUUM INTO: bản chép luôn nhất quán dù app đang ghi, gọn, không kèm file -wal. File đích cũ (nếu có) bị xoá.</summary>
    public void SnapshotTo(string dest)
    {
        if (File.Exists(dest)) File.Delete(dest);
        using var c = Open();
        Cmd(c, "VACUUM INTO '" + dest.Replace("'", "''") + "'").ExecuteNonQuery();
    }

    /// <summary>Mở một file cơ sở dữ liệu ở chế độ chỉ đọc (không tạo, không nâng cấp), chạy PRAGMA integrity_check, đọc phiên bản cấu trúc và số bài. Không bao giờ ném lỗi.</summary>
    public static DbCheck CheckFile(string path)
    {
        try
        {
            var cs = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
            using var c = new SqliteConnection(cs);
            c.Open();
            string res = Convert.ToString(Cmd(c, "PRAGMA integrity_check").ExecuteScalar()) ?? "";
            int ver = Convert.ToInt32(Cmd(c, "PRAGMA user_version").ExecuteScalar());
            int songs = ver >= 1 ? Convert.ToInt32(Cmd(c, "SELECT COUNT(*) FROM songs").ExecuteScalar()) : 0;
            return new DbCheck(res == "ok" && ver >= 1, ver, songs, res == "ok" ? (ver >= 1 ? "" : Loc.T("file rỗng hoặc không phải thư viện SMass")) : res);
        }
        catch (Exception ex) { return new DbCheck(false, 0, 0, ex.Message); }
    }

    /// <summary>3.9b: đổi đường dẫn file (cũ -> mới) trong một file cơ sở dữ liệu đang chờ khôi phục.</summary>
    public static void RemapPaths(string dbFile, IReadOnlyDictionary<string, string> map)
    {
        var cs = new SqliteConnectionStringBuilder { DataSource = dbFile, Pooling = false }.ToString();
        using var c = new SqliteConnection(cs);
        c.Open();
        using var tx = c.BeginTransaction();
        foreach (var (from, to) in map)
            Cmd(c, "UPDATE files SET path=$n WHERE path=$o", tx, ("$n", Path.GetFullPath(to)), ("$o", from)).ExecuteNonQuery();
        tx.Commit();
    }

    // ---------- Ghi ----------

    /// <summary>Thêm bài mới, trả về mã bài. Tên bài không được để trống.</summary>
    public long AddSong(string title, bool favorite = false)
    {
        title = (title ?? "").Trim();
        if (title.Length == 0) throw new ArgumentException(Loc.T("Tên bài không được để trống"));
        using var c = Open();
        return Convert.ToInt64(Cmd(c,
            "INSERT INTO songs(title, title_plain, favorite, created) VALUES($t, $p, $f, $c); SELECT last_insert_rowid()", null,
            ("$t", title), ("$p", TextUtil.Plain(title)), ("$f", favorite ? 1 : 0), ("$c", DateTime.UtcNow.ToString("o"))).ExecuteScalar());
    }

    public void Rename(long songId, string title)
    {
        title = (title ?? "").Trim();
        if (title.Length == 0) throw new ArgumentException(Loc.T("Tên bài không được để trống"));
        using var c = Open();
        Cmd(c, "UPDATE songs SET title=$t, title_plain=$p WHERE id=$id", null, ("$t", title), ("$p", TextUtil.Plain(title)), ("$id", songId)).ExecuteNonQuery();
    }

    public void SetFavorite(long songId, bool fav)
    {
        using var c = Open();
        Cmd(c, "UPDATE songs SET favorite=$f WHERE id=$id", null, ("$f", fav ? 1 : 0), ("$id", songId)).ExecuteNonQuery();
    }

    /// <summary>Xoá bài; file, mùa, phần lễ, ngày hát của bài xoá theo. Không đụng file pptx trên đĩa.</summary>
    public void DeleteSong(long songId)
    {
        using var c = Open();
        Cmd(c, "DELETE FROM songs WHERE id=$id", null, ("$id", songId)).ExecuteNonQuery();
    }

    /// <summary>Xoá nhiều bài trong một lần ghi (nhanh, và hoặc xoá hết hoặc không xoá gì nếu lỗi giữa chừng). Trả về số bài đã xoá.</summary>
    public int DeleteSongs(IEnumerable<long> songIds)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        int n = 0;
        foreach (var id in songIds)
            n += Cmd(c, "DELETE FROM songs WHERE id=$id", tx, ("$id", id)).ExecuteNonQuery();
        tx.Commit();
        return n;
    }

    /// <summary>Gắn file vào bài. Đường dẫn trùng một file đã có (không phân biệt hoa thường) thì báo lỗi InvalidOperationException; dùng FindSongByPath trước để hỏi người dùng (3.4).</summary>
    public long AddFile(long songId, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException(Loc.T("Đường dẫn file trống"));
        string full = Path.GetFullPath(path);
        long size = 0; string? mod = null;
        try { var fi = new FileInfo(full); if (fi.Exists) { size = fi.Length; mod = fi.LastWriteTimeUtc.ToString("o"); } } catch { /* file không đọc được thông tin thì bỏ qua */ }
        using var c = Open();
        try
        {
            return Convert.ToInt64(Cmd(c,
                "INSERT INTO files(song_id, path, size, modified, hash) VALUES($s, $p, $z, $m, $h); SELECT last_insert_rowid()", null,
                ("$s", songId), ("$p", full), ("$z", size), ("$m", mod), ("$h", HashOf(full))).ExecuteScalar());
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)   // SQLITE_CONSTRAINT: trùng đường dẫn hoặc bài không tồn tại
        {
            throw new InvalidOperationException(Loc.T("File này đã có trong thư viện hoặc bài không tồn tại: ") + full, ex);
        }
    }

    public void RemoveFile(long fileId)
    {
        using var c = Open();
        Cmd(c, "DELETE FROM files WHERE id=$id", null, ("$id", fileId)).ExecuteNonQuery();
    }

    /// <summary>Đặt lại toàn bộ các mùa của bài (nhiều mùa). Chỉ nhận mùa trong danh sách chuẩn.</summary>
    public void SetSeasons(long songId, IEnumerable<string> seasons) => SetSet("song_seasons", "season", songId, seasons, SampleData.Seasons, "mùa");

    /// <summary>Đặt lại toàn bộ các phần lễ của bài. Chỉ nhận phần lễ trong danh sách chuẩn.</summary>
    public void SetParts(long songId, IEnumerable<string> parts) => SetSet("song_parts", "part", songId, parts, SampleData.Parts, "phần lễ");

    static List<string> Clean(IEnumerable<string> values, string[] allowed, string what)
    {
        var list = values.Select(v => v.Trim()).Where(v => v.Length > 0).Distinct().ToList();
        foreach (var v in list)
            if (!allowed.Contains(v)) throw new ArgumentException(Loc.TF("Không có {0} \"{1}\" trong danh sách", Loc.T(what), v));
        return list;
    }

    static void Replace(SqliteConnection c, SqliteTransaction tx, string table, string col, long songId, List<string> list)
    {
        Cmd(c, $"DELETE FROM {table} WHERE song_id=$id", tx, ("$id", songId)).ExecuteNonQuery();
        foreach (var v in list)
            Cmd(c, $"INSERT INTO {table}(song_id, {col}) VALUES($id, $v)", tx, ("$id", songId), ("$v", v)).ExecuteNonQuery();
    }

    void SetSet(string table, string col, long songId, IEnumerable<string> values, string[] allowed, string what)
    {
        var list = Clean(values, allowed, what);
        using var c = Open();
        using var tx = c.BeginTransaction();
        Replace(c, tx, table, col, songId, list);
        tx.Commit();
    }

    /// <summary>3.3: gán mùa và phần lễ cho nhiều bài cùng lúc (một giao dịch: hoặc đủ hết hoặc không đổi gì). Bài không còn tồn tại thì bỏ qua.</summary>
    public int ApplyTags(IReadOnlyList<(long Id, string[] Seasons, string[] Parts)> items)
    {
        var cleaned = items.Select(i => (i.Id, Se: Clean(i.Seasons, SampleData.Seasons, "mùa"), Pa: Clean(i.Parts, SampleData.Parts, "phần lễ"))).ToList();
        int n = 0;
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var (id, se, pa) in cleaned)
        {
            var ex = Cmd(c, "SELECT 1 FROM songs WHERE id=$id", tx, ("$id", id)).ExecuteScalar();
            if (ex == null || ex == DBNull.Value) continue;
            Replace(c, tx, "song_seasons", "season", id, se);
            Replace(c, tx, "song_parts", "part", id, pa);
            n++;
        }
        tx.Commit();
        return n;
    }

    /// <summary>Ghi nhận bài đã hát vào ngày này (ghi hai lần cùng ngày vẫn chỉ một dòng).</summary>
    public void AddSungDate(long songId, DateOnly day)
    {
        using var c = Open();
        Cmd(c, "INSERT OR IGNORE INTO sung_dates(song_id, day) VALUES($id, $d)", null, ("$id", songId), ("$d", day.ToString("yyyy-MM-dd"))).ExecuteNonQuery();
    }

    public void RemoveSungDate(long songId, DateOnly day)
    {
        using var c = Open();
        Cmd(c, "DELETE FROM sung_dates WHERE song_id=$id AND day=$d", null, ("$id", songId), ("$d", day.ToString("yyyy-MM-dd"))).ExecuteNonQuery();
    }

    /// <summary>3.2: nhập nhiều file cùng lúc, mỗi file thành một bài mới (tên bài lấy từ tên file). File đã có trong thư viện (cùng đường dẫn) thì bỏ qua.
    /// Làm trong một giao dịch nên nhanh và không dở dang; lỗi ở một file không làm hỏng các file khác. progress nhận số file đã xử lý.</summary>
    public ImportReport ImportFiles(IReadOnlyList<string> paths, IProgress<int>? progress = null)
    {
        int added = 0, dup = 0, same = 0;
        var titles = new List<string>();
        var addedPaths = new List<string>();
        var failed = new List<string>();
        using var c = Open();
        using var tx = c.BeginTransaction();
        for (int i = 0; i < paths.Count; i++)
        {
            string path = paths[i];
            try
            {
                string full = Path.GetFullPath(path);
                var exists = Cmd(c, "SELECT 1 FROM files WHERE path=$p", tx, ("$p", full)).ExecuteScalar();
                if (exists != null && exists != DBNull.Value) { dup++; continue; }
                long size = 0; string? mod = null;
                try { var fi = new FileInfo(full); if (fi.Exists) { size = fi.Length; mod = fi.LastWriteTimeUtc.ToString("o"); } } catch { /* không đọc được thông tin file thì để 0 */ }
                string? hash = HashOf(full);
                if (hash != null)
                {
                    var same1 = Cmd(c, "SELECT 1 FROM files WHERE hash=$h LIMIT 1", tx, ("$h", hash)).ExecuteScalar();
                    if (same1 != null && same1 != DBNull.Value) same++;   // vẫn nhập, chỉ báo là nội dung trùng
                }
                string title = TextUtil.TitleFromFileName(full);
                long id = Convert.ToInt64(Cmd(c,
                    "INSERT INTO songs(title, title_plain, favorite, created) VALUES($t, $p, 0, $c); SELECT last_insert_rowid()", tx,
                    ("$t", title), ("$p", TextUtil.Plain(title)), ("$c", DateTime.UtcNow.ToString("o"))).ExecuteScalar());
                Cmd(c, "INSERT INTO files(song_id, path, size, modified, hash) VALUES($s, $p, $z, $m, $h)", tx,
                    ("$s", id), ("$p", full), ("$z", size), ("$m", mod), ("$h", hash)).ExecuteNonQuery();
                added++;
                titles.Add(title);
                addedPaths.Add(full);
            }
            catch (Exception ex)
            {
                Logger.Error("Nhập file lỗi: " + path, ex);
                failed.Add(path);
            }
            if ((i + 1) % 25 == 0) progress?.Report(i + 1);
        }
        tx.Commit();
        progress?.Report(paths.Count);
        return new ImportReport(paths.Count, added, dup, same, failed.Count, titles.ToArray(), addedPaths.ToArray(), failed.ToArray());
    }

    // ---------- Đọc ----------

    public int Count()
    {
        using var c = Open();
        return Convert.ToInt32(Cmd(c, "SELECT COUNT(*) FROM songs").ExecuteScalar());
    }

    /// <summary>Mã bài đang giữ file có đường dẫn này, hoặc null (để báo trùng ở 3.4).</summary>
    public long? FindSongByPath(string path)
    {
        using var c = Open();
        var o = Cmd(c, "SELECT song_id FROM files WHERE path=$p", null, ("$p", Path.GetFullPath(path))).ExecuteScalar();
        return o == null || o == DBNull.Value ? null : Convert.ToInt64(o);
    }

    public SongRow? Get(long songId) => Load("WHERE s.id=$id", ("$id", songId)).FirstOrDefault();

    /// <summary>Toàn bộ bài, sắp theo tên không dấu.</summary>
    public IReadOnlyList<SongRow> List() => Load("");

    IReadOnlyList<SongRow> Load(string where, params (string, object?)[] args)
    {
        using var c = Open();
        var songs = new List<(long Id, string Title, bool Fav)>();
        using (var r = Cmd(c, $"SELECT s.id, s.title, s.favorite FROM songs s {where} ORDER BY s.title_plain, s.id", null, args).ExecuteReader())
            while (r.Read()) songs.Add((r.GetInt64(0), r.GetString(1), r.GetInt64(2) != 0));
        if (songs.Count == 0) return Array.Empty<SongRow>();

        string inSongs = where.Length == 0 ? "" : $"WHERE song_id IN (SELECT s.id FROM songs s {where})";
        var seasons = Group(c, $"SELECT song_id, season FROM song_seasons {inSongs}", args);
        var parts = Group(c, $"SELECT song_id, part FROM song_parts {inSongs}", args);
        var days = Group(c, $"SELECT song_id, day FROM sung_dates {inSongs}", args);
        var files = new Dictionary<long, List<SongFile>>();
        using (var r = Cmd(c, $"SELECT id, song_id, path, size, modified, hash FROM files {inSongs} ORDER BY id", null, args).ExecuteReader())
            while (r.Read())
            {
                long sid = r.GetInt64(1);
                DateTime? m = r.IsDBNull(4) ? null : DateTime.Parse(r.GetString(4), null, System.Globalization.DateTimeStyles.RoundtripKind);
                if (!files.TryGetValue(sid, out var l)) files[sid] = l = new();
                l.Add(new SongFile(r.GetInt64(0), sid, r.GetString(2), r.GetInt64(3), m, r.IsDBNull(5) ? null : r.GetString(5)));
            }

        return songs.Select(s => new SongRow(
            s.Id, s.Title, s.Fav,
            seasons.TryGetValue(s.Id, out var se) ? se.OrderBy(x => Array.IndexOf(SampleData.Seasons, x)).ToArray() : Array.Empty<string>(),
            parts.TryGetValue(s.Id, out var pa) ? pa.OrderBy(x => Array.IndexOf(SampleData.Parts, x)).ToArray() : Array.Empty<string>(),
            days.TryGetValue(s.Id, out var dd) ? dd.Select(x => DateOnly.ParseExact(x, "yyyy-MM-dd")).OrderBy(x => x).ToArray() : Array.Empty<DateOnly>(),
            files.TryGetValue(s.Id, out var fl) ? fl.ToArray() : Array.Empty<SongFile>())).ToList();
    }

    static Dictionary<long, List<string>> Group(SqliteConnection c, string sql, (string, object?)[] args)
    {
        var d = new Dictionary<long, List<string>>();
        using var r = Cmd(c, sql, null, args).ExecuteReader();
        while (r.Read())
        {
            long id = r.GetInt64(0);
            if (!d.TryGetValue(id, out var l)) d[id] = l = new();
            l.Add(r.GetString(1));
        }
        return d;
    }

    /// <summary>3.4: các nhóm file có nội dung giống hệt nhau (khác tên hoặc khác thư mục), mỗi nhóm từ 2 file trở lên.</summary>
    public IReadOnlyList<IReadOnlyList<DupFile>> FindDuplicateGroups()
    {
        using var c = Open();
        var groups = new Dictionary<string, List<DupFile>>();
        using var r = Cmd(c, @"SELECT f.hash, f.id, f.song_id, s.title, f.path, f.size
                               FROM files f JOIN songs s ON s.id = f.song_id
                               WHERE f.hash IN (SELECT hash FROM files WHERE hash IS NOT NULL GROUP BY hash HAVING COUNT(*) > 1)
                               ORDER BY f.hash, f.id").ExecuteReader();
        while (r.Read())
        {
            string h = r.GetString(0);
            if (!groups.TryGetValue(h, out var l)) groups[h] = l = new();
            l.Add(new DupFile(r.GetInt64(1), r.GetInt64(2), r.GetString(3), r.GetString(4), r.GetInt64(5)));
        }
        return groups.Values.Select(l => (IReadOnlyList<DupFile>)l).ToList();
    }

    /// <summary>Tính SHA-256 cho các file nhập từ trước khi có bước 3.4 (chưa có dấu vân tay). Trả số file đã bổ sung. File không đọc được thì để trống, không báo lỗi.</summary>
    public int FillMissingHashes()
    {
        var todo = new List<(long Id, string Path)>();
        using var c = Open();
        using (var r = Cmd(c, "SELECT id, path FROM files WHERE hash IS NULL").ExecuteReader())
            while (r.Read()) todo.Add((r.GetInt64(0), r.GetString(1)));
        if (todo.Count == 0) return 0;
        int n = 0;
        using var tx = c.BeginTransaction();
        foreach (var (id, path) in todo)
        {
            var h = HashOf(path);
            if (h == null) continue;
            Cmd(c, "UPDATE files SET hash=$h WHERE id=$id", tx, ("$h", h), ("$id", id)).ExecuteNonQuery();
            n++;
        }
        tx.Commit();
        return n;
    }

    /// <summary>Bỏ một file khỏi thư viện (không xoá file trên đĩa). Bài hết file thì xoá luôn bài. Trả true nếu bài bị xoá.</summary>
    public bool RemoveFromLibrary(long fileId)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        var o = Cmd(c, "SELECT song_id FROM files WHERE id=$id", tx, ("$id", fileId)).ExecuteScalar();
        if (o == null || o == DBNull.Value) { tx.Commit(); return false; }
        long songId = Convert.ToInt64(o);
        Cmd(c, "DELETE FROM files WHERE id=$id", tx, ("$id", fileId)).ExecuteNonQuery();
        long left = Convert.ToInt64(Cmd(c, "SELECT COUNT(*) FROM files WHERE song_id=$s", tx, ("$s", songId)).ExecuteScalar());
        bool gone = left == 0;
        if (gone) Cmd(c, "DELETE FROM songs WHERE id=$s", tx, ("$s", songId)).ExecuteNonQuery();
        tx.Commit();
        return gone;
    }

    /// <summary>Mọi file trong thư viện kèm tên bài (để kiểm tra font hàng loạt).</summary>
    public IReadOnlyList<(string Title, string Path)> AllFiles()
    {
        using var c = Open();
        var l = new List<(string, string)>();
        using var r = Cmd(c, "SELECT s.title, f.path FROM files f JOIN songs s ON s.id=f.song_id ORDER BY s.title_plain, f.id").ExecuteReader();
        while (r.Read()) l.Add((r.GetString(0), r.GetString(1)));
        return l;
    }


    // ---------- 3.5: lời bài hát và tìm kiếm ----------

    /// <summary>Dấu vân tay nhẹ của file (dung lượng + giờ sửa) để biết file đã đổi kể từ lần đọc lời trước. null nếu file không còn.</summary>
    public static string? StampOf(string path)
    {
        try { var fi = new FileInfo(path); return fi.Exists ? fi.Length + ":" + fi.LastWriteTimeUtc.Ticks : null; }
        catch { return null; }
    }

    /// <summary>File chưa đọc lời, hoặc đã đổi kể từ lần đọc trước (ví dụ vừa sửa bằng PowerPoint).</summary>
    public IReadOnlyList<(long FileId, string Path)> FilesNeedingText()
    {
        using var c = Open();
        var have = new Dictionary<long, string?>();
        using (var r = Cmd(c, "SELECT file_id, stamp FROM file_text").ExecuteReader())
            while (r.Read()) have[r.GetInt64(0)] = r.IsDBNull(1) ? null : r.GetString(1);
        var todo = new List<(long, string)>();
        using (var r = Cmd(c, "SELECT id, path FROM files ORDER BY id").ExecuteReader())
            while (r.Read())
            {
                long id = r.GetInt64(0);
                string p = r.GetString(1);
                if (!have.TryGetValue(id, out var old)) { todo.Add((id, p)); continue; }
                string? now = StampOf(p);
                if (now != null && now != old) todo.Add((id, p));
            }
        return todo;
    }

    public void SaveTexts(IReadOnlyList<(long FileId, string Status, string? Stamp, string Body)> items)
    {
        if (items.Count == 0) return;
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var it in items)
            Cmd(c, "INSERT OR REPLACE INTO file_text(file_id, status, stamp, body, plain) SELECT $id, $st, $sp, $b, $p WHERE EXISTS (SELECT 1 FROM files WHERE id=$id)", tx,
                ("$id", it.FileId), ("$st", it.Status), ("$sp", it.Stamp), ("$b", it.Body), ("$p", TextUtil.Plain(it.Body))).ExecuteNonQuery();
        tx.Commit();
    }

    /// <summary>Đọc lời từ các file chưa đọc (hoặc đã đổi). Chạy lâu với thư viện lớn nên gọi trong Task.Run. progress nhận (đã xong, tổng).</summary>
    public IndexReport IndexTexts(IProgress<(int Done, int Total)>? progress = null)
    {
        var todo = FilesNeedingText();
        int lyrics = 0, ppt = 0, failed = 0, gone = 0, done = 0;
        var batch = new List<(long, string, string?, string)>();
        foreach (var (fileId, path) in todo)
        {
            string? stamp = StampOf(path);
            if (stamp == null) gone++;   // file không còn trên máy: không ghi gì, lần sau thử lại
            else
            {
                var r = DeckText.Extract(path);
                if (r.Status == "ok") lyrics++;
                else if (r.Status == "ppt") ppt++;
                else if (r.Status == "error") failed++;
                batch.Add((fileId, r.Status, stamp, r.Body));
            }
            done++;
            if (batch.Count >= 40) { SaveTexts(batch); batch.Clear(); }
            if (done % 5 == 0) progress?.Report((done, todo.Count));
        }
        SaveTexts(batch);
        progress?.Report((todo.Count, todo.Count));
        return new IndexReport(todo.Count, lyrics, ppt, failed, gone);
    }

    /// <summary>3.6: hai dòng lời đầu của mỗi bài (lấy từ file đầu tiên đã đọc được lời) để hiện trên thẻ bài. Bài chưa có lời thì không có trong kết quả.</summary>
    public Dictionary<long, string> FirstLines()
    {
        var d = new Dictionary<long, string>();
        using var c = Open();
        using var r = Cmd(c, "SELECT f.song_id, substr(t.body, 1, 300) FROM files f JOIN file_text t ON t.file_id = f.id WHERE t.status = 'ok' ORDER BY f.id").ExecuteReader();
        while (r.Read())
        {
            long id = r.GetInt64(0);
            if (d.ContainsKey(id)) continue;   // bài có nhiều file: lấy file đầu
            var lines = r.GetString(1).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(2);
            d[id] = string.Join("\n", lines);
        }
        return d;
    }

    static string EscapeLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    /// <summary>Tìm theo tên và lời, gõ có dấu hay không dấu đều được. Mọi từ gõ vào đều phải có (ở tên hoặc ở lời).
    /// Xếp hạng: tên trùng hẳn > tên bắt đầu bằng > tên chứa cả cụm > tên chứa đủ các từ > lời chứa cả cụm > lời chứa đủ các từ.</summary>
    public IReadOnlyList<SearchHit> Search(string query, int limit = 300)
    {
        string q = TextUtil.Plain(query);
        if (q.Length == 0) return Array.Empty<SearchHit>();
        var words = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var args = new List<(string, object?)>();
        var conds = new List<string>();
        for (int i = 0; i < words.Length; i++)
        {
            string pn = "$w" + i;
            args.Add((pn, "%" + EscapeLike(words[i]) + "%"));
            conds.Add($"(s.title_plain LIKE {pn} ESCAPE '\\' OR EXISTS (SELECT 1 FROM files f JOIN file_text t ON t.file_id = f.id WHERE f.song_id = s.id AND t.plain LIKE {pn} ESCAPE '\\'))");
        }
        var rows = Load("WHERE " + string.Join(" AND ", conds), args.ToArray()).Take(limit).ToList();
        if (rows.Count == 0) return Array.Empty<SearchHit>();

        var bodies = new Dictionary<long, StringBuilder>();
        using (var c = Open())
        {
            string ids = string.Join(",", rows.Select(r => r.Id));
            using var rd = Cmd(c, $"SELECT f.song_id, t.body FROM files f JOIN file_text t ON t.file_id = f.id WHERE f.song_id IN ({ids}) ORDER BY f.id").ExecuteReader();
            while (rd.Read())
            {
                long sid = rd.GetInt64(0);
                if (!bodies.TryGetValue(sid, out var sb)) bodies[sid] = sb = new StringBuilder();
                sb.Append(rd.GetString(1)).Append('\n');
            }
        }

        var hits = new List<SearchHit>();
        foreach (var song in rows)
        {
            string body = bodies.TryGetValue(song.Id, out var b) ? b.ToString() : "";
            string tp = TextUtil.Plain(song.Title);
            int score;
            bool inTitle = true;
            if (tp == q) score = 100;
            else if (tp.StartsWith(q, StringComparison.Ordinal)) score = 90;
            else if (tp.Contains(q, StringComparison.Ordinal)) score = 80;
            else if (words.All(w => tp.Contains(w, StringComparison.Ordinal))) score = 70;
            else
            {
                inTitle = false;
                score = TextUtil.Plain(body).Contains(q, StringComparison.Ordinal) ? 50 : 30;
            }
            if (song.Favorite) score += 5;
            hits.Add(new SearchHit(song, score, inTitle, Snippet(body, q, words, inTitle)));
        }
        return hits.OrderByDescending(h => h.Score).ThenBy(h => TextUtil.Plain(h.Song.Title), StringComparer.Ordinal).ToList();
    }

    /// <summary>Một dòng lời để hiện: dòng đầu có cả cụm đã gõ, không có thì dòng có một từ đã gõ. Khớp ở tên bài thì lấy dòng lời đầu tiên.</summary>
    static string Snippet(string body, string q, string[] words, bool inTitle)
    {
        var lines = body.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        if (lines.Count == 0) return "";
        string? pick = null;
        if (!inTitle)
        {
            pick = lines.FirstOrDefault(l => TextUtil.Plain(l).Contains(q, StringComparison.Ordinal))
                ?? lines.FirstOrDefault(l => { var p = TextUtil.Plain(l); return words.Any(w => p.Contains(w, StringComparison.Ordinal)); });
        }
        pick ??= lines[0];
        return pick.Length > 100 ? pick[..100] + "…" : pick;
    }

    // ---------- Tự kiểm tra ----------

    /// <summary>Dòng chữ cho mục Giới thiệu: số bài hiện có, hoặc báo lỗi (không bao giờ ném lỗi ra ngoài).</summary>
    public static string Describe()
    {
        try { return Loc.TF("Thư viện: {0} bài ({1})", Instance.Count(), Instance.FilePath); }
        catch (Exception ex)
        {
            Logger.Error("Không mở được cơ sở dữ liệu thư viện", ex);
            return Loc.T("Thư viện: chưa mở được cơ sở dữ liệu (xem nhật ký lỗi)");
        }
    }

    /// <summary>Chạy thử trên một file tạm (không đụng thư viện thật): tạo bài, mùa, phần lễ, ngày hát, ⭐, file, đọc lại, kiểm tra trùng, xoá theo.
    /// Trả về nhiều dòng "Đạt: ..." hoặc "LỖI: ...".</summary>
    public static string SelfTest()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "SMass", "dbtest-" + Guid.NewGuid().ToString("N") + ".db");
        var log = new List<string>();
        bool ok = true;
        void Check(string name, bool cond) { log.Add((cond ? "Đạt: " : "LỖI: ") + name); if (!cond) ok = false; }
        try
        {
            var db = new LibraryDb(tmp);
            long a = db.AddSong("Đêm Thánh Vô Cùng", true);
            long b = db.AddSong("Ave Maria");
            db.SetSeasons(a, new[] { "Giáng Sinh", "Mùa Vọng" });
            db.SetParts(a, new[] { "Kết lễ", "Nhập lễ" });
            db.AddSungDate(a, new DateOnly(2026, 12, 25));
            db.AddSungDate(a, new DateOnly(2026, 12, 25));
            db.AddSungDate(a, new DateOnly(2026, 1, 4));
            string f1 = Path.Combine(Path.GetTempPath(), "SMass", "Dem-Thanh.pptx");
            db.AddFile(a, f1);
            var got = db.Get(a);
            Check("đọc lại bài vừa tạo", got != null && got.Title == "Đêm Thánh Vô Cùng");
            Check("⭐ được lưu", got != null && got.Favorite);
            Check("nhiều mùa (xếp theo thứ tự mùa)", got != null && got.Seasons.SequenceEqual(new[] { "Mùa Vọng", "Giáng Sinh" }));
            Check("nhiều phần lễ", got != null && got.Parts.SequenceEqual(new[] { "Nhập lễ", "Kết lễ" }));
            Check("ngày hát không bị ghi đôi, lần gần nhất đúng", got != null && got.SungDates.Length == 2 && got.LastSung == new DateOnly(2026, 12, 25));
            Check("gắn file", got != null && got.Files.Length == 1);
            Check("tìm bài theo đường dẫn file (không phân biệt hoa thường)", db.FindSongByPath(f1.ToUpperInvariant()) == a);
            bool dup = false;
            try { db.AddFile(b, f1); } catch (InvalidOperationException) { dup = true; }
            Check("file trùng bị từ chối", dup);
            bool bad = false;
            try { db.SetSeasons(b, new[] { "Mùa Không Có" }); } catch (ArgumentException) { bad = true; }
            Check("mùa lạ bị từ chối", bad);
            Check("bỏ dấu để tìm không dấu", TextUtil.Plain("Đêm Thánh Vô Cùng") == "dem thanh vo cung");
            Check("danh sách có 2 bài, xếp theo tên không dấu", db.List().Select(s => s.Title).SequenceEqual(new[] { "Ave Maria", "Đêm Thánh Vô Cùng" }));
            db.SetFavorite(b, true);
            Check("đổi ⭐", db.Get(b)!.Favorite);
            db.Rename(b, "Kinh Hòa Bình");
            Check("đổi tên", db.Get(b)!.Title == "Kinh Hòa Bình");
            db.DeleteSong(a);
            Check("xoá bài thì file và mùa xoá theo", db.Get(a) == null && db.FindSongByPath(f1) == null && db.Count() == 1);

            // 3.3: gợi ý mùa, phần lễ và gán hàng loạt
            string fake = Path.GetPathRoot(Path.GetTempPath()) ?? "/";   // gốc ổ đĩa giả để tên thư mục thật của máy không lọt vào phép thử
            var g1 = Suggester.Suggest(Path.Combine(fake, "Thu vien", "Mùa Chay", "Nhập lễ", "Xin thương xót.pptx"));
            Check("gợi ý từ tên thư mục: Mùa Chay + Nhập lễ", g1.Seasons.SequenceEqual(new[] { "Mùa Chay" }) && g1.Parts.SequenceEqual(new[] { "Nhập lễ" }));
            var g2 = Suggester.Suggest(Path.Combine(fake, "Chay", "Kinh Doc - Alleluia.PPTX"));
            Check("gợi ý: thư mục tên ngắn \"Chay\", tên file có Kinh đọc và Alleluia", g2.Seasons.SequenceEqual(new[] { "Mùa Chay" }) && g2.Parts.SequenceEqual(new[] { "Alleluia", "Kinh đọc" }));
            var g3 = Suggester.Suggest(Path.Combine(fake, "Giáng Sinh", "Lễ cưới", "Đêm thánh vô cùng.pptx"));
            Check("gợi ý: nhiều mùa/phần lễ từ nhiều cấp thư mục", g3.Seasons.SequenceEqual(new[] { "Giáng Sinh" }) && g3.Parts.SequenceEqual(new[] { "Lễ cưới" }));
            var g4 = Suggester.Suggest(Path.Combine(fake, "Chay lanh", "Kết thúc.pptx"));
            Check("không gợi ý nhầm: \"Chay lanh\" và \"Kết thúc\" không phải mùa, phần lễ", g4.IsEmpty);
            long t1 = db.AddSong("Bài thử gán mùa");
            Check("gán mùa và phần lễ hàng loạt", db.ApplyTags(new[] { (t1, new[] { "Mùa Chay" }, new[] { "Nhập lễ", "Kết lễ" }), (999999L, new[] { "Mùa Chay" }, Array.Empty<string>()) }) == 1
                && db.Get(t1)!.Seasons.SequenceEqual(new[] { "Mùa Chay" }) && db.Get(t1)!.Parts.SequenceEqual(new[] { "Nhập lễ", "Kết lễ" }));
            bool badTag = false;
            try { db.ApplyTags(new[] { (t1, new[] { "Mùa Lạ" }, Array.Empty<string>()) }); } catch (ArgumentException) { badTag = true; }
            Check("gán mùa lạ bị từ chối, bài giữ nguyên", badTag && db.Get(t1)!.Seasons.SequenceEqual(new[] { "Mùa Chay" }));
            db.DeleteSong(t1);

            // 3.2: nhập thư mục
            string root = Path.Combine(Path.GetTempPath(), "SMass", "imptest-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "Mua Chay"));
                File.WriteAllText(Path.Combine(root, "Mua Chay", "Xin_Thuong_Xot.PPT"), "a");
                File.WriteAllText(Path.Combine(root, "Alleluia  Vui Mung.pptx"), "b");
                File.WriteAllText(Path.Combine(root, "Alleluia Vui Mung (ban sao).pptx"), "b");   // nội dung trùng với file trên
                File.WriteAllText(Path.Combine(root, "~$Alleluia  Vui Mung.pptx"), "x");
                File.WriteAllText(Path.Combine(root, "ghi chu.txt"), "x");
                var scan = ImportScanner.Collect(new[] { root, Path.Combine(root, "ghi chu.txt"), Path.Combine(root, "khong-co.pptx") });
                Check("quét thư mục: lấy .ppt/.pptx ở mọi cấp, bỏ file tạm ~$", scan.Files.Count == 3);
                Check("quét thư mục: đếm file lạ và đường dẫn mất", scan.SkippedOther == 1 && scan.Missing == 1);
                var rep = db.ImportFiles(scan.Files);
                Check("nhập thư mục: thêm đúng số bài", rep.Added == 3 && rep.Duplicate == 0 && rep.Failed == 0);
                Check("báo file trùng nội dung khi nhập (vẫn nhập)", rep.ContentDuplicates == 1);
                Check("tên bài lấy từ tên file", rep.AddedTitles.Contains("Xin Thuong Xot") && rep.AddedTitles.Contains("Alleluia Vui Mung"));
                var rep2 = db.ImportFiles(scan.Files);
                Check("nhập lại lần nữa: bỏ qua file đã có", rep2.Added == 0 && rep2.Duplicate == 3);
                Check("tổng số bài sau khi nhập", db.Count() == 4);
                var un = db.List().Where(x => x.Seasons.Length == 0 && x.Parts.Length == 0 && x.Files.Length > 0).ToList();
                Check("liệt kê bài chưa có mùa và phần lễ", un.Count == 3);
                var dg = db.FindDuplicateGroups();
                Check("tìm nhóm file trùng nội dung", dg.Count == 1 && dg[0].Count == 2);
                bool gone = db.RemoveFromLibrary(dg[0][1].FileId);
                Check("bỏ file trùng khỏi thư viện thì bài hết file cũng mất, file trên đĩa còn", gone && db.Count() == 3 && File.Exists(dg[0][1].Path) && db.FindDuplicateGroups().Count == 0);

                // 3.4: kiểm tra font trong file pptx
                string pptx = Path.Combine(root, "font-test.pptx");
                using (var zfs = new FileStream(pptx, FileMode.Create))
                using (var za = new System.IO.Compression.ZipArchive(zfs, System.IO.Compression.ZipArchiveMode.Create))
                {
                    void Put(string name, string xml) { var en = za.CreateEntry(name); using var w = new StreamWriter(en.Open()); w.Write(xml); }
                    const string head = "<root xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\">";
                    Put("ppt/slides/slide1.xml", head + "<a:latin typeface=\"VNI-Times\"/><a:latin typeface=\"Arial\"/><a:latin typeface=\"+mn-lt\"/><a:ea typeface=\"Segoe UI\"/></root>");
                    Put("ppt/theme/theme1.xml", head + "<a:latin typeface=\"Calibri\"/><a:ea typeface=\"\"/><a:font script=\"Jpan\" typeface=\"MS Gothic\"/></root>");
                    Put("ppt/presentation.xml", head + "<p:embeddedFont><p:font typeface=\"VNI-Times\"/></p:embeddedFont></root>");
                }
                var inst = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Calibri", "Segoe UI" };
                var fr = FontChecker.Check(pptx, inst);
                Check("font: nhận ra font thiếu (Arial), bỏ qua font đã nhúng, font đã cài, tham chiếu +mn-lt, font script", fr.Checked && fr.Missing.SequenceEqual(new[] { "Arial" }));
                Check("font: file .ppt cũ báo chưa kiểm tra được", !FontChecker.Check("x.ppt", inst).Checked);

                // 3.5: font cũ, đọc lời từ pptx, tìm theo tên và lời (không dấu)
                Check("font cũ TCVN3 đổi sang Unicode", LegacyVietnamese.ToUnicode("hép møt tÕt", LegacyKind.Tcvn3) == "hộp mứt tết");
                Check("font cũ VNI đổi sang Unicode", LegacyVietnamese.ToUnicode("Ñeâm thaùnh voâ cuøng", LegacyKind.Vni) == "Đêm thánh vô cùng");
                Check("nhận tên font cũ (.VnTime, VNI-Times), font thường thì không", LegacyVietnamese.KindOfFont(".VnTime") == LegacyKind.Tcvn3
                    && LegacyVietnamese.KindOfFont("VNI-Times") == LegacyKind.Vni && LegacyVietnamese.KindOfFont("Arial") == LegacyKind.None);
                Check("chữ đã là Unicode thì không đổi dù font ghi là font cũ", LegacyVietnamese.ToUnicode("Đêm thánh", LegacyKind.Tcvn3) == "Đêm thánh");
                DeckText.WriteSample(Path.Combine(root, "Dem_Thanh.pptx"), ("Arial", "Đêm thánh vô cùng"), ("Arial", "Giáng sinh vui mừng"));
                DeckText.WriteSample(Path.Combine(root, "Bai_Vni.pptx"), ("VNI-Times", "Chuùa Gieâsu giaùng sinh"));
                DeckText.WriteSample(Path.Combine(root, "Bai_Tcvn.pptx"), (".VnTime", "Ch\u00f3a Gi\u00aasu"));
                var rep35 = db.ImportFiles(new[] { Path.Combine(root, "Dem_Thanh.pptx"), Path.Combine(root, "Bai_Vni.pptx"), Path.Combine(root, "Bai_Tcvn.pptx") });
                Check("nhập 3 file thử lời", rep35.Added == 3);
                var ix = db.IndexTexts();
                Check("đọc lời: 3 file có lời, file .ppt cũ báo chưa đọc được", ix.Lyrics == 3 && ix.OldPpt >= 1);
                Check("đọc lời lần hai: không còn file nào cần đọc", db.IndexTexts().Done == 0);
                var s1 = db.Search("dem thanh");
                Check("tìm theo tên gõ không dấu", s1.Count >= 1 && s1[0].Song.Title == "Dem Thanh" && s1[0].InTitle);
                var s2 = db.Search("giang sinh vui");
                Check("tìm theo lời gõ không dấu, hiện dòng lời khớp", s2.Count == 1 && s2[0].Song.Title == "Dem Thanh" && !s2[0].InTitle && s2[0].Snippet == "Giáng sinh vui mừng");
                var s3 = db.Search("chua giesu giang sinh");
                Check("tìm theo lời của file font VNI", s3.Count == 1 && s3[0].Song.Title == "Bai Vni");
                var s4 = db.Search("Chúa Giêsu");
                Check("tìm có dấu: ra cả file font VNI và TCVN3 đã đổi sang Unicode", s4.Select(h => h.Song.Title).OrderBy(x => x).SequenceEqual(new[] { "Bai Tcvn", "Bai Vni" }));
                Check("tìm không có kết quả", db.Search("xyz khong co").Count == 0);
                // 3.6: hai dòng lời đầu của bài để hiện trên thẻ; lọc mùa/phần lễ dùng dữ liệu đã kiểm ở trên
                var fl = db.FirstLines();
                Check("hai dòng lời đầu của bài", fl.TryGetValue(s1[0].Song.Id, out var firstTwo) && firstTwo == "Đêm thánh vô cùng\nGiáng sinh vui mừng");
                db.ApplyTags(new[] { (s1[0].Song.Id, new[] { "Giáng Sinh" }, new[] { "Kết lễ" }) });
                var tagged = db.List().Where(x => x.Seasons.Contains("Giáng Sinh") && x.Parts.Contains("Kết lễ")).Select(x => x.Title).ToArray();
                Check("lọc theo mùa và phần lễ (bài phải có cả hai)", tagged.SequenceEqual(new[] { "Dem Thanh" })
                    && !db.List().Any(x => x.Title == "Bai Vni" && x.Seasons.Contains("Giáng Sinh")));
                Check("ký tự % _ trong ô tìm không làm hỏng", db.Search("100%").Count == 0 && db.Search("_").Count == 0);
                // 3.7: lịch phụng vụ offline và tự chọn mùa
                Check("Chúa nhật Phục Sinh 2027 là 28/3", LiturgyCalendar.Easter(2027) == new DateOnly(2027, 3, 28));
                Check("13/12/2026: Chúa nhật III Mùa Vọng -> Mùa Vọng", LiturgyCalendar.Describe(new DateOnly(2026, 12, 13)).Label == "Chúa nhật III Mùa Vọng"
                    && LiturgyCalendar.NextSundaySeason(new DateOnly(2026, 12, 10)) == "Mùa Vọng");
                Check("25/12 và 10/1/2027 thuộc Giáng Sinh", LiturgyCalendar.NextSundaySeason(new DateOnly(2026, 12, 25)) == "Giáng Sinh"
                    && LiturgyCalendar.Describe(new DateOnly(2027, 1, 10)).Label == "Lễ Chúa Giêsu chịu phép rửa");
                Check("Mùa Chay, Phục Sinh, Thường Niên 2027", LiturgyCalendar.LibrarySeason(LiturgyCalendar.Describe(new DateOnly(2027, 2, 14)).Season) == "Mùa Chay"
                    && LiturgyCalendar.LibrarySeason(LiturgyCalendar.Describe(new DateOnly(2027, 4, 4)).Season) == "Phục Sinh"
                    && LiturgyCalendar.LibrarySeason(LiturgyCalendar.Describe(new DateOnly(2027, 6, 6)).Season) == "Thường Niên");
                Check("tên mùa của lịch đều có trong danh sách mùa thư viện", new[] { "Vong", "GiangSinh", "Chay", "PhucSinh", "ThuongNien" }
                    .All(k => SampleData.Seasons.Contains(LiturgyCalendar.LibrarySeason(k))));
                // 13.6a: ngày phụng vụ (tên, màu áo lễ, bậc lễ, dời lễ, năm A/B/C)
                Check("ngày phụng vụ: Tro, Lá, Thánh Tâm 2027 đúng tên và màu", LiturgyDay.Get(new DateOnly(2027, 2, 10)).Title == "Thứ Tư lễ Tro"
                    && LiturgyDay.Get(new DateOnly(2027, 3, 21)).Color == "Đỏ" && LiturgyDay.Get(new DateOnly(2027, 6, 4)).Title == "Lễ Thánh Tâm Chúa Giêsu"
                    && LiturgyDay.Get(new DateOnly(2026, 12, 13)).Color == "Hồng");
                Check("ngày phụng vụ: lễ dời (Vô nhiễm 2030, Truyền Tin 2024, Giuse 2028, Gioan Tẩy Giả 2022)", LiturgyDay.Get(new DateOnly(2030, 12, 9)).Title.Contains("Vô nhiễm")
                    && LiturgyDay.Get(new DateOnly(2024, 4, 8)).Title == "Lễ Truyền Tin" && LiturgyDay.Get(new DateOnly(2028, 3, 20)).Title.Contains("Giuse")
                    && LiturgyDay.Get(new DateOnly(2022, 6, 23)).Title.Contains("Gioan Tẩy Giả"));
                Check("ngày phụng vụ: lễ Chúa chịu phép rửa dời sang thứ Hai khi Hiển Linh 7/1 (2024), tuần Thường Niên đúng",
                    LiturgyDay.Get(new DateOnly(2024, 1, 8)).Title == "Lễ Chúa Giêsu chịu phép rửa" && LiturgyDay.Get(new DateOnly(2024, 1, 14)).Title == "Chúa nhật II Thường Niên"
                    && LiturgyDay.Get(new DateOnly(2027, 5, 18)).Title == "Thứ Ba tuần VII Thường Niên");
                Check("ngày phụng vụ: năm B từ Chúa nhật I Mùa Vọng 2026", LiturgyDay.SundayCycle(new DateOnly(2026, 11, 29)) == "B" && LiturgyDay.SundayCycle(new DateOnly(2026, 11, 22)) == "A");
                bool allDays = true;
                for (var dd = new DateOnly(2026, 1, 1); dd.Year <= 2040; dd = dd.AddDays(1))
                {
                    var x = LiturgyDay.Get(dd);
                    if (x.Title.Length == 0 || x.Color.Length == 0 || x.Rank.Length == 0) { allDays = false; break; }
                }
                Check("ngày phụng vụ: mọi ngày 2026 đến 2040 đều có tên, màu, bậc lễ", allDays);
                // 13.6e: lễ riêng của giáo xứ: kiểm hợp lệ và áp vào lịch (chạy trên bản sao, trả lại danh sách cũ)
                {
                    var oldCustom = LiturgyDay.CustomDays;
                    try
                    {
                        bool okV = LiturgyDay.ValidateCustom(new LiturgyDay.Custom(7, 14, "Lễ bổn mạng", "Lễ kính", "Đỏ")) == null
                            && LiturgyDay.ValidateCustom(new LiturgyDay.Custom(2, 30, "x", "Lễ kính", "Đỏ")) != null
                            && LiturgyDay.ValidateCustom(new LiturgyDay.Custom(13, 1, "x", "Lễ kính", "Đỏ")) != null
                            && LiturgyDay.ValidateCustom(new LiturgyDay.Custom(5, 5, " ", "Lễ kính", "Đỏ")) != null
                            && LiturgyDay.ValidateCustom(new LiturgyDay.Custom(5, 5, "x", "Lạ", "Đỏ")) != null
                            && LiturgyDay.ValidateCustom(new LiturgyDay.Custom(2, 29, "x", "Lễ nhớ", "Xanh")) == null;
                        LiturgyDay.CustomDays = new[] { new LiturgyDay.Custom(8, 22, "Lễ bổn mạng giáo xứ", "Lễ trọng", "Trắng") };
                        var cd = LiturgyDay.Get(new DateOnly(2027, 8, 22));   // Chúa nhật 22/8/2027: lễ trọng riêng được nhường; 21/8 không có lễ riêng
                        var other = LiturgyDay.Get(new DateOnly(2027, 8, 21));
                        Check("lễ riêng của giáo xứ: kiểm hợp lệ và hiện đúng trong lịch", okV && cd.Title.Contains("bổn mạng") && cd.Note == "Lễ riêng của giáo xứ" && !other.Title.Contains("bổn mạng"));
                    }
                    finally { LiturgyDay.CustomDays = oldCustom; }
                }
                // 13.6b: số hàng lịch tháng (tuần bắt đầu Chúa nhật): 2/2026 bắt đầu Chúa nhật, 28 ngày = 4 hàng; 3/2026 bắt đầu Chúa nhật, 31 ngày = 5 hàng; 8/2026 bắt đầu thứ Bảy, 31 ngày = 6 hàng; 5/2026 bắt đầu thứ Sáu, 31 ngày = 6 hàng
                Check("lịch tháng: số hàng 2/2026=4, 3/2026=5, 8/2026=6, 5/2026=6; mọi tháng 2026 đến 2040 từ 4 đến 6",
                    LiturgyDay.MonthRows(2026, 2) == 4 && LiturgyDay.MonthRows(2026, 3) == 5 && LiturgyDay.MonthRows(2026, 8) == 6 && LiturgyDay.MonthRows(2026, 5) == 6
                    && Enumerable.Range(2026, 15).All(yy => Enumerable.Range(1, 12).All(mm => LiturgyDay.MonthRows(yy, mm) is >= 4 and <= 6)));
            }
            finally { try { Directory.Delete(root, true); } catch { /* thư mục tạm */ } }
            SlideTextCheck.SelfTest(Check);   // 3.10
            PinService.SelfTest(Check);       // 3.11
            OrderStore.SelfTest(Check);       // 4.1
            SlideStyle.SelfTest(Check);       // 12.12c
            LibraryBackup.SelfTest(Check);   // 3.9: sao lưu ra USB giả, khôi phục sang máy giả
            WorkCopy.SelfTest(Check);        // 13.3: bản làm việc khi sửa trong PowerPoint
            ReadingStore.SelfTest(Check);    // 13.6: bài đọc nhập tay
            ReadingFill.SelfTest(Check);     // 13.6g: điền bài đọc vào lễ
            FullMass.SelfTest(Check);           // file tổng lễ: chia phần, đoán mốc, lưu
            ReadingFetcher.SelfTest(Check);  // 13.6h: bảng readings, gộp với bài nhập tay, tải một ngày từ nguồn
            ReadingImport.SelfTest(Check);   // 13.6i: nhập bài đọc hàng loạt từ file
            BugReport.SelfTest(Check);       // 10.6: gói báo lỗi
            { string qr = DonateQr.SelfTest(); Check("QR đóng góp (tên, dung lượng, tỉ lệ ảnh)" + (qr.Length > 0 ? ": " + qr : ""), qr.Length == 0); }   // 10.3
            { string vs = VideoSlide.SelfTest(); Check("Chèn video vào slide .pptx" + (vs.Length > 0 ? ": " + vs : ""), vs.Length == 0); }   // 12.7a
            { string ps = ServicePackage.SelfTest(); Check("Nhắc dung lượng gói lễ" + (ps.Length > 0 ? ": " + ps : ""), ps.Length == 0); }   // 12.7c
        }
        catch (Exception ex)
        {
            Logger.Error("Tự kiểm tra cơ sở dữ liệu lỗi", ex);
            log.Add("LỖI: " + ex.Message);
            ok = false;
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { File.Delete(tmp); } catch { /* file tạm, lỗi cũng không sao */ }
        }
        log.Add(ok ? "Kết quả: cơ sở dữ liệu chạy tốt." : "Kết quả: có lỗi, xem nhật ký rồi gửi lại.");
        return string.Join("\n", log);
    }
}
