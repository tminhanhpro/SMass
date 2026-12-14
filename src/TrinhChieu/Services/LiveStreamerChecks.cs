namespace TrinhChieu.Services;

/// <summary>9.3b: phép thử cho --smoke của bộ phát, KHÔNG cần FFmpeg hay mạng (phần chạy FFmpeg thật đã thử ngoài app, xem README).</summary>
public static class LiveStreamerChecks
{
    public static string Run()
    {
        var st = LiveStreamer.ParseProgress(new[] { "frame=90", "fps=30.00", "bitrate=2500.5kbits/s", "out_time_us=3000000", "drop_frames=1", "speed=1.00x", "progress=continue" });
        if (st == null || Math.Abs(st.Seconds - 3) > 1e-6 || Math.Abs(st.Kbps - 2500.5) > 1e-6 || st.Dropped != 1) return "đọc tiến độ sai";
        if (LiveStreamer.ParseProgress(new[] { "out_time_us=N/A", "bitrate=N/A", "progress=continue" }) != null) return "khối chưa có thời gian phải bỏ qua";
        if (LiveStreamer.EncoderLabel("h264_nvenc") != "card NVIDIA" || LiveStreamer.EncoderLabel("libx264") != "CPU") return "tên bộ mã hoá sai";
        using var s = new LiveStreamer("ffmpeg-khong-co-that");
        if (s.Current != LiveStreamer.State.Idle || s.IsRunning) return "bộ phát mới phải ở trạng thái Idle";
        var cfg = new LiveSetup.Config { StreamUrl = "rtmps://a.rtmps.youtube.com:443/live2" };   // thiếu khoá
        if (!s.Start(cfg, "libx264", null).StartsWith("Chưa có khoá luồng")) return "thiếu khoá phải bị từ chối trước khi chạy";
        if (s.Current != LiveStreamer.State.Idle) return "từ chối rồi mà trạng thái đổi";
        s.Stop(100);   // dừng khi chưa chạy: không lỗi, không treo
        s.SetSlide(null); s.SetLayout(LiveLayout.Mode.Camera);   // đổi lúc chưa phát: không lỗi
        if (s.Layout != LiveLayout.Mode.Slide) return "không máy quay mà bố cục phải là toàn slide, đang là " + s.Layout;
        // 9.3c: bộ phát dùng chung của app
        SelfLive.Show("khong-co.png");   // chưa phát: chỉ nhớ slide, không lỗi
        if (SelfLive.IsRunning || SelfLive.State != LiveStreamer.State.Idle) return "SelfLive mới phải ở Idle";
        string e = SelfLive.Start("ffmpeg-khong-co-that", "libx264", new LiveSetup.Config { StreamUrl = "rtmps://a.rtmps.youtube.com:443/live2" });
        if (!e.StartsWith("Chưa có khoá luồng")) return "SelfLive.Start thiếu khoá phải bị từ chối, nhận: " + e;
        SelfLive.SetLayout(LiveLayout.Mode.Camera, 30);   // chưa phát: không làm gì, không lỗi
        SelfLive.Shutdown();
        string rec = RecordChecks();
        if (rec.Length == 0) rec = SyncChecks();
        if (rec.Length == 0) rec = LoadChecks();
        return rec.Length > 0 ? rec : RecoverChecks();
    }

