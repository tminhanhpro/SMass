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
/// <param name="SlideIds">Mã SlideID của từng slide (cùng thứ tự với Images). Mã này không đổi khi chèn, xoá, kéo slide khác, nên dùng để tìm lại đúng slide sau khi sửa (bước 2.6).</param>
/// <param name="Texts">Chữ ở đầu mỗi slide (cùng thứ tự với Images), dùng để nhận diện điệp khúc (bước 2.10).</param>
public sealed record DeckResult(bool Ok, string Message, string[] Images, int[]? SlideIds = null, string[]? Texts = null);

public sealed record SimpleResult(bool Ok, string Message);

/// <summary>Một đoạn chữ đúng như PowerPoint đang vẽ. X, Y, W tính theo tỉ lệ 0..1 của slide; Align: 1 trái, 2 giữa, 3 phải. LinePt: khoảng cách giữa hai dòng liền nhau trong đoạn theo PowerPoint (pt), 0 = đoạn một dòng / không đo được.</summary>
public sealed record ParaInfo(string Text, string Font, double SizePt, int Rgb, bool Bold, bool Italic, int Align, double X, double Y, double W, double LinePt = 0);

/// <param name="Background">Ảnh slide đã bỏ chữ của hộp đang sửa, để ô gõ nằm đè lên không bị chữ chồng chữ.</param>
public sealed record EditView(string Background, double SlideHeightPt, ParaInfo[] Paras);

/// <param name="Ok">false = có lỗi thật (file chỉ đọc, PowerPoint đang bận...), không nên đưa lên màn chiếu.</param>
/// <param name="WasOpen">true = file đang mở trong PowerPoint và đã được bấm Lưu.</param>
public sealed record SaveState(bool Ok, bool WasOpen, string Message);

public interface IPowerPointService
{
    PptStatus Check();

    /// <summary>Mở file ở chế độ chỉ đọc (không cửa sổ, không đụng file gốc), đếm slide và xuất mỗi slide ra ảnh PNG.</summary>
    Task<DeckResult> ExportSlidesAsync(string pptxPath, string outDir, int width = 1280);

    /// <summary>Mở file gốc trong cửa sổ PowerPoint thật để sửa (bấm Ctrl+S là lưu đè file gốc). Đã mở sẵn thì đưa cửa sổ đó lên trước.</summary>
    Task<SimpleResult> OpenForEditAsync(string pptxPath);

    /// <summary>Bấm Lưu trong PowerPoint đang mở file này (không tự mở PowerPoint nếu chưa chạy).</summary>
    Task<SimpleResult> SaveAsync(string pptxPath);

    /// <summary>Như SaveAsync nhưng file chưa mở trong PowerPoint thì không coi là lỗi (WasOpen = false). Dùng cho nút GO (bước 2.6).</summary>
    Task<SaveState> SaveIfOpenAsync(string pptxPath);

    /// <summary>File này có đang mở trong PowerPoint không (tiến trình PowerPoint còn chạy mà đã đóng file thì là không).</summary>
    Task<bool> IsOpenAsync(string pptxPath);

    /// <summary>Lấy kiểu chữ và ảnh nền của hộp chữ tại điểm (fx, fy) để sửa ngay trên hình. null = không làm được.</summary>
    Task<EditView?> ExportForEditAsync(string pptxPath, int slideId, double fx, double fy, string outPng, int width = 1280);

    /// <summary>Xuất lại ảnh của đúng một slide (nhanh hơn xuất cả bài).</summary>
    Task<bool> ExportSlideAsync(string pptxPath, int slideId, string outPng, int width = 1280);

    /// <summary>Chuyển file .ppt/.pps cũ (hoặc .ppsx) thành .pptx để sửa chữ được. File gốc giữ nguyên; destPptx chưa có thì mới tạo.</summary>
    Task<SimpleResult> ConvertToPptxAsync(string srcPath, string destPptx);
}

public sealed class PowerPointService : IPowerPointService
{
    public static IPowerPointService Instance { get; } = new PowerPointService();

