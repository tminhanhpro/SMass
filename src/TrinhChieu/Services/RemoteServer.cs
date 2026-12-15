using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace TrinhChieu.Services;

/// <summary>6.1: máy chủ web nhỏ trong mạng Wi-Fi nội bộ. Dùng TcpListener vì HttpListener trên Windows đòi quyền quản trị.
/// Chỉ trả lời khi đúng mã phiên ngẫu nhiên trong QR.</summary>
public static class RemoteServer
{
    static TcpListener? _listener;
    public static string Token { get; private set; } = NewToken();
    /// <summary>13.4g: mã riêng cho điện thoại "Chỉ xem" (người phụ trách livestream, ca đoàn). Máy vào bằng mã này không bao giờ điều khiển được, dù sửa địa chỉ thế nào.</summary>
    public static string ViewToken { get; private set; } = NewToken();
    public static int Port { get; private set; }
    /// <summary>Lệnh từ điện thoại -> (loại nội dung, nội dung).</summary>
    public static Func<string, Task<(string Type, string Body)>>? Handler;

    static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();

    /// <summary>6.3: đổi mã phiên, mọi điện thoại đang nối bị ngắt.</summary>
    public static void DisconnectAll()
    {
        Token = NewToken();
        ViewToken = NewToken();
        lock (Gate) { Seen.Clear(); Blocked.Clear(); ViewOnly.Clear(); }
    }

    // ---- 13.4: danh sách điện thoại, ngắt riêng từng máy, số thứ tự lệnh ----
    /// <param name="ViewOnly">Máy này chỉ xem, không điều khiển được.</param>
    /// <param name="ByViewCode">Chỉ xem vì vào bằng mã QR chỉ xem (không đổi được từ danh sách, muốn cho điều khiển thì quét mã điều khiển).</param>
    public sealed record PhoneInfo(string Id, string Name, DateTime First, DateTime Last, bool ViewOnly = false, bool ByViewCode = false);

    sealed class Device { public string Name = ""; public DateTime First, Last; public long LastSeq; public bool ViaViewToken; }

    static readonly object Gate = new();
    static readonly Dictionary<string, Device> Seen = new();
    static readonly HashSet<string> Blocked = new();
    static readonly HashSet<string> ViewOnly = new();

    /// <summary>Lệnh chỉ đọc: điện thoại "Chỉ xem" vẫn gọi được. Mọi lệnh khác (kể cả lệnh lạ) bị chặn.</summary>
    public static bool IsReadOnlyCommand(string cmd) => cmd is "page" or "state" or "order" or "stream";

    /// <summary>13.4g: đặt quyền cho một điện thoại đang nối. Máy vào bằng mã chỉ xem thì không đổi được.</summary>
    public static void SetViewOnly(string id, bool viewOnly)
    {
        lock (Gate)
        {
            if (viewOnly) ViewOnly.Add(id); else ViewOnly.Remove(id);
        }
    }

    public static bool IsViewOnly(string id)
    {
        lock (Gate)
            return ViewOnly.Contains(id) || (Seen.TryGetValue(id, out var d) && d.ViaViewToken);
    }

    /// <summary>Điện thoại đã nối trong vòng <paramref name="withinSeconds"/> giây, mới nhất trước.</summary>
    public static List<PhoneInfo> Phones(int withinSeconds = 120)
    {
        lock (Gate)
            return Seen.Where(kv => (DateTime.Now - kv.Value.Last).TotalSeconds <= withinSeconds)
                .OrderByDescending(kv => kv.Value.Last)
                .Select(kv => new PhoneInfo(kv.Key, kv.Value.Name, kv.Value.First, kv.Value.Last,
                    kv.Value.ViaViewToken || ViewOnly.Contains(kv.Key), kv.Value.ViaViewToken)).ToList();
    }

    /// <summary>Ngắt riêng một điện thoại: các lần gọi sau của máy đó bị từ chối cho tới khi đổi mã phiên (quét lại mã QR sau khi bấm "Ngắt mọi điện thoại").</summary>
    public static void Disconnect(string id)
    {
        lock (Gate) { Blocked.Add(id); Seen.Remove(id); ViewOnly.Remove(id); }
    }