    /// <summary>9.5: máy yếu (lời khuyên trước khi phát, bộ đo tải với đồng hồ giả, bản sao cấu hình). Không cần FFmpeg.</summary>
    static string LoadChecks()
    {
        // lời khuyên trước khi phát
        var a = LiveLoad.Before(1080, "libx264", 4);
        if (a.Verdict != LiveLoad.Verdict.Lower || a.Sig != "cpu/4" || a.Message.Length == 0 || a.KeepMessage.Length == 0) return "CPU 4 nhân 1080p phải bị khuyên hạ 720p";
        if (LiveLoad.Before(1080, "libx264", 6).Verdict != LiveLoad.Verdict.Warn) return "CPU 6 nhân 1080p phải chỉ nhắc";
        if (LiveLoad.Before(1080, "libx264", 16).Verdict != LiveLoad.Verdict.Fine) return "CPU 16 nhân 1080p phải ổn";
        if (LiveLoad.Before(720, "libx264", 4).Verdict != LiveLoad.Verdict.Fine) return "CPU 4 nhân 720p phải ổn";
        if (LiveLoad.Before(720, "libx264", 2).Verdict != LiveLoad.Verdict.Warn) return "CPU 2 nhân 720p phải nhắc";
        if (LiveLoad.Before(1080, "h264_nvenc", 8).Verdict != LiveLoad.Verdict.Fine) return "card mã hoá, 8 nhân phải ổn";
        if (LiveLoad.Before(1080, "h264_nvenc", 2).Verdict != LiveLoad.Verdict.Warn) return "card mã hoá nhưng 2 nhân phải nhắc";
        if (LiveLoad.Before(1080, "libx264", 0).Sig != "cpu/1") return "số nhân 0 phải coi là 1";
        if (LiveLoad.Signature("h264_amf", 8) != "card/8") return "dấu máy card sai";

        // bộ đo tải: mỗi mẫu cách nhau 2 giây (như -stats_period 2), đồng hồ giả
        string r = LoadRun("khoẻ", 1080, 80, t => 1.0, t => 0, out int fired, out _);
        if (r.Length > 0) return r;
        if (fired >= 0) return "máy khoẻ mà bị báo chậm lúc " + fired + " giây";
        r = LoadRun("chậm trong thời gian khởi động", 1080, 14, t => 0.3, t => 0, out fired, out _);
        if (r.Length > 0) return r;
        if (fired >= 0) return "mười mấy giây đầu (khởi động) không được tính";
        r = LoadRun("quá tải 1080p", 1080, 80, t => t < 16 ? 1.0 : 0.6, t => 0, out fired, out var action);
        if (r.Length > 0) return r;
        if (action != LiveLoad.Action.Lower) return "quá tải ở 1080p phải ra lệnh hạ 720p, nhận " + action;
        if (fired < 24 || fired > 44) return "hạ 720p sau " + fired + " giây, phải khoảng 24 đến 44";
        r = LoadRun("tốc độ nhảy lên xuống nhưng trung bình đủ", 1080, 120, t => (t / 2) % 2 == 0 ? 0.82 : 1.18, t => 0, out fired, out _);
        if (r.Length > 0) return r;
        if (fired >= 0) return "tốc độ dao động quanh 1,00 không được báo chậm (lúc " + fired + " giây)";
        r = LoadRun("rơi khung", 1080, 80, t => 1.0, t => t * 2, out fired, out action);   // 2 khung rơi mỗi giây của buổi phát... nhưng tính theo cửa sổ: xem dưới
        if (r.Length > 0) return r;
        if (fired >= 0) return "rơi 2 khung/giây (dưới ngưỡng 3) không được báo chậm";
        r = LoadRun("rơi nhiều khung", 1080, 80, t => 1.0, t => t * 4, out fired, out action);
        if (r.Length > 0) return r;
        if (action != LiveLoad.Action.Lower) return "rơi 4 khung/giây phải hạ 720p, nhận " + action;
        r = LoadRun("quá tải 720p", 720, 80, t => 0.6, t => 0, out fired, out action);
        if (r.Length > 0) return r;
        if (action != LiveLoad.Action.Warn) return "đã 720p mà quá tải chỉ được cảnh báo, nhận " + action;

        // đã cảnh báo thì không nhắc dồn: trong 5 phút chỉ một lần
        var m = new LiveLoad.Monitor();
        int warns = 0; long ms = 1_000_000;
        for (double t = 0; t <= 290; t += 2, ms += 2000)
            if (m.Feed(t, 0, ms, 720) == LiveLoad.Action.Warn) warns++;
        if (m.Feed(0, 0, ms, 720) != LiveLoad.Action.None) return "mẫu đầu sau khi lùi giờ không được báo";
        if (warns != 0)
        {
            // t chạy 0..290 nhưng tốc độ ở đây là 1,00 (ms tăng 2000 mỗi 2 giây phát): không được cảnh báo
            return "tốc độ 1,00 mà bị cảnh báo " + warns + " lần";
        }
        m = new LiveLoad.Monitor();
        warns = 0; ms = 1_000_000;
        // tốc độ 0,5: giờ thật chạy 2 giây mỗi 1 giây phát. Chạy 700 giây giờ thật.
        for (double t = 0; ms < 1_000_000 + 700_000; t += 1, ms += 2000)
            if (m.Feed(t + 20, 0, ms, 720) == LiveLoad.Action.Warn) warns++;
        if (warns < 2 || warns > 3) return "quá tải kéo dài 700 giây ở 720p phải cảnh báo 2 đến 3 lần (mỗi 5 phút), nhận " + warns;

        // Reset: đo lại từ đầu, kể cả thời gian phát lùi về 0
        m = new LiveLoad.Monitor();
        ms = 0;
        for (double t = 20; t < 60; t += 2, ms += 4000) m.Feed(t, 0, ms, 1080);   // đang chậm dở
        m.Reset();
        if (m.Feed(2, 0, ms + 2000, 1080) != LiveLoad.Action.None || m.WindowSpeed != 0) return "sau Reset phải đo lại từ đầu";

        // bản sao cấu hình: bộ phát hạ Quality trên bản sao, không đụng bản của người gọi
        var cfg = new LiveSetup.Config { StreamUrl = "rtmps://a.rtmps.youtube.com:443/live2", Quality = 1080, WeakNoticeSig = "cpu/4", AudioDelayMs = 120, Record = true };
        cfg.StreamKey = "abcd-efgh";
        var cp = cfg.Copy();
        cp.Quality = 720;
        if (cfg.Quality != 1080) return "Copy phải là bản riêng";
        if (cp.StreamKey != "abcd-efgh" || cp.WeakNoticeSig != "cpu/4" || cp.AudioDelayMs != 120 || !cp.Record || cp.StreamUrl != cfg.StreamUrl) return "Copy làm mất trường";
        using var s = new LiveStreamer("ffmpeg-khong-co-that", new LiveStream.Hooks { LoadLimits = new LiveLoad.Limits(WarmupSeconds: 1) });
        if (s.Lowered) return "bộ phát mới chưa hạ chất lượng";
        return "";
    }