    public PptStatus Check()
    {
        PptStatus st;
        if (!OperatingSystem.IsWindows())
            st = new(PptState.NotWindows, Loc.T("PowerPoint: bản này chỉ điều khiển PowerPoint trên Windows"),
                Loc.T("Bản hiện tại chỉ điều khiển Microsoft PowerPoint trên Windows (bản Mac làm ở Giai đoạn 11).\n" +
                "Bạn vẫn xem được giao diện và dữ liệu mẫu."));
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

    public Task<DeckResult> ExportSlidesAsync(string pptxPath, string outDir, int width = 1280)
    {
        var tcs = new TaskCompletionSource<DeckResult>();
        if (!OperatingSystem.IsWindows())
        {
            tcs.SetResult(new(false, Loc.T("Chỉ đọc được file PowerPoint trên Windows"), Array.Empty<string>()));
            return tcs.Task;
        }
        // COM của Office cần luồng STA riêng, không chạy trên luồng giao diện để app không bị đơ.
        var th = new Thread(() =>
        {
            try { tcs.SetResult(ExportWindows(pptxPath, outDir, width)); }
            catch (Exception ex)
            {
                Logger.Error("Xuất slide từ PowerPoint lỗi: " + pptxPath, ex);
                tcs.SetResult(new(false, Loc.T("Không đọc được file: ") + ShortError(ex), Array.Empty<string>()));
            }
        }) { IsBackground = true, Name = "ppt-com" };
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
        return tcs.Task;
    }

    public Task<SimpleResult> OpenForEditAsync(string pptxPath)
    {
        var tcs = new TaskCompletionSource<SimpleResult>();
        if (!OperatingSystem.IsWindows())
        {
            tcs.SetResult(new(false, Loc.T("Chỉ mở được PowerPoint trên Windows")));
            return tcs.Task;
        }
        var th = new Thread(() =>
        {
            try { var r = EditWindows(pptxPath); ReleaseCom(); tcs.SetResult(r); }
            catch (Exception ex)
            {
                Logger.Error("Mở PowerPoint để sửa lỗi: " + pptxPath, ex);
                tcs.SetResult(new(false, Loc.T("Không mở được PowerPoint: ") + ShortError(ex)));
            }
        }) { IsBackground = true, Name = "ppt-com-edit" };
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
        return tcs.Task;
    }

    // ---- Giữ PowerPoint (do app tự mở, ẩn) sống thêm một lúc giữa các việc. Trước đây mỗi việc nhỏ (xuất một slide, mở ô sửa chữ...)
    // mở PowerPoint từ đầu rồi tắt, mỗi lần mất vài giây tới hơn chục giây nên bấm Sửa / GO rất lâu.
    static volatile bool _weStartedPpt;
    static System.Threading.Timer? _idleQuit;
    const int IdleQuitMs = 120_000;

    /// <summary>Gọi cuối mỗi việc: nếu PowerPoint do app mở thì hẹn tắt sau 2 phút không dùng (và không còn file nào mở, cửa sổ không hiện).</summary>
    static void NoteUsed(bool weStarted)
    {
        if (weStarted) _weStartedPpt = true;
        if (!_weStartedPpt) return;
        lock (typeof(PowerPointService))
        {
            _idleQuit?.Dispose();
            _idleQuit = new System.Threading.Timer(_ => QuitIfIdle(), null, IdleQuitMs, System.Threading.Timeout.Infinite);
        }
    }

    static void QuitIfIdle()
    {
        if (!OperatingSystem.IsWindows() || !_weStartedPpt) return;
        var th = new Thread(() =>
        {
            try
            {
                object? raw = GetRunningPowerPoint();
                if (raw == null) { _weStartedPpt = false; return; }
                dynamic app = raw;
                try
                {
                    if ((int)app.Presentations.Count == 0) { app.Quit(); _weStartedPpt = false; Logger.Info("Đã tắt PowerPoint ẩn do app mở (không dùng nữa)"); }
                    else NoteUsed(false);   // còn file mở (có thể người dùng đang sửa): hẹn lại, không đụng
                }
                finally { try { Marshal.FinalReleaseComObject(app); } catch { } }
            }
            catch (Exception ex) { Logger.Error("Tắt PowerPoint ẩn lỗi", ex); }
        }) { IsBackground = true, Name = "ppt-com-idle" };
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
    }

    /// <summary>Thoát app: tắt PowerPoint ẩn do app mở (nếu còn) để khỏi sót tiến trình POWERPNT không cửa sổ.</summary>
    public static void ShutdownOwned()
    {
        try
        {
            if (!OperatingSystem.IsWindows() || !_weStartedPpt) return;
            lock (typeof(PowerPointService)) { _idleQuit?.Dispose(); _idleQuit = null; }
            var th = new Thread(() =>
            {
                try
                {
                    object? raw = GetRunningPowerPoint();
                    if (raw == null) return;
                    dynamic app = raw;
                    try { if ((int)app.Presentations.Count == 0) app.Quit(); }
                    finally { try { Marshal.FinalReleaseComObject(app); } catch { } }
                }
                catch { /* đang thoát, bỏ qua */ }
            }) { IsBackground = true };
            th.SetApartmentState(ApartmentState.STA);
            th.Start();
            th.Join(3000);
        }
        catch { /* đang thoát */ }
    }

    static Task<T> RunSta<T>(Func<T> work, T fallback, string what)
    {
        var tcs = new TaskCompletionSource<T>();
        if (!OperatingSystem.IsWindows()) { tcs.SetResult(fallback); return tcs.Task; }
        var th = new Thread(() =>
        {
            T result = fallback;
            try { result = WithRetry(work); }
            catch (Exception ex) { Logger.Error(what + " lỗi", ex); }
            ReleaseCom();
            tcs.SetResult(result);
        }) { IsBackground = true, Name = "ppt-com-job" };
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
        return tcs.Task;
    }

    /// <summary>Nhả nốt các tham chiếu COM phụ, nếu không POWERPNT.exe còn treo sau khi người dùng đóng cửa sổ.</summary>
    static void ReleaseCom() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }

