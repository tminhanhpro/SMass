namespace TrinhChieu.Services;

/// <summary>13.6h: một nguồn bài đọc có thể thay được (kế hoạch 13.6). Mỗi nguồn khai báo tên, điều kiện sử dụng, và cách lấy bài đọc của MỘT ngày.
/// Đổi nguồn không phải sửa phần còn lại của app. Nguồn nào không cho lấy tự động thì không được đăng ký ở <see cref="ReadingSources"/>
/// (giáo xứ vẫn dùng ô nhập tay như cũ).</summary>
public interface IReadingSource
{
    /// <summary>Mã ngắn, ổn định (ví dụ "gpx"); dùng trong nhật ký và cài đặt.</summary>
    string Id { get; }
    /// <summary>Tên hiện cho người dùng, ghi vào từng bài đọc tải về và dòng ghi nguồn ở màn Giới thiệu.</summary>
    string Name { get; }
    /// <summary>Điều kiện sử dụng đã được xác nhận (một hai câu, kèm nơi lưu bản xác nhận trong docs/).</summary>
    string Terms { get; }
    /// <summary>Lấy bài đọc của một ngày; trả các phần tìm được (không cần đủ 5 phần). Lỗi mạng hay đổi định dạng thì ném lỗi, không trả dữ liệu đoán.</summary>
    Task<IReadOnlyList<Reading>> FetchAsync(DateOnly day, CancellationToken ct);
}

/// <summary>Danh sách nguồn đã được chủ dự án xác nhận. HIỆN TRỐNG: chưa có nguồn nào được xác nhận cho phép lấy tự động (kế hoạch 13.6, mục hỏi),
/// nên app chưa tự tải gì. Thêm nguồn thật ở đây khi có xác nhận.</summary>
public static class ReadingSources
{
    public static IReadOnlyList<IReadingSource> All { get; } = Array.Empty<IReadingSource>();
}

public enum FetchStatus { Saved, Skipped, NoData, Failed }

/// <summary>Kết quả một lần tải một ngày. Message là câu ngắn tiếng Việt để hiện hoặc ghi nhật ký.</summary>
public sealed record FetchOutcome(FetchStatus Status, int Parts, string Message);

/// <summary>13.6h: tải bài đọc của một ngày từ một nguồn vào bảng readings của library.db. Chưa có hẹn giờ tải nền (làm ở 13.6i khi có nguồn xác nhận).
/// Quy tắc: (1) mỗi ngày tải không quá một lần trong 20 giờ trừ khi ép tải; (2) lỗi hay dữ liệu bất thường thì GIỮ bản cũ, ghi nhật ký, ngày đó dùng ô nhập tay;
/// (3) chỉ ghi vào bảng readings, không bao giờ đụng bài nhập tay (nằm ở orders\bai-doc).</summary>
public static class ReadingFetcher
{
    /// <summary>Quá mức này cho một phần thì coi là dữ liệu bất thường (trang lỗi, định dạng nguồn đổi) và không nhận.</summary>
    public const int MaxPartChars = 20000;
    public static readonly TimeSpan MinGap = TimeSpan.FromHours(20);

    public static async Task<FetchOutcome> FetchDayAsync(IReadingSource src, DateOnly day, LibraryDb db, CancellationToken ct, bool force = false, DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        try
        {
            if (!force && db.FetchedStamp(day) is { } last && now - last < MinGap && now >= last)
                return new FetchOutcome(FetchStatus.Skipped, 0, Loc.T("Ngày này đã tải gần đây, chưa tải lại."));

            var got = await src.FetchAsync(day, ct).ConfigureAwait(false);
            var clean = new List<Reading>();
            foreach (var r in got ?? Array.Empty<Reading>())
            {
                if (!ReadingStore.Parts.Contains(r.Part)) continue;   // phần lạ: bỏ
                string rf = (r.Ref ?? "").Replace("\0", "").Trim(), tx = (r.Text ?? "").Replace("\0", "").Trim();
                if (rf.Length == 0 && tx.Length == 0) continue;
                if (tx.Length > MaxPartChars || rf.Length > 200)
                    return Fail(Loc.TF("Nguồn \"{0}\" trả dữ liệu bất thường cho {1} ngày {2}; giữ bản cũ.", src.Name, Loc.T(r.Part), day.ToString("dd/MM/yyyy")), null);
                clean.Add(new Reading(day.ToString("yyyy-MM-dd"), r.Part, rf, tx, src.Name));
            }
            if (clean.Count == 0)
                return new FetchOutcome(FetchStatus.NoData, 0, Loc.TF("Nguồn \"{0}\" chưa có bài đọc ngày {1}; giữ bản cũ (nếu có).", src.Name, day.ToString("dd/MM/yyyy")));

            db.SaveFetchedDay(day, clean, src.Name, now);
            return new FetchOutcome(FetchStatus.Saved, clean.Count, Loc.TF("Đã tải {0} phần bài đọc ngày {1} từ \"{2}\".", clean.Count, day.ToString("dd/MM/yyyy"), src.Name));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return Fail(Loc.TF("Không tải được bài đọc ngày {0} từ \"{1}\": {2}. Giữ bản cũ; dùng ô nhập tay.", day.ToString("dd/MM/yyyy"), src.Name, ex.Message), ex); }
    }