    /// <summary>Chạy bộ đo với đồng hồ giả: mẫu cách nhau 2 giây giờ thật; <paramref name="speedAt"/> cho tốc độ ở giây thứ t (thời gian phát tăng 2×tốc độ mỗi mẫu).
    /// <paramref name="dropAt"/> cho số khung rơi tích luỹ. <paramref name="firedAt"/> = giây giờ thật của lệnh đầu tiên (-1 nếu không có).</summary>
    static string LoadRun(string name, int quality, int seconds, Func<double, double> speedAt, Func<double, double> dropAt, out int firedAt, out LiveLoad.Action first)
    {
        var m = new LiveLoad.Monitor();
        firedAt = -1; first = LiveLoad.Action.None;
        double outTime = 0; long ms = 5_000_000;
        for (int t = 0; t <= seconds; t += 2)
        {
            var act = m.Feed(outTime, (int)dropAt(t), ms, quality);
            if (act != LiveLoad.Action.None && firedAt < 0) { firedAt = t; first = act; }
            outTime += 2 * speedAt(t); ms += 2000;
        }
        return "";
    }

    /// <summary>9.4b: ghi dự phòng (dựng lệnh, lọc nhật ký, dọn file rỗng).</summary>
    static string RecordChecks()
    {
        var cfg = new LiveSetup.Config { StreamUrl = "rtmps://a.rtmps.youtube.com:443/live2", StreamKey = "abcd-efgh-ijkl" };
        var p = LiveStream.BuildArgs(cfg, "libx264", 0, null, "ghi.ts");
        string last = p.Args[^1];
        if (!p.Args.Contains("tee") || !last.Contains("onfail=abort:tls_verify=1]") || !last.EndsWith("|[f=mpegts:onfail=ignore]ghi.ts")) return "lệnh phát kèm ghi sai";
        if (LiveStream.Describe(p).Contains("abcd-efgh")) return "lệnh kèm ghi làm lộ khoá";
        var only = LiveStream.BuildArgs(cfg, "libx264", 0, null, "ghi.ts", recordOnly: true);
        if (only.Args[^1] != "ghi.ts" || only.Args.Any(a => a.Contains("abcd-efgh"))) return "lệnh chỉ ghi không được chứa địa chỉ phát";
        if (LiveStream.TeeEscape("a|b'c") != "a\\|b\\'c") return "thoát ký tự tee sai";
        string clean = LiveRecording.CleanLog("[flv @ 000001403a] SMass-ghi-20261214-140300.ts Broken pipe");
        if (clean.Contains("403") || LiveRecover.Classify(clean) != LiveRecover.Kind.Network) return "lọc nhật ký sai: " + clean;
        string dir = Path.Combine(Path.GetTempPath(), "smass-thu-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            if (LiveRecording.Check(dir).Length > 0) return "thư mục tạm phải ghi được";
            var now = new DateTime(2026, 12, 14, 9, 30, 0);
            string first = LiveRecording.NewName(dir, now), path = Path.Combine(dir, first);
            File.WriteAllBytes(path, Array.Empty<byte>());
            if (LiveRecording.NewName(dir, now) == first) return "tên file ghi bị trùng";
            if (LiveRecording.KeepIfNotEmpty(path) || File.Exists(path)) return "file rỗng phải bị xoá";
            File.WriteAllBytes(path, new byte[LiveRecording.MinBytes]);
            if (!LiveRecording.KeepIfNotEmpty(path) || !File.Exists(path)) return "file có nội dung phải được giữ";
        }
        finally { try { Directory.Delete(dir, true); } catch { /* bỏ */ } }
        return "";
    }