    public Task<bool> IsOpenAsync(string pptxPath) =>
        RunSta(() => OperatingSystem.IsWindows() && IsOpenWindows(pptxPath), false, "Hỏi PowerPoint file còn mở không");

    [SupportedOSPlatform("windows")]
    static bool IsOpenWindows(string path)
    {
        string full = System.IO.Path.GetFullPath(path);
        object? raw = GetRunningPowerPoint();
        if (raw == null) return false;
        dynamic app = raw;
        try
        {
            int count = app.Presentations.Count;
            for (int i = 1; i <= count; i++)
                if (string.Equals((string)app.Presentations.Item(i).FullName, full, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        finally { try { Marshal.FinalReleaseComObject(app); } catch { } }
    }

    public Task<SimpleResult> ConvertToPptxAsync(string srcPath, string destPptx) =>
        RunSta(() => !OperatingSystem.IsWindows() ? new SimpleResult(false, Loc.T("Chỉ chuyển được file PowerPoint trên Windows")) : WithCopy(srcPath, pres =>
        {
            string tmp = destPptx + ".tmp-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".pptx";
            try
            {
                pres.SaveCopyAs(tmp, 24);   // ppSaveAsOpenXMLPresentation
                File.Move(tmp, destPptx, false);
                Logger.Info($"Đã chuyển {srcPath} thành {destPptx}");
                return new SimpleResult(true, Loc.T("Đã chuyển"));
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }), new SimpleResult(false, Loc.T("Không chuyển được file sang .pptx")), "Chuyển .ppt sang .pptx");

    public Task<bool> ExportSlideAsync(string pptxPath, int slideId, string outPng, int width = 1280) =>
        RunSta(() => OperatingSystem.IsWindows() && WithCopy(pptxPath, pres =>
        {
            ExportOne(pres, pres.Slides.FindBySlideID(slideId), outPng, width);
            return true;
        }), false, "Xuất một slide");

    public Task<EditView?> ExportForEditAsync(string pptxPath, int slideId, double fx, double fy, string outPng, int width = 1280) =>
        RunSta<EditView?>(() => !OperatingSystem.IsWindows() ? null : WithCopy<EditView?>(pptxPath, pres =>
        {
            double sw = pres.PageSetup.SlideWidth, sh = pres.PageSetup.SlideHeight;
            dynamic slide = pres.Slides.FindBySlideID(slideId);
            var shapes = new List<object>();
            Collect(slide.Shapes, shapes);

            // lấy chữ của MỌI hộp trên slide (không chỉ hộp được bấm) để sửa chung trong một khung
            var paras = new List<ParaInfo>();
            var blank = new List<object>();
            foreach (dynamic s in shapes)
            {
                try
                {
                    if ((int)s.HasTextFrame == 0 || (int)s.TextFrame.HasText == 0 || (double)s.Rotation != 0) continue;
                    int kind = 0;
                    try { kind = (int)s.PlaceholderFormat.Type; } catch { /* không phải placeholder */ }
                    if (kind is 13 or 15 or 16) continue;   // số trang, chân trang, ngày: để nguyên trên nền

                    dynamic frame = s.TextFrame;
                    dynamic range = frame.TextRange;
                    double left = (double)s.Left + (double)frame.MarginLeft;
                    double wide = (double)s.Width - (double)frame.MarginLeft - (double)frame.MarginRight;
                    int count = range.Paragraphs().Count;
                    for (int i = 1; i <= count; i++)
                    {
                        dynamic p = range.Paragraphs(i, 1);
                        string text = ((string)p.Text).TrimEnd('\r', '\n').Replace('\v', '\n');
                        if (text.Trim().Length == 0) continue;
                        dynamic f = p.Characters(1, 1).Font;
                        // Giãn dòng của PowerPoint thường chặt hơn của Avalonia: đo khoảng cách dòng thật để ô sửa không bị trôi xuống dưới
                        double linePt = 0;
                        try
                        {
                            int nl = p.Lines().Count;
                            if (nl > 1) linePt = ((double)p.Lines(nl, 1).BoundTop - (double)p.Lines(1, 1).BoundTop) / (nl - 1);
                        }
                        catch { linePt = 0; }
                        paras.Add(new ParaInfo(text, (string)f.Name, (double)f.Size, (int)f.Color.RGB, (int)f.Bold != 0, (int)f.Italic != 0,
                            (int)p.ParagraphFormat.Alignment, left / sw, (double)p.BoundTop / sh, wide / sw, linePt));
                    }
                    blank.Add((object)s);
                }
                catch (Exception ex) { Logger.Error("Đọc hộp chữ để sửa lỗi", ex); }
            }
            if (paras.Count == 0) return null;

            foreach (dynamic s in blank)
            {
                try { s.TextFrame.AutoSize = 0; } catch { }   // hộp tự co theo chữ thì giữ nguyên cỡ khi bỏ chữ
                s.TextFrame.TextRange.Text = "";
            }
            ExportOne(pres, slide, outPng, width);
            return new EditView(outPng, sh, paras.ToArray());
        }), null, "Chuẩn bị sửa chữ trên hình");

    [SupportedOSPlatform("windows")]
    static void Collect(dynamic shapes, List<object> into)
    {
        int n = shapes.Count;
        for (int i = 1; i <= n; i++)
        {
            dynamic s = shapes.Item(i);
            if ((int)s.Type == 6) Collect(s.GroupItems, into);   // msoGroup
            else into.Add((object)s);
        }
    }

    [SupportedOSPlatform("windows")]
    static void ExportOne(dynamic pres, dynamic slide, string outPng, int width)
    {
        double sw = pres.PageSetup.SlideWidth, sh = pres.PageSetup.SlideHeight;
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(outPng)!);
        slide.Export(outPng, "PNG", width, Math.Max(1, (int)Math.Round(width * sh / sw)));
    }

    /// <summary>Mở BẢN SAO TẠM không cửa sổ, làm việc rồi đóng, không lưu. File gốc không bị giữ.</summary>
    [SupportedOSPlatform("windows")]
    static T WithCopy<T>(string path, Func<dynamic, T> work)
    {
        var type = Type.GetTypeFromProgID("PowerPoint.Application") ?? throw new InvalidOperationException(Loc.T("Chưa cài Microsoft PowerPoint"));
        bool weStarted = Process.GetProcessesByName("POWERPNT").Length == 0;
        string copy = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "smass-" + Guid.NewGuid().ToString("N") + System.IO.Path.GetExtension(path));
        using (var src = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var dst = File.Create(copy)) src.CopyTo(dst);
        dynamic? app = null, pres = null;
        try
        {
            app = Activator.CreateInstance(type)!;
            pres = app.Presentations.Open(copy, 0, -1, 0);   // sửa được trong bộ nhớ, không tên, không cửa sổ
            return work((object)pres);
        }
        finally
        {
            try { if (pres != null) { pres.Saved = -1; pres.Close(); } } catch (Exception ex) { Logger.Error("Đóng file PowerPoint lỗi", ex); }
            NoteUsed(weStarted);   // không tắt ngay: giữ PowerPoint ẩn thêm một lúc cho việc kế tiếp nhanh

            try { if (pres != null) Marshal.FinalReleaseComObject(pres); } catch { }
            try { if (app != null) Marshal.FinalReleaseComObject(app); } catch { }
            try { File.Delete(copy); } catch { }
        }
    }

    [SupportedOSPlatform("windows")]
    static SimpleResult EditWindows(string path)
    {
        if (!File.Exists(path)) return new(false, Loc.T("Không thấy file: ") + path);
        var type = Type.GetTypeFromProgID("PowerPoint.Application");
        if (type == null) return new(false, Loc.T("Chưa cài Microsoft PowerPoint"));

        string full = System.IO.Path.GetFullPath(path);
        dynamic? app = null, pres = null;
        try
        {
            app = Activator.CreateInstance(type)!;
            app.Visible = -1;                       // hiện cửa sổ PowerPoint (msoTrue)

            // Đã mở sẵn file này thì dùng lại, tránh mở trùng hai bản
            int count = app.Presentations.Count;
            for (int i = 1; i <= count && pres == null; i++)
            {
                dynamic p = app.Presentations.Item(i);
                string name = p.FullName;
                if (string.Equals(name, full, StringComparison.OrdinalIgnoreCase)) pres = p;
                else Marshal.FinalReleaseComObject(p);
            }
            // ReadOnly = false, Untitled = false, WithWindow = true
            pres ??= app.Presentations.Open(full, 0, 0, -1);

            try { pres.Windows.Item(1).Activate(); } catch { /* cửa sổ có thể chưa sẵn sàng, không sao */ }
            try { app.Activate(); } catch { }
            Logger.Info("Đã mở PowerPoint để sửa " + full);
            return new(true, Loc.T("Đã mở trong PowerPoint"));
        }
        finally
        {
            // Chỉ nhả tham chiếu của app này; PowerPoint vẫn chạy cho người dùng sửa
            try { if (pres != null) Marshal.FinalReleaseComObject(pres); } catch { }
            try { if (app != null) Marshal.FinalReleaseComObject(app); } catch { }
        }
    }

    public Task<SimpleResult> SaveAsync(string pptxPath)
    {
        var tcs = new TaskCompletionSource<SimpleResult>();
        if (!OperatingSystem.IsWindows())
        {
            tcs.SetResult(new(false, Loc.T("Chỉ lưu được PowerPoint trên Windows")));
            return tcs.Task;
        }
        var th = new Thread(() =>
        {
            try { var r = SaveWindows(pptxPath); ReleaseCom(); tcs.SetResult(r); }
            catch (Exception ex)
            {
                Logger.Error("Lưu trong PowerPoint lỗi: " + pptxPath, ex);
                tcs.SetResult(new(false, Loc.T("Không lưu được: ") + ShortError(ex)));
            }
        }) { IsBackground = true, Name = "ppt-com-save" };
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
        return tcs.Task;
    }

    [DllImport("ole32.dll")]
    static extern int CLSIDFromProgID([MarshalAs(UnmanagedType.LPWStr)] string progId, out Guid clsid);

    [DllImport("oleaut32.dll")]
    static extern int GetActiveObject(ref Guid clsid, IntPtr reserved, [MarshalAs(UnmanagedType.IUnknown)] out object obj);

    /// <summary>Nối vào PowerPoint đang chạy (nếu có). .NET mới không còn Marshal.GetActiveObject nên gọi trực tiếp Windows.</summary>
    [SupportedOSPlatform("windows")]
    static object? GetRunningPowerPoint()
    {
        if (CLSIDFromProgID("PowerPoint.Application", out var clsid) != 0) return null;
        return GetActiveObject(ref clsid, IntPtr.Zero, out var obj) == 0 ? obj : null;
    }

    [SupportedOSPlatform("windows")]
    static SimpleResult SaveWindows(string path)
    {
        string full = System.IO.Path.GetFullPath(path);
        object? raw = GetRunningPowerPoint();
        if (raw == null) return new(false, Loc.T("PowerPoint chưa mở. Bấm \"Sửa trong PowerPoint\" trước"));
        dynamic app = raw;
        try
        {
            int count = app.Presentations.Count;
            for (int i = 1; i <= count; i++)
            {
                dynamic p = app.Presentations.Item(i);
                try
                {
                    string name = p.FullName;
                    if (!string.Equals(name, full, StringComparison.OrdinalIgnoreCase)) continue;
                    if ((int)p.ReadOnly != 0) return new(false, Loc.T("File đang mở ở chế độ chỉ đọc nên không lưu đè được"));
                    p.Save();
                    Logger.Info("Đã lưu trong PowerPoint: " + full);
                    return new(true, Loc.T("Đã lưu"));
                }
                finally { Marshal.FinalReleaseComObject(p); }
            }
            return new(false, Loc.T("File này chưa mở trong PowerPoint. Bấm \"Sửa trong PowerPoint\" trước"));
        }
        finally { try { Marshal.FinalReleaseComObject(app); } catch { } }
    }

    public Task<SaveState> SaveIfOpenAsync(string pptxPath)
    {
        var tcs = new TaskCompletionSource<SaveState>();
        if (!OperatingSystem.IsWindows())
        {
            tcs.SetResult(new(true, false, Loc.T("Không phải Windows")));
            return tcs.Task;
        }
        var th = new Thread(() =>
        {
            try { var r = WithRetry(() => SaveIfOpenWindows(pptxPath)); ReleaseCom(); tcs.SetResult(r); }
            catch (COMException ex) when (IsBusy(ex))
            {
                Logger.Error("PowerPoint đang bận khi lưu: " + pptxPath, ex);
                tcs.SetResult(new(false, false, Loc.T("PowerPoint đang bận (đang mở hộp thoại hoặc đang gõ chữ). Bấm Enter hoặc Esc trong PowerPoint rồi bấm GO lại")));
            }
            catch (Exception ex)
            {
                Logger.Error("Lưu trước khi GO lỗi: " + pptxPath, ex);
                tcs.SetResult(new(false, false, Loc.T("Không lưu được: ") + ShortError(ex)));
            }
        }) { IsBackground = true, Name = "ppt-com-save-go" };
        th.SetApartmentState(ApartmentState.STA);
        th.Start();
        return tcs.Task;
    }

    // 0x80010001 = RPC_E_CALL_REJECTED, 0x8001010A = RPC_E_SERVERCALL_RETRYLATER: PowerPoint đang bận, thử lại sau chút
    static bool IsBusy(COMException ex) => ex.HResult == unchecked((int)0x80010001) || ex.HResult == unchecked((int)0x8001010A);

    static T WithRetry<T>(Func<T> f)
    {
        for (int i = 0; ; i++)
        {
            try { return f(); }
            catch (COMException ex) when (i < 6 && IsBusy(ex)) { Thread.Sleep(500); }
        }
    }

    [SupportedOSPlatform("windows")]
    static SaveState SaveIfOpenWindows(string path)
    {
        string full = System.IO.Path.GetFullPath(path);
        object? raw = GetRunningPowerPoint();
        if (raw == null) return new(true, false, Loc.T("PowerPoint không chạy"));
        dynamic app = raw;
        try
        {
            int count = app.Presentations.Count;
            for (int i = 1; i <= count; i++)
            {
                dynamic p = app.Presentations.Item(i);
                try
                {
                    string name = p.FullName;
                    if (!string.Equals(name, full, StringComparison.OrdinalIgnoreCase)) continue;
                    if ((int)p.ReadOnly != 0) return new(false, true, Loc.T("File đang mở ở chế độ chỉ đọc nên không lưu đè được. Đóng file trong PowerPoint rồi bấm \"Sửa trong PowerPoint\" lại"));
                    p.Save();
                    Logger.Info("GO: đã lưu trong PowerPoint " + full);
                    return new(true, true, Loc.T("Đã lưu"));
                }
                finally { Marshal.FinalReleaseComObject(p); }
            }
            return new(true, false, Loc.T("File không mở trong PowerPoint"));
        }
        finally { try { Marshal.FinalReleaseComObject(app); } catch { } }
    }

    /// <summary>Chữ của slide theo thứ tự hình, cắt ngắn (chỉ cần vài dòng đầu). Lỗi ở một hình thì bỏ qua hình đó.</summary>
    [SupportedOSPlatform("windows")]
    static string SlideText(dynamic slide)
    {
        var sb = new System.Text.StringBuilder();
        try
        {
            int count = slide.Shapes.Count;
            for (int k = 1; k <= count && sb.Length < 400; k++)
            {
                try
                {
                    dynamic sh = slide.Shapes.Item(k);
                    if ((int)sh.HasTextFrame != 0)
                    {
                        string t = sh.TextFrame.TextRange.Text;
                        if (!string.IsNullOrWhiteSpace(t)) sb.AppendLine(t.Trim());
                    }
                    Marshal.FinalReleaseComObject(sh);
                }
                catch { /* hình không có chữ hoặc không đọc được */ }
            }
        }
        catch { }
        return sb.ToString();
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
        if (!File.Exists(path)) return new(false, Loc.T("Không thấy file: ") + path, Array.Empty<string>());
        var type = Type.GetTypeFromProgID("PowerPoint.Application");
        if (type == null) return new(false, Loc.T("Chưa cài Microsoft PowerPoint"), Array.Empty<string>());

        bool weStarted = Process.GetProcessesByName("POWERPNT").Length == 0;
        // Chỉ đọc từ BẢN SAO TẠM: không bao giờ giữ file gốc, để PowerPoint luôn lưu đè được
        string copy = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "smass-" + Guid.NewGuid().ToString("N") + System.IO.Path.GetExtension(path));
        using (var src = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var dst = File.Create(copy)) src.CopyTo(dst);

        dynamic? app = null, pres = null;
        try
        {
            app = Activator.CreateInstance(type)!;
            // ReadOnly = true, Untitled = true (mở như bản sao tạm), WithWindow = false: không hiện cửa sổ PowerPoint
            pres = app.Presentations.Open(copy, -1, -1, 0);
            int n = pres.Slides.Count;
            double sw = pres.PageSetup.SlideWidth, sh = pres.PageSetup.SlideHeight;
            int height = Math.Max(1, (int)Math.Round(width * sh / sw));

            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            var files = new string[n];
            var ids = new int[n];
            var texts = new string[n];
            for (int i = 1; i <= n; i++)
            {
                files[i - 1] = System.IO.Path.Combine(outDir, $"slide-{i:000}.png");
                dynamic slide = pres.Slides.Item(i);
                ids[i - 1] = (int)slide.SlideID;
                slide.Export(files[i - 1], "PNG", width, height);
                texts[i - 1] = SlideText(slide);
                Marshal.FinalReleaseComObject(slide);
            }
            Logger.Info($"Đã xuất {n} slide từ {path}");
            return new(true, $"{n} slide", files, ids, texts);
        }
        finally
        {
            try { pres?.Close(); } catch (Exception ex) { Logger.Error("Đóng file PowerPoint lỗi", ex); }
            NoteUsed(weStarted);   // không tắt ngay: giữ PowerPoint ẩn thêm một lúc cho việc kế tiếp nhanh
            try { if (pres != null) Marshal.FinalReleaseComObject(pres); } catch { }
            try { if (app != null) Marshal.FinalReleaseComObject(app); } catch { }
            GC.Collect(); GC.WaitForPendingFinalizers();   // nhả nốt các tham chiếu COM phụ
            try { File.Delete(copy); } catch { }
        }
    }

    static PptStatus NotInstalled() => new(PptState.NotInstalled, Loc.T("PowerPoint: chưa tìm thấy"),
        Loc.T("Chưa tìm thấy Microsoft PowerPoint trên máy này. App cần PowerPoint (bản có bản quyền) để xem trước, sửa và chiếu bài.\n" +
        "Cách xử lý: (1) Cài Microsoft Office hoặc PowerPoint, mở PowerPoint một lần để kích hoạt, rồi bấm \"Kiểm tra lại\". " +
        "(2) Nếu đã cài mà vẫn báo thiếu: Cài đặt Windows > Ứng dụng > Microsoft Office > Sửa đổi > Sửa chữa nhanh.\n" +
        "Trong lúc này bạn vẫn xem được giao diện và dữ liệu mẫu."));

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
                return new(PptState.Other, Loc.T("PowerPoint: máy đang dùng phần mềm trình chiếu khác"),
                    Loc.T("Máy này đã đăng ký một phần mềm trình chiếu khác (không phải Microsoft PowerPoint) cho tên \"PowerPoint\":\n") +
                    exe.Trim('"') + Loc.T("\nApp chỉ đảm bảo chạy với Microsoft PowerPoint. Hãy cài Microsoft PowerPoint rồi bấm \"Kiểm tra lại\"."));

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
        if (!int.TryParse(tail, out int n)) return Loc.T("(không rõ phiên bản)");
        return n switch
        {
            16 => Loc.T("2016/2019/2021/365 (bản 16)"),
            15 => Loc.T("2013 (bản 15)"),
            14 => Loc.T("2010 (bản 14)"),
            12 => Loc.T("2007 (bản 12)"),
            _ => Loc.TF("(bản {0})", n),
        };
    }
}
