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
    public static int Port { get; private set; }
    /// <summary>Lệnh từ điện thoại -> (loại nội dung, nội dung).</summary>
    public static Func<string, Task<(string Type, string Body)>>? Handler;

    static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();

    /// <summary>6.3: đổi mã phiên, mọi điện thoại đang nối bị ngắt.</summary>
    public static void DisconnectAll() => Token = NewToken();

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
                if (q.GetValueOrDefault("k") != Token) { status = "403 Forbidden"; body = "Hãy quét lại mã QR"; }
                else if (Handler != null) (type, body) = await Handler(q.GetValueOrDefault("c") ?? "page");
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
