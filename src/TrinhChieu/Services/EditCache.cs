using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace TrinhChieu.Services;

/// <summary>Chuẩn bị sẵn ảnh nền để sửa chữ, bấm vào slide là sửa được ngay.</summary>
public static class EditCache
{
    static readonly ConcurrentDictionary<string, EditView> Ready = new();
    static readonly SemaphoreSlim Gate = new(1, 1);

    static string Key(string path, int id, double fx, double fy)
    {
        var boxes = SlideEditor.Boxes(path, id);
        var hit = boxes.Where(b => b != null && b.Contains(fx, fy)).OrderBy(b => b!.W * b.H).FirstOrDefault();
        return $"{path}|{id}|{boxes.IndexOf(hit)}|{string.Join("\n", SlideEditor.Read(path, id).Select(l => l.Text))}";
    }

    // so chữ bỏ qua khác biệt khoảng trắng, xuống dòng và cách ghép dấu
    static string Norm(string s) => string.Join(" ", s.Normalize().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    public static bool Same(string a, string b) => Norm(a) == Norm(b);

    /// <summary>So lỏng hơn Same: chỉ xét chữ và số (bỏ dấu câu, khoảng trắng, hoa/thường). Dùng khi PowerPoint và file lệch nhau vài ký tự lẻ như "/".</summary>
    public static string Loose(string s) => new string(s.Normalize().Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    /// <summary>Bỏ ảnh nền và số đo đã chuẩn bị của file này (sau khi đổi cỡ chữ hoặc thêm slide trong file).</summary>
    public static void Forget(string path)
    {
        foreach (var k in Ready.Keys.Where(k => k.StartsWith(path + "|", StringComparison.Ordinal)).ToList()) Ready.TryRemove(k, out _);
    }

    public static (double X, double Y) Center(string path, int id)
    {
        var b = SlideEditor.Boxes(path, id).Where(x => x != null).OrderByDescending(x => x!.W * x.H).FirstOrDefault();
        return b == null ? (0.5, 0.5) : (b.X + b.W / 2, b.Y + b.H / 2);
    }

    public static async Task<EditView?> GetAsync(string path, int id, double fx, double fy)
    {
        var key = Key(path, id, fx, fy);
        if (Ready.TryGetValue(key, out var v) && File.Exists(v.Background)) return v;
        await Gate.WaitAsync();
        try
        {
            if (Ready.TryGetValue(key, out v) && File.Exists(v.Background)) return v;
            var png = Path.Combine(Path.GetTempPath(), "SMass", "edit", Guid.NewGuid().ToString("N") + ".png");
            v = await PowerPointService.Instance.ExportForEditAsync(path, id, fx, fy, png);
            if (v != null) Ready[key] = v;
            return v;
        }
        finally { Gate.Release(); }
    }

    public static async Task WarmAsync(string path, int[] ids)
    {
        if (!path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase)) return;
        foreach (var id in ids)
        {
            try { var c = Center(path, id); await GetAsync(path, id, c.X, c.Y); await Task.Delay(50); }
            catch (Exception ex) { Logger.Error("Chuẩn bị sẵn ô sửa lỗi", ex); return; }
        }
    }
}
