using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace TrinhChieu.Services;

public enum PptState { Installed, NotInstalled, Other, NotWindows }

/// <param name="Summary">Một dòng ngắn để hiện ở mục Giới thiệu và Kiểm tra trước lễ.</param>
/// <param name="Help">Hướng dẫn xử lý (rỗng nếu PowerPoint đã sẵn sàng).</param>
public sealed record PptStatus(PptState State, string Summary, string Help);

/// <summary>Lớp riêng để điều khiển PowerPoint (kế hoạch mục 2). Bước 2.1 mới có kiểm tra cài đặt.</summary>
/// <param name="Images">Đường dẫn ảnh PNG từng slide, theo thứ tự (rỗng nếu lỗi).</param>
public sealed record DeckResult(bool Ok, string Message, string[] Images);

public interface IPowerPointService
{
    PptStatus Check();

    /// <summary>Mở file ở chế độ chỉ đọc (không cửa sổ, không đụng file gốc), đếm slide và xuất mỗi slide ra ảnh PNG.</summary>
    Task<DeckResult> ExportSlidesAsync(string pptxPath, string outDir, int width = 960);
}

public sealed class PowerPointService : IPowerPointService
{
    public static IPowerPointService Instance { get; } = new PowerPointService();

    public PptStatus Check()
    {
        PptStatus st;
        if (!OperatingSystem.IsWindows())
            st = new(PptState.NotWindows, "PowerPoint: bản này chỉ điều khiển PowerPoint trên Windows",
                "Bản hiện tại chỉ điều khiển Microsoft PowerPoint trên Windows (bản Mac làm ở Giai đoạn 11).\n" +
                "Bạn vẫn xem được giao diện và dữ liệu mẫu.");
        else
        {
            try { st = CheckWindows(); }
            catch (Exception ex)
            {
                Logger.Error("Không đọc được thông tin PowerPoint trong registry", ex);
                st = NotInstalled();
            }
        }
        Logger.Info($"Kiểm tra PowerPoint: {st.State} · {st.Summary}");
        return st;
    }

    public Task<DeckResult> ExportSlidesAsync(string pptxPath, string outDir, int width = 960)
    {
        var tcs = new TaskCompletionSource<DeckResult>();
        if (!OperatingSystem.IsWindows())
        {
            tcs.SetResult(new(false, "Chỉ đọc được file PowerPoint trên Windows", Array.Empty<string>()));
            return tcs.Task;
        }
        // COM của Office cần luồng STA riêng, không chạy trên luồng giao diện để app không bị đơ.
        var th = new Thread(() =>
        {
            try { tcs.SetResult(ExportWindows(pptxPath, outDir, width)); }
            catch (Exception ex)
            {
                Logger.Error("Xuất slide từ PowerPoint lỗi: " + pptxPath, ex);
                tcs.SetResult(new(false, "Không đọc được file: " + ShortError(ex), Array.Empty<string>()));
            }
        }) { IsBackground = true, Name = "ppt-com" };
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
        return tcs.Task;
    }

    static string ShortError(Exception ex)
    {
        var m = ex is COMException ? ex.Message : ex.GetBaseException().Message;
        m = m.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return m.Length > 120 ? m[..120] + "…" : m;
    }

