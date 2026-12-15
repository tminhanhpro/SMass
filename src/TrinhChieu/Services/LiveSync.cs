using System.Globalization;

namespace TrinhChieu.Services;

/// <summary>9.4c: đo lệch tiếng/hình bằng tiếng vỗ tay. Thu một đoạn ngắn bằng đúng máy quay và micro sẽ phát, tìm thời điểm tiếng vỗ,
/// đưa ra các khung hình quanh đó để người dùng chỉ khung hai tay vừa chạm nhau. Chênh lệch = lúc THẤY trừ lúc NGHE; số đó là thời gian phải làm
/// trễ tiếng khi phát (<see cref="LiveSetup.Config.AudioDelayMs"/>). Số âm: hình tới trước tiếng, phải cho tiếng sớm lên.</summary>
public static class LiveSync
{
    public const int MaxDelayMs = 2000;
    public const int FrameRate = 30;
    const int SampleRate = 8000;
    const int CaptureSeconds = 12;

    public static int Clamp(int ms) => Math.Clamp(ms, -MaxDelayMs, MaxDelayMs);

    public static int DelayMs(double seenSeconds, double heardSeconds) => Clamp((int)Math.Round((seenSeconds - heardSeconds) * 1000));

    public sealed record Frame(double Seconds, string Path);
    public sealed record Result(string Error, double Heard, Frame[] Frames);

    static string S(double v) => v.ToString("F6", CultureInfo.InvariantCulture);

    /// <summary>"" nếu đo được: cần có cả máy quay và micro (hoặc tiếng từ điện thoại).</summary>
    public static string CanMeasure(LiveSetup.Config c, LiveStream.Hooks? h = null)
    {
        if (h?.CameraInput == null && !LiveSetup.HasVideo(c)) return Loc.T("Chưa chọn máy quay nên không có gì để đo.");
        if (h?.AudioInput == null && c.AudioName.Length == 0 && c.AudioAlt.Length == 0 && !(c.NetAudio && c.NetUrl.Length > 0))
            return Loc.T("Chưa chọn micro nên không có gì để đo.");
        return "";
    }

    /// <summary>Lệnh thu: cùng cách đóng dấu thời gian (đồng hồ máy) như lúc phát, chưa bù gì.</summary>
    public static string[] CaptureArgs(LiveSetup.Config c, double t0, string outFile, LiveStream.Hooks? h = null)
    {
        var a = new List<string> { "-hide_banner", "-y", "-loglevel", "error", "-copyts", "-use_wallclock_as_timestamps", "1" };
        a.AddRange(h?.CameraInput ?? LiveSetup.VideoInputArgs(c));
        int audioIn = 0;
        if (h?.AudioInput != null || c.AudioName.Length > 0 || c.AudioAlt.Length > 0)
        {
            a.AddRange(new[] { "-thread_queue_size", "1024", "-use_wallclock_as_timestamps", "1" });
            a.AddRange(h?.AudioInput ?? new[] { "-f", "dshow", "-audio_buffer_size", "50", "-i", LiveSetup.DshowArg("audio", c.AudioName, c.AudioAlt) });
            audioIn = 1;
        }
        a.AddRange(new[] { "-map", "0:v", "-map", audioIn.ToString(CultureInfo.InvariantCulture) + ":a",
            "-vf", $"setpts=PTS-{S(t0)}/TB,scale=480:-2", "-af", $"asetpts=PTS-{S(t0)}/TB",
            "-c:v", "mjpeg", "-q:v", "5", "-c:a", "pcm_s16le", "-t", CaptureSeconds.ToString(CultureInfo.InvariantCulture), outFile });
        return a.ToArray();
    }

    /// <summary>Tìm lúc tiếng vỗ bắt đầu (giây) trong PCM 16 bit một kênh; null nếu không có tiếng nào nổi hẳn lên so với nền.</summary>
    public static double? FindClap(byte[] pcm, int sampleRate)
    {
        int n = pcm.Length / 2;
        if (n < sampleRate / 10) return null;
        int peak = 0; double sum = 0;
        for (int i = 0; i < n; i++)
        {
            int v = Math.Abs((int)BitConverter.ToInt16(pcm, i * 2));
            if (v > peak) peak = v;
            sum += (double)v * v;
        }
        double rms = Math.Sqrt(sum / n);
        if (peak < 3000 || peak < rms * 5) return null;
        for (int i = 0; i < n; i++)
            if (Math.Abs((int)BitConverter.ToInt16(pcm, i * 2)) >= peak / 2) return i / (double)sampleRate;
        return null;
    }

    /// <summary>Thu rồi phân tích. Chạy trên luồng nền (khoảng 15 giây). Khung hình ghi vào <paramref name="workDir"/>, nơi gọi tự xoá.</summary>
    public static Result Measure(string exe, LiveSetup.Config cfg, string workDir, LiveStream.Hooks? h = null)
    {
        Result Fail(string why) => new(why, 0, Array.Empty<Frame>());
        string no = CanMeasure(cfg, h);
        if (no.Length > 0) return Fail(no);
        try
        {
            Directory.CreateDirectory(workDir);
            string clip = Path.Combine(workDir, "do.mkv"), pcm = Path.Combine(workDir, "do.pcm");
            double t0 = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            var (log, _) = FfmpegInfo.RunArgsWithCode(exe, CaptureArgs(cfg, t0, clip, h), (CaptureSeconds + 20) * 1000);
            if (!File.Exists(clip) || new FileInfo(clip).Length < 10000)
                return Fail(LiveSetup.ExplainError(LiveStream.Redact(log, cfg.NetUrl), "máy quay hoặc micro"));
            FfmpegInfo.RunArgsWithCode(exe, new[] { "-hide_banner", "-loglevel", "error", "-y", "-i", clip, "-map", "0:a",
                "-af", "aresample=async=1:first_pts=0", "-ac", "1", "-ar", SampleRate.ToString(CultureInfo.InvariantCulture), "-f", "s16le", pcm }, 30000);
            double? heard = File.Exists(pcm) ? FindClap(File.ReadAllBytes(pcm), SampleRate) : null;
            if (heard is not double at) return Fail(Loc.T("Không nghe thấy tiếng vỗ tay nổi rõ. Vỗ một cái thật to gần micro rồi đo lại."));
            // khung hình từ 0,7 giây trước tới 0,7 giây sau tiếng vỗ
            int first = Math.Max(0, (int)((at - 0.7) * FrameRate)), last = (int)((at + 0.7) * FrameRate);
            FfmpegInfo.RunArgsWithCode(exe, new[] { "-hide_banner", "-loglevel", "error", "-y", "-i", clip, "-map", "0:v",
                "-vf", $"fps={FrameRate}:start_time=0,select='between(n,{first},{last})'", "-fps_mode", "vfr", Path.Combine(workDir, "k%03d.png") }, 30000);
            var frames = Directory.GetFiles(workDir, "k*.png").OrderBy(x => x, StringComparer.Ordinal)
                .Select((p, i) => new Frame((first + i) / (double)FrameRate, p)).ToArray();
            if (frames.Length == 0) return Fail(Loc.T("Máy quay không có hình ở đúng lúc vỗ tay. Đo lại."));
            return new Result("", at, frames);
        }
        catch (Exception ex) { Logger.Error("Đo lệch tiếng/hình lỗi", ex); return Fail(Loc.T("Đo không được. Chi tiết đã ghi vào nhật ký.")); }
    }
}
