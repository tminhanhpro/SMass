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

    static int _demand;                 // số yêu cầu của người dùng đang chờ: việc chuẩn bị sẵn phải nhường
    static CancellationTokenSource? _warmCts;

    /// <summary>Người dùng cần ô sửa ngay: việc chuẩn bị sẵn tạm dừng để không chặn hàng chờ PowerPoint.</summary>
    public static async Task<EditView?> GetAsync(string path, int id, double fx, double fy)
    {
        Interlocked.Increment(ref _demand);
        try { return await FetchAsync(path, id, fx, fy); }
        finally { Interlocked.Decrement(ref _demand); }
    }

    static async Task<EditView?> FetchAsync(string path, int id, double fx, double fy)
    {
        var key = await Task.Run(() => Key(path, id, fx, fy));   // đọc file .pptx để lập khoá: làm ở luồng nền, không đứng giao diện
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

    /// <summary>Dừng việc chuẩn bị sẵn (vào GO, hoặc nạp bài khác).</summary>
    public static void CancelWarm() => Interlocked.Exchange(ref _warmCts, null)?.Cancel();

    /// <summary>Chuẩn bị sẵn ô sửa cho vài slide đầu của bài. Trước đây làm cho MỌI slide, mỗi slide một lần mở PowerPoint, nên bài dài làm hàng chờ
    /// kéo dài hàng chục giây và bấm Sửa hay GO phải chờ. Giờ chỉ làm vài slide, nhường ngay khi người dùng cần, các slide khác mở khi bấm tới.</summary>
    public static async Task WarmAsync(string path, int[] ids)
    {
        if (!path.EndsWith(".pptx", StringComparison.OrdinalIgnoreCase)) return;
        var cts = new CancellationTokenSource();
        Interlocked.Exchange(ref _warmCts, cts)?.Cancel();
        var ct = cts.Token;
        foreach (var id in ids.Take(3))
        {
            try
            {
                while (Volatile.Read(ref _demand) > 0) { await Task.Delay(300, ct); }
                ct.ThrowIfCancellationRequested();
                var c = await Task.Run(() => Center(path, id));
                await FetchAsync(path, id, c.X, c.Y);
                await Task.Delay(200, ct);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { Logger.Error("Chuẩn bị sẵn ô sửa lỗi", ex); return; }
        }
    }
}
