using System.Runtime.InteropServices;
using Avalonia.Platform;
using Microsoft.Win32;

namespace TrinhChieu.Services;

/// <summary>
/// 13.5b: cài bộ font của SMass cho PowerPoint. PowerPoint chỉ thấy font đã cài vào Windows, nên app chép font đóng gói
/// ra thư mục font của RIÊNG người dùng hiện tại (không cần quyền quản trị) và ghi vào nhánh HKCU. Gỡ thì làm ngược lại.
/// </summary>
public static class FontInstaller
{
    /// <summary>(file trong Assets/Fonts, tên ghi ở nhánh Fonts của Windows).</summary>
    public static readonly (string File, string RegName)[] Files =
    {
        ("BeVietnamPro-Regular.ttf", "Be Vietnam Pro Regular (TrueType)"),
        ("BeVietnamPro-Bold.ttf", "Be Vietnam Pro Bold (TrueType)"),
        ("BeVietnamPro-Italic.ttf", "Be Vietnam Pro Italic (TrueType)"),
        ("BeVietnamPro-BoldItalic.ttf", "Be Vietnam Pro Bold Italic (TrueType)"),
    };

    const string RegKey = @"Software\Microsoft\Windows NT\CurrentVersion\Fonts";

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, EntryPoint = "AddFontResourceW")]
    static extern int AddFontResource(string file);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RemoveFontResourceW")]
    static extern int RemoveFontResource(string file);
    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts");

    public static bool Supported => OperatingSystem.IsWindows() && Environment.OSVersion.Version.Build >= 17763;   // Windows 10 1809 trở lên mới cài font theo người dùng

    /// <summary>true khi cả 4 file đã nằm trong thư mục font của người dùng và đã ghi ở HKCU.</summary>
    public static bool IsInstalled()
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RegKey);
            if (k == null) return false;
            foreach (var (file, reg) in Files)
            {
                var v = k.GetValue(reg) as string;
                if (string.IsNullOrEmpty(v) || !File.Exists(v)) return false;
            }
            return true;
        }
        catch (Exception ex) { Logger.Error("Kiểm tra font đã cài lỗi", ex); return false; }
    }

    /// <summary>Cài. Trả về (đạt, câu báo bằng tiếng Việt). Cài lại khi đã có thì ghi đè an toàn.</summary>
    public static (bool Ok, string Message) Install()
    {
        if (!Supported) return (false, Loc.T("Cần Windows 10 bản 1809 trở lên để cài font riêng cho người dùng."));
        try
        {
            Directory.CreateDirectory(Dir);
            using var k = Registry.CurrentUser.CreateSubKey(RegKey);
            foreach (var (file, reg) in Files)
            {
                var dest = Path.Combine(Dir, file);
                using (var src = AssetLoader.Open(new Uri("avares://TrinhChieu/Assets/Fonts/" + file)))
                {
                    var tmp = dest + ".tmp";
                    using (var o = File.Create(tmp)) src.CopyTo(o);
                    try { File.Move(tmp, dest, true); }
                    catch (IOException)
                    {
                        // file đang được app khác dùng (ví dụ PowerPoint đang mở): nếu đã đúng nội dung thì coi như xong
                        if (!SameContent(tmp, dest)) { File.Delete(tmp); return (false, Loc.TF("Không ghi đè được {0} vì đang được dùng. Hãy đóng PowerPoint rồi thử lại.", file)); }
                        File.Delete(tmp);
                    }
                }
                k!.SetValue(reg, dest, RegistryValueKind.String);
                AddFontResource(dest);
            }
            Broadcast();
            Logger.Info("Đã cài bộ font SMass cho người dùng hiện tại tại " + Dir);
            return (true, Loc.T("Đã cài bộ font SMass. Nếu PowerPoint đang mở thì đóng rồi mở lại để thấy font."));
        }
        catch (Exception ex)
        {
            Logger.Error("Cài font lỗi", ex);
            return (false, Loc.T("Cài font không được: ") + ex.Message);
        }
    }

    /// <summary>Gỡ các font do <see cref="Install"/> cài. Không đụng font nào khác.</summary>
    public static (bool Ok, string Message) Uninstall()
    {
        if (!OperatingSystem.IsWindows()) return (false, Loc.T("Chỉ dùng được trên Windows."));
        try
        {
            var busy = new List<string>();
            using var k = Registry.CurrentUser.OpenSubKey(RegKey, writable: true);
            foreach (var (file, reg) in Files)
            {
                var path = (k?.GetValue(reg) as string) ?? Path.Combine(Dir, file);
                try { RemoveFontResource(path); } catch { /* chưa nạp thì thôi */ }
                try { if (File.Exists(path)) File.Delete(path); }
                catch (IOException) { busy.Add(file); continue; }
                catch (UnauthorizedAccessException) { busy.Add(file); continue; }
                k?.DeleteValue(reg, throwOnMissingValue: false);
            }
            Broadcast();
            if (busy.Count > 0)
                return (false, Loc.TF("Gỡ chưa hết vì font đang được dùng ({0}). Hãy đóng PowerPoint rồi gỡ lại.", string.Join(", ", busy)));
            Logger.Info("Đã gỡ bộ font SMass");
            return (true, Loc.T("Đã gỡ bộ font SMass."));
        }
        catch (Exception ex)
        {
            Logger.Error("Gỡ font lỗi", ex);
            return (false, Loc.T("Gỡ font không được: ") + ex.Message);
        }
    }

    static bool SameContent(string a, string b)
    {
        try
        {
            var fa = new FileInfo(a); var fb = new FileInfo(b);
            if (fa.Length != fb.Length) return false;
            using var sa = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sb = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            int x, y;
            while ((x = sa.ReadByte()) == (y = sb.ReadByte())) if (x < 0) return true;
            return false;
        }
        catch { return false; }
    }

    /// <summary>Báo cho các chương trình đang chạy biết danh sách font đã đổi (WM_FONTCHANGE tới mọi cửa sổ).</summary>
    static void Broadcast()
    {
        try { SendMessageTimeout(new IntPtr(0xFFFF), 0x001D, IntPtr.Zero, IntPtr.Zero, 0x0002, 1000, out _); }
        catch { /* không báo được thì người dùng mở lại PowerPoint là thấy */ }
    }
}