    /// <summary>Ghi nhận một lần gọi. Trả false nếu máy này đã bị ngắt. Lệnh có số thứ tự cũ hơn lệnh đã nhận thì <paramref name="stale"/> = true (lệnh trễ do Wi-Fi yếu hoặc gửi lặp).</summary>
    public static bool Touch(string id, string name, string cmd, long seq, out bool stale, bool viaViewToken = false)
    {
        stale = false;
        if (id.Length == 0) return true;   // trang cũ chưa gửi mã máy
        lock (Gate)
        {
            if (Blocked.Contains(id)) return false;
            if (!Seen.TryGetValue(id, out var d))
            {
                if (Seen.Count >= 50) return true;   // không theo dõi vô hạn
                Seen[id] = d = new Device { First = DateTime.Now };
            }
            d.Last = DateTime.Now;
            d.ViaViewToken = viaViewToken;
            if (name.Length > 0) d.Name = name.Length > 40 ? name[..40] : name;
            if (!IsReadOnlyCommand(cmd) && seq > 0)
            {
                if (seq <= d.LastSeq) stale = true; else d.LastSeq = seq;
            }
        }
        return true;
    }

    public static void Start()
    {
        if (_listener != null) return;
        var l = new TcpListener(IPAddress.Any, 8765);
        try { l.Start(); }
        catch (SocketException) { l = new TcpListener(IPAddress.Any, 0); l.Start(); }   // cổng bận thì lấy cổng khác
        _listener = l;
        Port = ((IPEndPoint)l.LocalEndpoint).Port;
        _ = Task.Run(async () =>
        {
            while (true)
            {
                try { var c = await l.AcceptTcpClientAsync(); _ = Task.Run(() => Serve(c)); }
                catch (Exception ex) { Logger.Error("Máy chủ điện thoại dừng", ex); _listener = null; return; }
            }
        });
    }

