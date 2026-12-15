namespace TrinhChieu.Services;

/// <summary>9.4a: quyết định có nên tự nối lại khi luồng phát bị ngắt giữa buổi, và chờ bao lâu. Chỉ tính toán (dễ thử, không cần FFmpeg).
///
/// Nguyên tắc:
///  - Chỉ nối lại khi đã từng lên sóng trong lần Bắt đầu này. Chưa lên sóng được mà lỗi (sai khoá, sai địa chỉ, mất mạng ngay từ đầu) thì báo ngay cho người bấm,
///    vì họ đang nhìn màn hình và cần biết lý do chứ không cần chờ.
///  - Lỗi do khoá luồng bị từ chối hoặc cấu hình sai (<see cref="Kind.Fatal"/>) thì không thử lại: thử bao nhiêu lần cũng vậy, lại còn có thể làm
///    máy chủ khoá tạm thời.
///  - Chờ tăng dần 2, 4, 8, 15, 30 giây rồi giữ 30 giây: mạng nhà thờ rớt thường là vài giây đến vài phút.
///  - Đếm số lần thử liên tiếp; phát ổn định từ 60 giây trở lên thì đếm lại từ đầu (rớt mạng lần sau là chuyện mới).
///  - Quá <see cref="MaxAttempts"/> lần liên tiếp (khoảng 15 phút) thì thôi, báo lỗi.</summary>
public static class LiveRecover
{
    public enum Kind
    {
        /// <summary>Mạng rớt, máy chủ ngắt, hết thời gian chờ: đáng thử lại.</summary>
        Network,
        /// <summary>Máy quay hoặc micro mất tín hiệu (rút dây, app khác chiếm): đáng thử lại vì có thể cắm lại.</summary>
        Device,
        /// <summary>Không rõ nguyên nhân: thử lại, nhưng ít kiên nhẫn hơn.</summary>
        Unknown,
        /// <summary>Khoá luồng bị từ chối, cấu hình sai: thử lại vô ích.</summary>
        Fatal,
    }

    public const int MaxAttempts = 30;
    /// <summary>Với lỗi không rõ nguyên nhân chỉ thử tối đa chừng này lần liên tiếp.</summary>
    public const int MaxUnknownAttempts = 5;
    /// <summary>Phát liên tục ít nhất chừng này giây thì coi là ổn định: đếm lại số lần thử.</summary>
    public static readonly TimeSpan StableAfter = TimeSpan.FromSeconds(60);

    static readonly int[] DelaysSeconds = { 2, 4, 8, 15, 30 };

    /// <summary>Số giây chờ trước lần thử thứ <paramref name="attempt"/> (tính từ 1).</summary>
    public static int DelaySeconds(int attempt) =>
        DelaysSeconds[Math.Clamp(attempt, 1, DelaysSeconds.Length) - 1];

    /// <summary>Phân loại lỗi từ phần cuối nhật ký FFmpeg (đã che khoá).</summary>
    public static Kind Classify(string log)
    {
        string l = (log ?? "").ToLowerInvariant();
        // khoá, quyền, cấu hình: thử lại vô ích
        if (l.Contains("403") || l.Contains("forbidden") || l.Contains("authentication") || l.Contains("publish") && l.Contains("denied")
            || l.Contains("netstream.publish.badname") || l.Contains("badname") || l.Contains("rtmp_publish")
            || l.Contains("unknown encoder") || l.Contains("encoder not found") || l.Contains("error setting option") || l.Contains("unable to parse option value"))
            return Kind.Fatal;
        if (l.Contains("certificate") || l.Contains("sec_e_untrusted_root") || l.Contains("unable to get local issuer") || l.Contains("ssl") && l.Contains("verif"))
            return Kind.Fatal;
        // máy quay / micro
        if (l.Contains("dshow") || l.Contains("could not find video device") || l.Contains("could not find audio device") || l.Contains("could not run graph")
            || l.Contains("device or resource busy") || l.Contains("video=") || l.Contains("audio=") || l.Contains("rtsp") && l.Contains("timed out")
            || l.Contains("401 unauthorized") && l.Contains("rtsp"))
            return Kind.Device;
        // mạng
        if (l.Contains("broken pipe") || l.Contains("connection reset") || l.Contains("connection refused") || l.Contains("connection timed out")
            || l.Contains("timed out") || l.Contains("network is unreachable") || l.Contains("no route to host") || l.Contains("could not resolve")
            || l.Contains("name or service not known") || l.Contains("failed to resolve") || l.Contains("nodename nor servname")
            || l.Contains("error writing trailer") || l.Contains("io error") || l.Contains("i/o error") || l.Contains("end of file")
            || l.Contains("server returned 5") || l.Contains("rtmp_write") || l.Contains("error in the push function") || l.Contains("socket"))
            return Kind.Network;
        return Kind.Unknown;
    }

    public sealed record Decision(bool Retry, int Attempt, int DelaySeconds, string Why);

    /// <summary>Quyết định sau khi một lần chạy FFmpeg kết thúc (không phải do người dùng dừng).</summary>
    /// <param name="everLive">trong lần Bắt đầu này đã từng lên sóng chưa.</param>
    /// <param name="attemptsSoFar">số lần thử lại liên tiếp đã dùng (0 nếu đây là lần đứt đầu tiên).</param>
    /// <param name="liveFor">lần chạy vừa rồi đã phát được bao lâu (0 nếu chưa lên sóng).</param>
    public static Decision Decide(string log, bool everLive, int attemptsSoFar, TimeSpan liveFor)
    {
        if (!everLive) return new Decision(false, attemptsSoFar, 0, Loc.T("Chưa từng lên sóng: báo lỗi ngay."));
        var k = Classify(log);
        if (k == Kind.Fatal) return new Decision(false, attemptsSoFar, 0, Loc.T("Lỗi không thử lại được (khoá luồng hoặc cấu hình)."));
        int used = liveFor >= StableAfter ? 0 : attemptsSoFar;
        int next = used + 1;
        int cap = k == Kind.Unknown ? MaxUnknownAttempts : MaxAttempts;
        if (next > cap) return new Decision(false, used, 0, Loc.TF("Đã thử nối lại {0} lần liên tiếp mà không được.", used));
        return new Decision(true, next, DelaySeconds(next), k switch { Kind.Network => Loc.T("Mạng bị ngắt."), Kind.Device => Loc.T("Mất tín hiệu máy quay hoặc micro."), _ => Loc.T("Luồng phát bị ngắt.") });
    }

    /// <summary>Câu hiện cho người dùng trong lúc chờ nối lại.</summary>
    public static string WaitMessage(Decision d, int totalReconnects) =>
        d.Why + Loc.TF(" Tự nối lại sau {0} giây (lần {1}", d.DelaySeconds, d.Attempt) + (totalReconnects > 0 ? Loc.TF(", đã nối lại {0} lần trong buổi này", totalReconnects) : "") + ").";
}
