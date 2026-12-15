using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>10.2: trạng thái "đang trong giờ lễ" (màn chiếu đang bật hoặc đang livestream). Do màn chiếu cập nhật.
/// Khi đang bật thì app KHÔNG tự kiểm tra bản mới và không hiện thông báo bản mới.</summary>
public static class ServiceState
{
    static volatile bool _output, _live;
    public static bool OutputOn { get => _output; set => _output = value; }
    public static bool LiveOn { get => _live; set => _live = value; }
    public static bool Active => _output || _live;
}

/// <summary>10.2: kiểm tra bản mới trên GitHub Releases. Chỉ ĐỌC thông tin phiên bản mới nhất (một yêu cầu nhỏ, tối đa mỗi ngày một lần khi tự kiểm).
/// App không bao giờ tự tải, tự cài hay tự khởi động lại: chỉ báo, người dùng tự mở trang tải và chạy bộ cài khi rảnh (ngoài giờ lễ).</summary>
public static class UpdateCheck
{
    public const string Repo = "tminhanhpro/SMass";
    public static readonly TimeSpan AutoEvery = TimeSpan.FromHours(20);

    public sealed record Release(string Tag, Version Version, string PageUrl, string SetupUrl);
    public enum Kind { UpToDate, Newer, Error }
    public sealed record Result(Kind Kind, Release? Release, string Message);