    /// <summary>9.4c: tìm tiếng vỗ, tính độ lệch, bù vào lệnh phát.</summary>
    static string SyncChecks()
    {
        var pcm = new byte[8000 * 2 * 2];                        // 2 giây im lặng ở 8 kHz
        if (LiveSync.FindClap(pcm, 8000) != null) return "im lặng không phải tiếng vỗ";
        for (int i = 12000; i < 12040; i++) BitConverter.TryWriteBytes(pcm.AsSpan(i * 2), (short)20000);
        if (LiveSync.FindClap(pcm, 8000) is not double t || Math.Abs(t - 1.5) > 0.001) return "tìm tiếng vỗ sai";
        if (LiveSync.DelayMs(1.8, 1.5) != 300 || LiveSync.DelayMs(1.4, 1.5) != -100 || LiveSync.Clamp(99999) != LiveSync.MaxDelayMs) return "tính độ lệch sai";
        var cfg = new LiveSetup.Config { AudioName = "Micro", AudioDelayMs = -120 };
        var p = LiveStream.BuildArgs(cfg, "libx264", 0, new LiveStream.Hooks { Target = "x.flv" });
        if (!p.Args.Any(a => a.EndsWith("aresample=async=1000,asetpts=PTS+(-0.120)/TB"))) return "lệnh phát chưa bù độ trễ";
        return "";
    }

    /// <summary>9.4a: quyết định tự nối lại (thuần tính toán).</summary>
    static string RecoverChecks()
    {
        if (LiveRecover.Classify("Error writing trailer: Broken pipe") != LiveRecover.Kind.Network) return "broken pipe phải là lỗi mạng";
        if (LiveRecover.Classify("Connection to tcp://x:443 failed: Connection refused") != LiveRecover.Kind.Network) return "connection refused phải là lỗi mạng";
        if (LiveRecover.Classify("Server returned 403 Forbidden") != LiveRecover.Kind.Fatal) return "403 phải là lỗi không thử lại";
        if (LiveRecover.Classify("NetStream.Publish.BadName") != LiveRecover.Kind.Fatal) return "BadName phải là lỗi không thử lại";
        if (LiveRecover.Classify("certificate verify failed") != LiveRecover.Kind.Fatal) return "lỗi chứng chỉ phải là không thử lại";
        if (LiveRecover.Classify("Could not run graph (sometimes caused by a device already in use) dshow") != LiveRecover.Kind.Device) return "lỗi thiết bị phải nhận ra";
        if (LiveRecover.Classify("something strange") != LiveRecover.Kind.Unknown) return "lỗi lạ phải là Unknown";
        var net = "Broken pipe";
        if (LiveRecover.Decide(net, false, 0, TimeSpan.Zero).Retry) return "chưa từng lên sóng thì không được tự nối lại";
        if (LiveRecover.Decide("403 Forbidden", true, 0, TimeSpan.FromMinutes(5)).Retry) return "khoá bị từ chối thì không được thử lại";
        var d1 = LiveRecover.Decide(net, true, 0, TimeSpan.FromSeconds(10));
        if (!d1.Retry || d1.Attempt != 1 || d1.DelaySeconds != 2) return "lần đầu phải chờ 2 giây, nhận " + d1.DelaySeconds;
        var expect = new[] { 2, 4, 8, 15, 30, 30, 30 };
        int used = 0;
        for (int i = 0; i < expect.Length; i++)
        {
            var d = LiveRecover.Decide(net, true, used, TimeSpan.FromSeconds(1));
            if (!d.Retry || d.DelaySeconds != expect[i]) return $"lần {i + 1} phải chờ {expect[i]} giây, nhận {d.DelaySeconds}";
            used = d.Attempt;
        }
        if (LiveRecover.Decide(net, true, LiveRecover.MaxAttempts, TimeSpan.FromSeconds(1)).Retry) return "quá số lần tối đa mà vẫn thử";
        if (!LiveRecover.Decide(net, true, LiveRecover.MaxAttempts, TimeSpan.FromMinutes(2)).Retry) return "phát ổn định 2 phút thì phải đếm lại từ đầu";
        if (LiveRecover.Decide(net, true, LiveRecover.MaxAttempts, TimeSpan.FromMinutes(2)).Attempt != 1) return "đếm lại phải về lần 1";
        if (LiveRecover.Decide("lạ", true, LiveRecover.MaxUnknownAttempts, TimeSpan.Zero).Retry) return "lỗi lạ chỉ được thử vài lần";
        if (!LiveRecover.WaitMessage(d1, 2).Contains("2 giây") || !LiveRecover.WaitMessage(d1, 2).Contains("2 lần")) return "câu báo chờ nối lại sai";
        return "";
    }
}
