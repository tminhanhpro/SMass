using System.Diagnostics;

namespace TrinhChieu.Services;

/// <summary>9.5: máy yếu. Ba việc, đều chỉ để buổi chiếu trong nhà thờ không bao giờ bị livestream làm giật:
///  1. <see cref="Before"/>: TRƯỚC khi phát, đoán máy có yếu không (mã hoá bằng CPU, ít nhân) và khuyên 720p.
///  2. <see cref="Monitor"/>: TRONG khi phát, đo tốc độ mã hoá thật; chậm kéo dài thì báo hạ 720p (1080p) hoặc cảnh báo (đã 720p).
///  3. <see cref="LowerPriority"/>: tiến trình FFmpeg luôn chạy ưu tiên THẤP hơn app và PowerPoint, nên máy bận thì livestream nhường, màn chiếu không nhường.
/// Lớp này chỉ tính toán (trừ <see cref="LowerPriority"/>); việc hạ chất lượng thật nằm ở <see cref="LiveStreamer"/>.</summary>
public static class LiveLoad
{
    public enum Verdict { Fine, Warn, Lower }

    /// <param name="Sig">Dấu của máy này (bộ mã hoá + số nhân). Người dùng đã được báo ở dấu này rồi mà vẫn chọn 1080p thì lần sau chỉ nhắc, không tự hạ nữa.</param>
    /// <param name="Message">Lời giải thích ngắn bằng tiếng Việt, \"\" khi Fine.</param>
    /// <param name="KeepMessage">Lời nhắc khi người dùng vẫn giữ 1080p dù máy yếu (dùng khi <see cref="Verdict.Lower"/> nhưng đã báo rồi).</param>
    public sealed record Advice(Verdict Verdict, string Sig, string Message, string KeepMessage);

    public static string Signature(string encoder, int cores) =>
        (LiveStream.IsHardware(encoder) ? "card" : "cpu") + "/" + Math.Max(1, cores);

    /// <summary>Đoán máy có theo kịp không. <paramref name="cores"/> là số nhân logic (<c>Environment.ProcessorCount</c>).
    /// Mã hoá bằng card: nhẹ, chỉ nhắc khi máy chỉ có 1 đến 2 nhân vì phần ghép hình vẫn chạy bằng CPU.
    /// Mã hoá bằng CPU (libx264): 1080p cần máy mạnh; từ 4 nhân trở xuống thì tự chọn 720p, dưới 8 nhân thì chỉ nhắc.</summary>
    public static Advice Before(int quality, string encoder, int cores)
    {
        cores = Math.Max(1, cores);
        string sig = Signature(encoder, cores);
        bool hw = LiveStream.IsHardware(encoder);
        bool q1080 = LiveStream.NormalizeQuality(quality) == 1080;
        if (hw)
        {
            if (cores <= 2 && q1080)
                return new(Verdict.Warn, sig, Loc.TF("Máy chỉ có {0} nhân CPU: card lo việc mã hoá nhưng CPU vẫn phải ghép hình. Nếu thấy giật, chọn 720p. App sẽ tự hạ 720p nếu không theo kịp.", cores), "");
            return new(Verdict.Fine, sig, "", "");
        }
        if (q1080)
        {
            if (cores <= 4)
                return new(Verdict.Lower, sig,
                    Loc.TF("Máy này mã hoá bằng CPU và chỉ có {0} nhân nên 1080p dễ giật. Đã chọn 720p cho lần phát này. Muốn thử 1080p: chọn lại 1080p rồi bấm Bắt đầu một lần nữa (nếu giật app sẽ tự hạ 720p).", cores),
                    Loc.TF("Máy yếu (CPU {0} nhân, không có card mã hoá): 1080p có thể giật. Nếu máy không theo kịp, app sẽ tự hạ xuống 720p.", cores));
            if (cores < 8)
                return new(Verdict.Warn, sig, Loc.TF("Máy mã hoá bằng CPU ({0} nhân): 1080p có thể giật. Nếu máy không theo kịp, app sẽ tự hạ xuống 720p.", cores), "");
            return new(Verdict.Fine, sig, "", "");
        }
        if (cores <= 2)
            return new(Verdict.Warn, sig, Loc.TF("Máy chỉ có {0} nhân CPU và không có card mã hoá: 720p vẫn có thể giật. Đóng bớt phần mềm khác khi phát, hoặc dùng máy có card NVIDIA, Intel, AMD.", cores), "");
        return new(Verdict.Fine, sig, "", "");
    }

    // ---------------------------------------------------------------- đo trong lúc phát

    /// <summary>Ngưỡng của bộ đo. Giá trị mặc định dùng thật; phép thử đưa ngưỡng khác (qua <see cref="LiveStream.Hooks.LoadLimits"/>) để không phải làm máy quá tải thật.</summary>
    public sealed record Limits(
        double WarmupSeconds = 15,       // GIỜ THẬT kể từ mẫu đầu của mỗi lần FFmpeg chạy: lúc này đang mở máy quay, kết nối, ra khung chính đầu tiên, chưa ổn định nên không đo
        double WindowSeconds = 10,       // đo tốc độ trung bình trong cửa sổ này (làm phẳng sai số của số liệu 2 giây một lần)
        double LowSpeed = 0.90,          // dưới mức này (1,00 = đúng thời gian thực) là chậm
        double DropPerSecond = 3,        // rơi từ chừng này khung/giây (10% của 30) là chậm
        double TriggerSeconds = 6,       // chậm liên tục chừng này (sau khi cửa sổ đã đầy) thì mới hành động
        double WarnEverySeconds = 300);  // đã 720p mà vẫn chậm: nhắc tối đa mỗi 5 phút