    static readonly HttpClient Http = MakeClient();
    static HttpClient MakeClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 2 * 1024 * 1024 };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("SMass-update-check/1.0");   // GitHub bắt buộc có User-Agent
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    /// <summary>Số phiên bản đang chạy dạng "0.3.57" (cùng cách ghi với Cài đặt > Giới thiệu).</summary>
    public static string Current
    {
        get { var v = typeof(UpdateCheck).Assembly.GetName().Version; return $"{v?.Major}.{v?.Minor}.{v?.Build}"; }
    }

    /// <summary>"v0.3.57" hoặc "0.3.57" thành Version; không đọc được thì null.</summary>
    public static Version? ParseVersion(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        string t = tag.Trim();
        if (t.StartsWith('v') || t.StartsWith('V')) t = t[1..];
        int cut = t.IndexOfAny(new[] { '-', '+', ' ' });
        if (cut >= 0) t = t[..cut];
        var parts = t.Split('.');
        if (parts.Length < 2 || parts.Length > 4) return null;
        foreach (var p in parts) if (p.Length == 0 || p.Length > 6 || !p.All(char.IsAsciiDigit)) return null;
        return Version.TryParse(t, out var v) ? v : null;
    }

    public static bool IsNewer(string? latestTag, string current)
    {
        var a = ParseVersion(latestTag); var b = ParseVersion(current);
        return a != null && b != null && a > b;
    }

    static bool IsGithubUrl(string? u) => u != null && u.StartsWith("https://github.com/", StringComparison.Ordinal);

    /// <summary>Đọc JSON "releases/latest" của GitHub. Bỏ qua bản nháp và bản thử (prerelease). Địa chỉ không phải https://github.com/ thì bỏ (không mở link lạ).</summary>
    public static Release? ParseRelease(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        if (r.ValueKind != JsonValueKind.Object) return null;
        if (r.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True) return null;
        if (r.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True) return null;
        string? tag = r.TryGetProperty("tag_name", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
        var ver = ParseVersion(tag);
        if (ver == null) return null;
        string page = r.TryGetProperty("html_url", out var h) && h.ValueKind == JsonValueKind.String ? h.GetString() ?? "" : "";
        if (!IsGithubUrl(page)) page = $"https://github.com/{Repo}/releases/latest";
        string setup = "";
        if (r.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            foreach (var a in assets.EnumerateArray())
            {
                string? name = a.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
                string? url = a.TryGetProperty("browser_download_url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() : null;
                if (name == "SMass-Setup.exe" && IsGithubUrl(url)) { setup = url!; break; }
            }
        return new Release(tag!.Trim(), ver, page, setup);
    }

    /// <summary>So bản mới nhất (đã đọc) với bản đang chạy.</summary>
    public static Result Compare(Release? latest, string current)
    {
        if (latest == null) return new Result(Kind.Error, null, Loc.T("Chưa có bản phát hành nào để so (hoặc bản mới nhất chưa đọc được)."));
        return IsNewer(latest.Tag, current)
            ? new Result(Kind.Newer, latest, Loc.TF("Có bản mới {0} (đang dùng {1}).", latest.Tag, current))
            : new Result(Kind.UpToDate, latest, Loc.TF("Đang dùng bản mới nhất ({0}).", current));
    }

    /// <summary>Hỏi GitHub bản phát hành mới nhất. Lỗi mạng chỉ trả về Kind.Error kèm câu tiếng Việt, không ném lỗi.</summary>
    public static async Task<Result> CheckAsync()
    {
        try
        {
            using var res = await Http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest");
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound)
                return new Result(Kind.Error, null, Loc.T("Chưa có bản phát hành nào trên GitHub (hoặc kho đang ở chế độ riêng tư)."));
            if (res.StatusCode == System.Net.HttpStatusCode.Forbidden || (int)res.StatusCode == 429)
                return new Result(Kind.Error, null, Loc.T("GitHub tạm từ chối vì hỏi quá nhiều lần. Thử lại sau ít phút."));
            if (!res.IsSuccessStatusCode)
                return new Result(Kind.Error, null, Loc.TF("GitHub trả lỗi {0}. Thử lại sau.", (int)res.StatusCode));
            return Compare(ParseRelease(await res.Content.ReadAsStringAsync()), Current);
        }
        catch (TaskCanceledException) { return new Result(Kind.Error, null, Loc.T("Quá thời gian chờ GitHub. Kiểm tra mạng rồi thử lại.")); }
        catch (HttpRequestException ex) { Logger.Info("Kiểm tra bản mới: không nối được mạng: " + ex.Message); return new Result(Kind.Error, null, Loc.T("Không nối được Internet nên chưa kiểm tra được. App vẫn dùng bình thường.")); }
        catch (Exception ex) { Logger.Error("Kiểm tra bản mới lỗi", ex); return new Result(Kind.Error, null, Loc.T("Không đọc được thông tin bản mới: ") + ex.Message); }
    }

    /// <summary>Có nên tự kiểm tra lúc mở app không: bật tự kiểm, chưa kiểm trong 20 giờ qua, và KHÔNG đang trong giờ lễ.</summary>
    public static bool ShouldAutoCheck(bool autoOn, string lastCheckUtc, DateTime nowUtc, bool serviceActive)
    {
        if (!autoOn || serviceActive) return false;
        if (DateTime.TryParse(lastCheckUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var last))
        {
            var ago = nowUtc - last.ToUniversalTime();
            if (ago >= TimeSpan.Zero && ago < AutoEvery) return false;   // đồng hồ máy chạy lùi (ago < 0) thì cứ kiểm
        }
        return true;
    }

    /// <summary>Có nên báo "có bản mới" ra màn hình không: bản mới hơn, người dùng chưa chọn bỏ qua bản đó, và không đang trong giờ lễ.</summary>
    public static bool ShouldNotify(Result r, string skippedTag, bool serviceActive)
        => r.Kind == Kind.Newer && r.Release != null && !serviceActive
           && !string.Equals(r.Release.Tag, skippedTag, StringComparison.OrdinalIgnoreCase);

    /// <summary>Mở trang tải bằng trình duyệt mặc định (chỉ nhận địa chỉ https://github.com/...).</summary>
    public static bool OpenPage(string url)
    {
        if (!IsGithubUrl(url)) return false;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); return true; }
        catch (Exception ex) { Logger.Error("Mở trang tải bản mới lỗi", ex); return false; }
    }

    /// <summary>Phép thử thuần tính toán cho --smoke và nút "Kiểm tra cơ sở dữ liệu". Rỗng = đạt.</summary>
    public static string SelfTest()
    {
        var bad = new List<string>();
        void Eq(string name, bool ok) { if (!ok) bad.Add(name); }

        Eq("v0.3.58 > 0.3.57", IsNewer("v0.3.58", "0.3.57"));
        Eq("0.3.57 không mới hơn chính nó", !IsNewer("v0.3.57", "0.3.57"));
        Eq("0.3.9 < 0.3.10 (so số, không so chữ)", IsNewer("v0.3.10", "0.3.9"));
        Eq("0.4.1 > 0.3.99", IsNewer("v0.4.1", "0.3.99"));
        Eq("bản cũ hơn không báo", !IsNewer("v0.3.50", "0.3.57"));
        Eq("thẻ rác không báo", !IsNewer("abc", "0.3.57") && !IsNewer(null, "0.3.57") && !IsNewer("", "0.3.57") && !IsNewer("v1..2", "0.3.57"));
        Eq("thẻ có hậu tố", ParseVersion("v1.2.3-beta") == new Version(1, 2, 3));

        const string json = "{\"tag_name\":\"v0.3.60\",\"draft\":false,\"prerelease\":false,\"html_url\":\"https://github.com/tminhanhpro/SMass/releases/tag/v0.3.60\","
            + "\"assets\":[{\"name\":\"SMass.exe\",\"browser_download_url\":\"https://github.com/x/SMass.exe\"},{\"name\":\"SMass-Setup.exe\",\"browser_download_url\":\"https://github.com/x/SMass-Setup.exe\"}]}";
        var rel = ParseRelease(json);
        Eq("đọc bản phát hành", rel != null && rel.Tag == "v0.3.60" && rel.SetupUrl.EndsWith("SMass-Setup.exe") && rel.PageUrl.Contains("/tag/v0.3.60"));
        Eq("bản nháp bị bỏ", ParseRelease("{\"tag_name\":\"v9.9.9\",\"draft\":true}") == null);
        Eq("bản thử bị bỏ", ParseRelease("{\"tag_name\":\"v9.9.9\",\"prerelease\":true}") == null);
        var evil = ParseRelease("{\"tag_name\":\"v9.9.9\",\"html_url\":\"https://evil.example/x\",\"assets\":[{\"name\":\"SMass-Setup.exe\",\"browser_download_url\":\"https://evil.example/s.exe\"}]}");
        Eq("địa chỉ lạ bị thay bằng trang chính thức", evil != null && evil.PageUrl.StartsWith("https://github.com/") && evil.SetupUrl == "");
        Eq("không mở link lạ", !OpenPage("https://evil.example/x") && !OpenPage("file:///C:/Windows/notepad.exe"));
        Eq("so sánh: có bản mới", Compare(rel, "0.3.57").Kind == Kind.Newer && Compare(rel, "0.3.60").Kind == Kind.UpToDate && Compare(null, "0.3.57").Kind == Kind.Error);

        var now = new DateTime(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc);
        Eq("giờ lễ không tự kiểm", !ShouldAutoCheck(true, "", now, true));
        Eq("tắt tự kiểm", !ShouldAutoCheck(false, "", now, false));
        Eq("chưa từng kiểm thì kiểm", ShouldAutoCheck(true, "", now, false));
        Eq("mới kiểm 1 giờ trước thì chưa kiểm", !ShouldAutoCheck(true, now.AddHours(-1).ToString("o"), now, false));
        Eq("kiểm 21 giờ trước thì kiểm", ShouldAutoCheck(true, now.AddHours(-21).ToString("o"), now, false));
        Eq("đồng hồ lùi thì kiểm", ShouldAutoCheck(true, now.AddHours(5).ToString("o"), now, false));
        Eq("báo khi có bản mới", ShouldNotify(Compare(rel, "0.3.57"), "", false));
        Eq("giờ lễ không báo", !ShouldNotify(Compare(rel, "0.3.57"), "", true));
        Eq("bản đã bỏ qua không báo", !ShouldNotify(Compare(rel, "0.3.57"), "v0.3.60", false));
        Eq("bản mới hơn bản đã bỏ qua thì báo", ShouldNotify(Compare(ParseRelease(json.Replace("v0.3.60", "v0.3.61")), "0.3.57"), "v0.3.60", false));
        return string.Join("; ", bad);
    }
}
