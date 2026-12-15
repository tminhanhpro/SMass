using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>8.1: nói chuyện với OBS (obs-websocket 5, có sẵn từ OBS 28). Mật khẩu mã hóa bằng DPAPI của Windows.</summary>
public static class ObsClient
{
    public sealed class Config
    {
        public string Url { get; set; } = "ws://127.0.0.1:4455";
        public string Secret { get; set; } = "";
        public bool Enabled { get; set; }
    }

    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "obs.json");
    static ClientWebSocket? _ws;
    static readonly SemaphoreSlim Gate = new(1, 1);

    public static Config Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath)) ?? new Config(); }
        catch (Exception ex) { Logger.Error("Không đọc được cài đặt OBS", ex); }
        return new Config();
    }

    public static void Save(string url, string password)
    {
        var c = new Config { Url = url.Trim(), Enabled = true,
            Secret = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(password), null, DataProtectionScope.CurrentUser)) };
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(c));
        _ws?.Abort(); _ws = null;
    }

    static string Hash(string s) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    static async Task Send(object msg, CancellationToken ct) =>
        await _ws!.SendAsync(JsonSerializer.SerializeToUtf8Bytes(msg), WebSocketMessageType.Text, true, ct);

    static async Task<JsonElement> Receive(CancellationToken ct)
    {
        using var all = new MemoryStream();
        var buf = new byte[8192];
        while (true)
        {
            var r = await _ws!.ReceiveAsync(buf, ct);
            if (r.MessageType == WebSocketMessageType.Close) throw new IOException(Loc.T("OBS đóng kết nối (kiểm tra mật khẩu)"));
            all.Write(buf, 0, r.Count);
            if (r.EndOfMessage) break;
        }
        using var doc = JsonDocument.Parse(all.ToArray());
        return doc.RootElement.Clone();
    }

    static async Task Connect(CancellationToken ct)
    {
        if (_ws?.State == WebSocketState.Open) return;
        var c = Load();
        _ws?.Dispose();
        _ws = new ClientWebSocket();
        await _ws.ConnectAsync(new Uri(c.Url), ct);
        var hello = (await Receive(ct)).GetProperty("d");
        string? auth = null;
        if (hello.TryGetProperty("authentication", out var a))
        {
            string pass = c.Secret.Length == 0 ? "" : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(c.Secret), null, DataProtectionScope.CurrentUser));
            auth = Hash(Hash(pass + a.GetProperty("salt").GetString()) + a.GetProperty("challenge").GetString());
        }
        await Send(new { op = 1, d = new { rpcVersion = 1, authentication = auth, eventSubscriptions = 0 } }, ct);
        if ((await Receive(ct)).GetProperty("op").GetInt32() != 2) throw new IOException(Loc.T("OBS không nhận kết nối"));
    }

    /// <summary>Gửi một yêu cầu, trả về responseData. optional = lỗi của OBS (ví dụ đã tạo rồi) thì bỏ qua.</summary>
    public static async Task<JsonElement> Request(string type, object? data = null, bool optional = false)
    {
        await Gate.WaitAsync();
        try
        {
            using var cts = new CancellationTokenSource(5000);
            await Connect(cts.Token);
            string id = Guid.NewGuid().ToString("N");
            await Send(new { op = 6, d = new { requestType = type, requestId = id, requestData = data ?? new { } } }, cts.Token);
            while (true)
            {
                var m = await Receive(cts.Token);
                var d = m.GetProperty("d");
                if (m.GetProperty("op").GetInt32() != 7 || d.GetProperty("requestId").GetString() != id) continue;
                var status = d.GetProperty("requestStatus");
                if (!status.GetProperty("result").GetBoolean() && !optional)
                    throw new InvalidOperationException(Loc.TF("OBS từ chối {0}", type) + (status.TryGetProperty("comment", out var why) ? ": " + why.GetString() : ""));
                return d.TryGetProperty("responseData", out var res) ? res : default;
            }
        }
        catch (Exception ex) when (ex is not InvalidOperationException) { _ws?.Abort(); _ws = null; throw; }
        finally { Gate.Release(); }
    }
}