    /// <summary>Địa chỉ IPv4 trong mạng nội bộ, ưu tiên card có cổng ra (Wi-Fi/LAN thật, không phải card ảo).</summary>
    public static string? LocalIp() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .Select(n => n.GetIPProperties())
        .OrderByDescending(p => p.GatewayAddresses.Count > 0)
        .SelectMany(p => p.UnicastAddresses)
        .Select(a => a.Address)
        .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))?.ToString();

    /// <summary>Thêm "ro":true vào trạng thái JSON để trang điện thoại biết đang ở chế độ chỉ xem.</summary>
    public static string MarkReadOnly(string type, string body)
    {
        if (!type.StartsWith("application/json") || !body.EndsWith("}")) return body;
        return body.Length == 2 ? "{\"ro\":true}" : body[..^1] + ",\"ro\":true}";
    }

    static string SafeUnescape(string v)
    {
        try { return Uri.UnescapeDataString(v); }
        catch (UriFormatException) { return v; }
    }

    // ---- 13.4i: kết nối đẩy (SSE). Máy chủ tự hỏi trạng thái mỗi 0,4 giây và chỉ gửi khi có đổi, nên điện thoại thấy gần như tức thì
    // mà mạng Wi-Fi nhà thờ chỉ có vài byte khi không có gì mới. Lệnh vẫn gửi bằng yêu cầu riêng như cũ. ----
    const int MaxStreams = 12;
    static int _streams;
    public static int StreamCount => Volatile.Read(ref _streams);
    /// <summary>Chu kỳ kiểm tra thay đổi và chu kỳ gửi dòng giữ kết nối (để thử nhanh).</summary>
    public static int StreamPollMs = 400, StreamPingMs = 5000;

    static async Task Stream(TcpClient client, NetworkStream s, string dev, string name, string key, bool viaView)
    {
        if (Interlocked.Increment(ref _streams) > MaxStreams)
        {
            Interlocked.Decrement(ref _streams);
            var no = Encoding.ASCII.GetBytes("HTTP/1.1 503 Service Unavailable\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            using var c0 = new CancellationTokenSource(3000);
            await s.WriteAsync(no, c0.Token);   // trang tự quay về hỏi liên tục
            return;
        }
        try
        {
            client.NoDelay = true;
            using (var c1 = new CancellationTokenSource(5000))
                await s.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream; charset=utf-8\r\nCache-Control: no-store\r\nX-Accel-Buffering: no\r\nConnection: close\r\n\r\n"), c1.Token);
            string last = "";
            var lastWrite = DateTime.Now;
            var lastTouch = DateTime.MinValue;
            while (true)
            {
                if (key != Token && key != ViewToken) return;   // đã đổi mã phiên
                if ((DateTime.Now - lastTouch).TotalSeconds >= 1)
                {
                    if (!Touch(dev, name, "state", 0, out _, viaView)) return;   // bị ngắt
                    lastTouch = DateTime.Now;
                }
                bool ro = viaView || IsViewOnly(dev);
                var (type, body) = await Handler!("state");
                if (ro) body = MarkReadOnly(type, body);
                string frame = "";
                if (body != last) { last = body; frame = "data: " + body.Replace("\r", " ").Replace("\n", " ") + "\n\n"; }
                else if ((DateTime.Now - lastWrite).TotalMilliseconds >= StreamPingMs) frame = "event: ping\ndata: 1\n\n";   // giữ kết nối; điện thoại thấy im quá 14 giây thì tự nối lại
                if (frame.Length > 0)
                {
                    using var cw = new CancellationTokenSource(5000);
                    await s.WriteAsync(Encoding.UTF8.GetBytes(frame), cw.Token);
                    await s.FlushAsync(cw.Token);
                    lastWrite = DateTime.Now;
                }
                await Task.Delay(StreamPollMs);
            }
        }
        finally { Interlocked.Decrement(ref _streams); }
    }

    static async Task Serve(TcpClient client)
    {
        using (client)
        {
            try
            {
                using var cts = new CancellationTokenSource(5000);
                var s = client.GetStream();
                var buf = new byte[8192];
                int len = 0;
                while (len < buf.Length)
                {
                    int n = await s.ReadAsync(buf.AsMemory(len), cts.Token);
                    if (n == 0) break;
                    len += n;
                    if (Encoding.ASCII.GetString(buf, 0, len).Contains("\r\n\r\n")) break;
                }
                var parts = Encoding.ASCII.GetString(buf, 0, len).Split(' ');
                string url = parts.Length > 1 ? parts[1] : "";
                var q = url.Split('?', '&').Skip(1).Select(x => x.Split('=', 2)).Where(x => x.Length == 2)
                    .GroupBy(x => x[0]).ToDictionary(g => g.Key, g => g.First()[1]);
                string status = "200 OK", type = "text/plain", body = "";
                string cmd = SafeUnescape(q.GetValueOrDefault("c") ?? "page");
                string dev = SafeUnescape(q.GetValueOrDefault("d") ?? "");
                if (dev.Length > 64) dev = dev[..64];
                long.TryParse(q.GetValueOrDefault("s"), out long seq);
                bool stale = false;
                string key = q.GetValueOrDefault("k") ?? "";
                bool viaView = key == ViewToken;
                if (key != Token && !viaView) { status = "403 Forbidden"; body = Loc.T("Hãy quét lại mã QR"); }
                else if (!Touch(dev, SafeUnescape(q.GetValueOrDefault("n") ?? ""), cmd, seq, out stale, viaView)) { status = "403 Forbidden"; body = Loc.T("Máy này đã bị ngắt"); }
                else if (cmd == "stream" && Handler != null)
                {
                    await Stream(client, s, dev, SafeUnescape(q.GetValueOrDefault("n") ?? ""), key, viaView);   // 13.4i: kết nối đẩy
                    return;
                }
                else if (Handler != null)
                {
                    // 13.4g: máy "Chỉ xem" (mã chỉ xem hoặc bị đặt trong danh sách) chỉ được lệnh đọc; lệnh khác đổi thành "state" và trả cờ ro
                    bool ro = viaView || IsViewOnly(dev);
                    string run = stale || (ro && !IsReadOnlyCommand(cmd)) ? "state" : cmd;   // lệnh cũ không chạy lại, chỉ trả trạng thái
                    (type, body) = await Handler(run);
                    if (ro) body = MarkReadOnly(type, body);
                }
                var data = Encoding.UTF8.GetBytes(body);
                var head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: {type}; charset=utf-8\r\nContent-Length: {data.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
                await s.WriteAsync(head, cts.Token);
                await s.WriteAsync(data, cts.Token);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or SocketException) { /* điện thoại rớt mạng */ }
            catch (Exception ex) { Logger.Error("Lỗi trả lời điện thoại", ex); }
        }
    }
}