    [SupportedOSPlatform("windows")]
    static DeckResult ExportWindows(string path, string outDir, int width)
    {
        if (!File.Exists(path)) return new(false, "Không thấy file: " + path, Array.Empty<string>());
        var type = Type.GetTypeFromProgID("PowerPoint.Application");
        if (type == null) return new(false, "Chưa cài Microsoft PowerPoint", Array.Empty<string>());

        bool weStarted = Process.GetProcessesByName("POWERPNT").Length == 0;
        dynamic? app = null, pres = null;
        try
        {
            app = Activator.CreateInstance(type)!;
            // ReadOnly = true, Untitled = true (mở như bản sao tạm), WithWindow = false: không hiện cửa sổ PowerPoint
            pres = app.Presentations.Open(path, -1, -1, 0);
            int n = pres.Slides.Count;
            double sw = pres.PageSetup.SlideWidth, sh = pres.PageSetup.SlideHeight;
            int height = Math.Max(1, (int)Math.Round(width * sh / sw));

            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            var files = new string[n];
            for (int i = 1; i <= n; i++)
            {
                files[i - 1] = System.IO.Path.Combine(outDir, $"slide-{i:000}.png");
                pres.Slides.Item(i).Export(files[i - 1], "PNG", width, height);
            }
            Logger.Info($"Đã xuất {n} slide từ {path}");
            return new(true, $"{n} slide", files);
        }
        finally
        {
            try { pres?.Close(); } catch (Exception ex) { Logger.Error("Đóng file PowerPoint lỗi", ex); }
            try { if (weStarted && app != null && app.Presentations.Count == 0) app.Quit(); } catch { }
            try { if (pres != null) Marshal.FinalReleaseComObject(pres); } catch { }
            try { if (app != null) Marshal.FinalReleaseComObject(app); } catch { }
        }
    }

    static PptStatus NotInstalled() => new(PptState.NotInstalled, "PowerPoint: chưa tìm thấy",
        "Chưa tìm thấy Microsoft PowerPoint trên máy này. App cần PowerPoint (bản có bản quyền) để xem trước, sửa và chiếu bài.\n" +
        "Cách xử lý: (1) Cài Microsoft Office hoặc PowerPoint, mở PowerPoint một lần để kích hoạt, rồi bấm \"Kiểm tra lại\". " +
        "(2) Nếu đã cài mà vẫn báo thiếu: Cài đặt Windows > Ứng dụng > Microsoft Office > Sửa đổi > Sửa chữa nhanh.\n" +
        "Trong lúc này bạn vẫn xem được giao diện và dữ liệu mẫu.");

    [SupportedOSPlatform("windows")]
    static PptStatus CheckWindows()
    {
        // Office 32-bit trên Windows 64-bit nằm ở khung nhìn registry 32-bit nên phải dò cả hai.
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, view);
            using var k = root.OpenSubKey(@"PowerPoint.Application\CLSID");
            var clsid = k?.GetValue(null) as string;
            if (string.IsNullOrWhiteSpace(clsid)) continue;

            string? exe = null;
            foreach (var sub in new[] { "LocalServer32", "InprocServer32" })
            {
                using var s = root.OpenSubKey($@"CLSID\{clsid}\{sub}");
                exe = s?.GetValue(null) as string;
                if (!string.IsNullOrWhiteSpace(exe)) break;
            }

            if (!string.IsNullOrWhiteSpace(exe) && !exe.Contains("POWERPNT", StringComparison.OrdinalIgnoreCase))
                return new(PptState.Other, "PowerPoint: máy đang dùng phần mềm trình chiếu khác",
                    "Máy này đã đăng ký một phần mềm trình chiếu khác (không phải Microsoft PowerPoint) cho tên \"PowerPoint\":\n" +
                    exe.Trim('"') + "\nApp chỉ đảm bảo chạy với Microsoft PowerPoint. Hãy cài Microsoft PowerPoint rồi bấm \"Kiểm tra lại\".");

            return new(PptState.Installed, "PowerPoint: Microsoft PowerPoint " + VersionName(root), "");
        }
        return NotInstalled();
    }

    [SupportedOSPlatform("windows")]
    static string VersionName(RegistryKey root)
    {
        using var k = root.OpenSubKey(@"PowerPoint.Application\CurVer");
        var cur = k?.GetValue(null) as string;                       // ví dụ "PowerPoint.Application.16"
        var tail = cur?[(cur.LastIndexOf('.') + 1)..];
        if (!int.TryParse(tail, out int n)) return "(không rõ phiên bản)";
        return n switch
        {
            16 => "2016/2019/2021/365 (bản 16)",
            15 => "2013 (bản 15)",
            14 => "2010 (bản 14)",
            12 => "2007 (bản 12)",
            _ => $"(bản {n})",
        };
    }
}