    public enum Action { None, Lower, Warn }

    /// <summary>Theo dõi số liệu <c>-progress</c> của FFmpeg. Dùng TỐC ĐỘ TỨC THỜI (chênh lệch thời gian phát chia chênh lệch giờ thật), không dùng <c>speed=</c>
    /// của FFmpeg vì đó là trung bình từ đầu buổi: chậm một lúc rồi nhanh lại thì nó vẫn thấp mãi. Gọi từ MỘT luồng (luồng đọc tiến độ).</summary>
    public sealed class Monitor
    {
        readonly Limits _l;
        readonly Queue<(long Ms, double Sec, int Drop)> _w = new();
        double _badFor;          // giây đã chậm liên tục
        long _lastEvalMs = -1;
        long _startMs = -1;      // giờ thật của mẫu đầu tiên sau Reset
        long _warnedAtMs = long.MinValue;

        /// <summary>Tốc độ tức thời đo gần nhất trong cửa sổ (để hiện và để thử); 0 nếu chưa đo.</summary>
        public double WindowSpeed { get; private set; }

        public Monitor(Limits? limits = null) { _l = limits ?? new Limits(); }

        /// <summary>Gọi khi FFmpeg mới chạy (lần đầu, nối lại, vừa đổi chất lượng): đo lại từ đầu. Giữ mốc lần nhắc cuối để không nhắc dồn.</summary>
        public void Reset() { _w.Clear(); _badFor = 0; _lastEvalMs = -1; _startMs = -1; WindowSpeed = 0; }

        /// <param name="seconds">thời gian phát (out_time) của FFmpeg</param>
        /// <param name="dropped">số khung rơi tích luỹ</param>
        /// <param name="nowMs">đồng hồ đơn điệu, mili giây (vd Environment.TickCount64)</param>
        /// <param name="quality">chất lượng đang phát: 1080 hoặc 720</param>
        public Action Feed(double seconds, int dropped, long nowMs, int quality)
        {
            // thời gian phát lùi (FFmpeg mới chạy mà chưa Reset): bắt đầu lại, kể cả thời gian khởi động
            if (_w.Count > 0 && seconds < _w.Last().Sec) { Reset(); }
            if (_startMs < 0) _startMs = nowMs;
            if (nowMs - _startMs < _l.WarmupSeconds * 1000) { _w.Clear(); _badFor = 0; _lastEvalMs = -1; return Action.None; }
            _w.Enqueue((nowMs, seconds, dropped));
            while (_w.Count > 2 && nowMs - _w.Peek().Ms > (_l.WindowSeconds + 1) * 1000) _w.Dequeue();
            var first = _w.Peek();
            double span = (nowMs - first.Ms) / 1000.0;
            if (span < _l.WindowSeconds * 0.8) return Action.None;   // cửa sổ chưa đầy
            double speed = (seconds - first.Sec) / span;
            double dropRate = (dropped - first.Drop) / span;
            WindowSpeed = speed;
            bool bad = speed < _l.LowSpeed || dropRate >= _l.DropPerSecond;
            double dt = _lastEvalMs < 0 ? 0 : Math.Min(10, (nowMs - _lastEvalMs) / 1000.0);
            _lastEvalMs = nowMs;
            _badFor = bad ? _badFor + dt : 0;
            if (_badFor < _l.TriggerSeconds) return Action.None;
            _badFor = 0;
            if (LiveStream.NormalizeQuality(quality) == 1080) return Action.Lower;
            if (_warnedAtMs != long.MinValue && nowMs - _warnedAtMs < _l.WarnEverySeconds * 1000) return Action.None;
            _warnedAtMs = nowMs;
            return Action.Warn;
        }
    }

    // ---------------------------------------------------------------- lời báo

    public static string LoweredMessage =>
        Loc.T("Máy (hoặc đường truyền) không theo kịp ở 1080p nên app đã tự hạ xuống 720p; luồng nối lại trong vài giây. Màn chiếu trong nhà thờ không bị ảnh hưởng. Lần sau sẽ chọn sẵn 720p.");

    public static string StillSlowMessage =>
        Loc.T("Đã ở 720p mà máy vẫn chưa theo kịp, hình phát có thể giật. Đóng bớt phần mềm khác, kiểm tra mạng, hoặc dùng máy có card mã hoá (NVIDIA, Intel, AMD). Màn chiếu trong nhà thờ vẫn được ưu tiên.");

    // ---------------------------------------------------------------- ưu tiên

    /// <summary>Cho tiến trình (FFmpeg) chạy ưu tiên thấp hơn bình thường: máy bận thì Windows cho app và PowerPoint chạy trước.
    /// Không được (đã thoát, không đủ quyền) thì bỏ qua, không ảnh hưởng gì khác. Trả về true nếu đã đặt được.</summary>
    public static bool LowerPriority(Process p)
    {
        try { p.PriorityClass = ProcessPriorityClass.BelowNormal; return true; }
        catch (Exception ex) { Logger.Info("Không hạ được mức ưu tiên của FFmpeg: " + ex.Message); return false; }
    }
}