    static FetchOutcome Fail(string msg, Exception? ex)
    {
        Logger.Error(msg, ex);
        return new FetchOutcome(FetchStatus.Failed, 0, msg);
    }

    sealed class FakeSource : IReadingSource
    {
        public string Id => "thu"; public string Name => "Nguồn thử"; public string Terms => "chỉ để thử";
        public Func<DateOnly, IReadOnlyList<Reading>> Make = _ => Array.Empty<Reading>();
        public int Calls;
        public Task<IReadOnlyList<Reading>> FetchAsync(DateOnly day, CancellationToken ct) { Calls++; return Task.FromResult(Make(day)); }
    }

    public static void SelfTest(Action<string, bool> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "smass-rd-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string dbFile = Path.Combine(root, "t.db");
        try
        {
            var db = new LibraryDb(dbFile);
            var d = new DateOnly(2026, 12, 20);
            string k = d.ToString("yyyy-MM-dd");
            var t0 = new DateTime(2026, 12, 14, 6, 0, 0, DateTimeKind.Utc);

            // --- bảng readings ---
            check("bài đọc tải về: ngày chưa tải thì trống, chưa có giờ tải", db.GetFetchedDay(d).Count == 0 && db.FetchedStamp(d) == null && db.FetchedDays().Count == 0);
            db.SaveFetchedDay(d, new[] { new Reading(k, "Tin Mừng", "Lc 1,26-38", "Thiên thần Gáp-ri-en..."), new Reading(k, "Đáp ca", "Tv 88", "ĐK. Lạy Chúa...") }, "Nguồn thử", t0);
            var got = db.GetFetchedDay(d);
            check("bài đọc tải về: lưu rồi đọc lại đúng thứ tự, kèm tên nguồn, tiếng Việt có dấu", got.Count == 2 && got[0].Part == "Đáp ca" && got[1].Part == "Tin Mừng" && got[1].Source == "Nguồn thử" && got[1].Text.StartsWith("Thiên thần"));
            check("bài đọc tải về: có giờ tải và danh sách ngày", db.FetchedStamp(d) == t0 && db.FetchedDays().SequenceEqual(new[] { d }));
            bool bad = false; try { db.SaveFetchedDay(d, new[] { new Reading(k, "Phần lạ", "x", "y") }, "N", t0); } catch (ArgumentException) { bad = true; }
            check("bài đọc tải về: tên phần lạ bị từ chối và ngày đó giữ nguyên", bad && db.GetFetchedDay(d).Count == 2);
            db.SaveFetchedDay(d, new[] { new Reading(k, "Bài đọc 1", "Is 7,10-14", "Ông A-khát..."), new Reading(k, "Alleluia", "", "") }, "Nguồn thử", t0.AddDays(1));
            check("bài đọc tải về: lưu lại thay cả ngày, bỏ phần trống", db.GetFetchedDay(d).Count == 1 && db.GetFetchedDay(d)[0].Part == "Bài đọc 1");
            db.SaveFetchedDay(d.AddDays(-30), new[] { new Reading(k, "Tin Mừng", "Ga 1,1", "Ban đầu...") }, "Nguồn thử", t0);
            check("bài đọc tải về: dọn các ngày cũ, ngày mới còn", db.PruneFetchedBefore(d.AddDays(-7)) == 1 && db.FetchedDays().SequenceEqual(new[] { d }));

            // --- gộp với bài nhập tay ---
            var st = new ReadingStore(Path.Combine(root, "orders"), () => db);
            check("gộp bài đọc: ngày chỉ có bài tải về vẫn hiện, đếm vào số ngày", st.HasAny(d) && st.DayCount == 1 && st.For(d).Count == 1 && st.For(d)[0].Source == "Nguồn thử");
            st.Save(d, "Bài đọc 1", "Is 7,10-14", "Bản sửa tay của giáo xứ.");
            check("gộp bài đọc: bài nhập tay thắng bài tải về, bài tải về trong cơ sở dữ liệu không đổi", st.Get(d, "Bài đọc 1")!.Text.StartsWith("Bản sửa tay") && st.Get(d, "Bài đọc 1")!.Source == null && db.GetFetchedDay(d)[0].Text.StartsWith("Ông A-khát"));
            st.Save(d, "Bài đọc 1", "Is 7,10-14 (sửa)", "");
            check("gộp bài đọc: nhập tay mới có tham chiếu thì lấy chữ tải về, giữ tham chiếu của người dùng", st.Get(d, "Bài đọc 1") is { } m && m.Ref == "Is 7,10-14 (sửa)" && m.Text.StartsWith("Ông A-khát") && m.Source == "Nguồn thử");
            db.SaveFetchedDay(d, new[] { new Reading(k, "Bài đọc 1", "Is 7,10-14", "Ông A-khát (bản tải mới).") , new Reading(k, "Tin Mừng", "Lc 1,26-38", "Tin Mừng tải về.") }, "Nguồn thử", t0.AddDays(2));
            st.Save(d, "Bài đọc 1", "", "");   // bỏ phần nhập tay: bài tải về hiện lại
            check("gộp bài đọc: xoá phần nhập tay thì bài tải về mới nhất hiện lại", st.Get(d, "Bài đọc 1")!.Text.Contains("bản tải mới"));
            st.SaveDay(d, new Dictionary<string, (string, string)> { ["Bài đọc 1"] = ("Is 7,10-14", "Ông A-khát (bản tải mới)."), ["Tin Mừng"] = ("Lc 1,26-38", "Tin Mừng người dùng sửa.") });
            check("lưu cả ngày: phần y hệt bài tải về không thành bài nhập tay, phần đã sửa thì thành", new ReadingStore(Path.Combine(root, "orders")).For(d).Select(r => r.Part).SequenceEqual(new[] { "Tin Mừng" }) && st.Get(d, "Tin Mừng")!.Text.Contains("người dùng sửa"));
            check("gộp bài đọc: cơ sở dữ liệu hỏng thì vẫn dùng được bài nhập tay", new ReadingStore(Path.Combine(root, "orders"), () => throw new InvalidOperationException("hỏng")).For(d).Count == 1);

            // --- tải một ngày từ nguồn ---
            var d2 = new DateOnly(2026, 12, 21); string k2 = d2.ToString("yyyy-MM-dd");
            var src = new FakeSource { Make = _ => new[] { new Reading(k2, "Tin Mừng", " Lc 1,39-45 ", " Bà Ma-ri-a ... "), new Reading(k2, "Phần lạ", "x", "y"), new Reading(k2, "Alleluia", "", "") } };
            var o1 = FetchDayAsync(src, d2, db, CancellationToken.None, false, t0).GetAwaiter().GetResult();
            check("tải một ngày: lưu 1 phần, bỏ phần lạ và phần trống, ghi tên nguồn, cắt khoảng trắng", o1.Status == FetchStatus.Saved && o1.Parts == 1 && db.GetFetchedDay(d2) is { Count: 1 } l1 && l1[0].Ref == "Lc 1,39-45" && l1[0].Source == "Nguồn thử");
            var o2 = FetchDayAsync(src, d2, db, CancellationToken.None, false, t0.AddHours(5)).GetAwaiter().GetResult();
            check("tải một ngày: trong 20 giờ không gọi nguồn lần nữa", o2.Status == FetchStatus.Skipped && src.Calls == 1);
            var o3 = FetchDayAsync(src, d2, db, CancellationToken.None, true, t0.AddHours(5)).GetAwaiter().GetResult();
            check("tải một ngày: ép tải thì gọi lại", o3.Status == FetchStatus.Saved && src.Calls == 2);
            var o4 = FetchDayAsync(src, d2, db, CancellationToken.None, false, t0.AddHours(30)).GetAwaiter().GetResult();
            check("tải một ngày: quá 20 giờ thì tải lại", o4.Status == FetchStatus.Saved && src.Calls == 3);

            src.Make = _ => throw new IOException("mất mạng");
            var o5 = FetchDayAsync(src, d2, db, CancellationToken.None, true, t0.AddDays(3)).GetAwaiter().GetResult();
            check("tải một ngày: nguồn lỗi thì báo lỗi và giữ bản cũ", o5.Status == FetchStatus.Failed && o5.Message.Contains("mất mạng") && db.GetFetchedDay(d2).Count == 1 && db.GetFetchedDay(d2)[0].Text.StartsWith("Bà Ma-ri-a"));
            src.Make = _ => Array.Empty<Reading>();
            var o6 = FetchDayAsync(src, d2, db, CancellationToken.None, true, t0.AddDays(3)).GetAwaiter().GetResult();
            check("tải một ngày: nguồn chưa có bài thì giữ bản cũ, không xoá", o6.Status == FetchStatus.NoData && db.GetFetchedDay(d2).Count == 1);
            src.Make = _ => new[] { new Reading(k2, "Tin Mừng", "Lc 1", new string('a', MaxPartChars + 1)) };
            var o7 = FetchDayAsync(src, d2, db, CancellationToken.None, true, t0.AddDays(3)).GetAwaiter().GetResult();
            check("tải một ngày: dữ liệu quá dài bất thường thì không nhận, giữ bản cũ", o7.Status == FetchStatus.Failed && db.GetFetchedDay(d2)[0].Text.StartsWith("Bà Ma-ri-a"));
            bool cancelled = false;
            using (var cts = new CancellationTokenSource())
            {
                src.Make = _ => Array.Empty<Reading>(); cts.Cancel();
                var csrc = new CancelSource();
                try { FetchDayAsync(csrc, d2, db, cts.Token, true, t0.AddDays(3)).GetAwaiter().GetResult(); } catch (OperationCanceledException) { cancelled = true; }
            }
            check("tải một ngày: huỷ giữa chừng thì ném lỗi huỷ, không báo là lỗi nguồn", cancelled);
            check("danh sách nguồn: chưa có nguồn nào được đăng ký (chờ xác nhận)", ReadingSources.All.Count == 0);

            // --- nâng cấp từ cơ sở dữ liệu cũ (phiên bản 3, chưa có bảng readings) ---
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            string old = Path.Combine(root, "cu.db");
            var a = new LibraryDb(old); long song = a.AddSong("Bài cũ");
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            using (var c = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + old + ";Pooling=False"))
            {
                c.Open();
                foreach (var sql in new[] { "DROP TABLE readings", "PRAGMA user_version = 3" })
                { using var cmd = c.CreateCommand(); cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
            }
            var b = new LibraryDb(old);
            b.SaveFetchedDay(d, new[] { new Reading(k, "Tin Mừng", "Lc 1", "x") }, "Nguồn thử", t0);
            check("nâng cấp cơ sở dữ liệu cũ (phiên bản 3): thêm bảng readings, bài hát cũ còn nguyên", b.Count() == 1 && b.Get(song)?.Title == "Bài cũ" && b.GetFetchedDay(d).Count == 1 && LibraryDb.CurrentSchema >= 4);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { Directory.Delete(root, true); } catch { /* thư mục tạm */ }
        }
    }

    sealed class CancelSource : IReadingSource
    {
        public string Id => "huy"; public string Name => "Nguồn huỷ"; public string Terms => "chỉ để thử";
        public Task<IReadOnlyList<Reading>> FetchAsync(DateOnly day, CancellationToken ct) { ct.ThrowIfCancellationRequested(); return Task.FromResult<IReadOnlyList<Reading>>(Array.Empty<Reading>()); }
    }
}
