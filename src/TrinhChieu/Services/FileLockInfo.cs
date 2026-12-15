using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace TrinhChieu.Services;

/// <summary>13.3: hỏi Windows (Restart Manager) xem tiến trình nào đang giữ một file, để báo đúng nguyên nhân thay vì "file đang được dùng".
/// Chỉ dùng để báo lỗi và ghi nhật ký; không bao giờ làm hỏng việc chính (lỗi thì trả chuỗi rỗng).</summary>
public static class FileLockInfo
{
    [StructLayout(LayoutKind.Sequential)]
    struct RM_UNIQUE_PROCESS
    {
        public int dwProcessId;
        public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct RM_PROCESS_INFO
    {
        public RM_UNIQUE_PROCESS Process;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string strAppName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string strServiceShortName;
        public int ApplicationType;
        public uint AppStatus;
        public uint TSSessionId;
        [MarshalAs(UnmanagedType.Bool)] public bool bRestartable;
    }

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    static extern int RmStartSession(out uint session, int flags, StringBuilder key);

    [DllImport("rstrtmgr.dll")]
    static extern int RmEndSession(uint session);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    static extern int RmRegisterResources(uint session, uint nFiles, string[] files, uint nApps, RM_UNIQUE_PROCESS[]? apps, uint nServices, string[]? services);

    [DllImport("rstrtmgr.dll")]
    static extern int RmGetList(uint session, out uint needed, ref uint count, [In, Out] RM_PROCESS_INFO[]? info, out uint reasons);

    const int ErrorMoreData = 234;

    /// <summary>Tên các tiến trình đang giữ file (rỗng nếu không biết hoặc không ai giữ).</summary>
    public static IReadOnlyList<string> Holders(string path)
    {
        if (!OperatingSystem.IsWindows()) return Array.Empty<string>();
        try { return HoldersWindows(path); }
        catch (Exception ex) { Logger.Error("Không hỏi được tiến trình giữ file", ex); return Array.Empty<string>(); }
    }

    [SupportedOSPlatform("windows")]
    static IReadOnlyList<string> HoldersWindows(string path)
    {
        var key = new StringBuilder(33);
        if (RmStartSession(out uint h, 0, key) != 0) return Array.Empty<string>();
        try
        {
            if (RmRegisterResources(h, 1, new[] { Path.GetFullPath(path) }, 0, null, 0, null) != 0) return Array.Empty<string>();
            uint needed = 0, count = 0;
            int r = RmGetList(h, out needed, ref count, null, out _);
            if (r == 0 || needed == 0) return Array.Empty<string>();
            if (r != ErrorMoreData) return Array.Empty<string>();
            count = needed;
            var info = new RM_PROCESS_INFO[count];
            if (RmGetList(h, out needed, ref count, info, out _) != 0) return Array.Empty<string>();
            var names = new List<string>();
            for (int i = 0; i < count; i++)
            {
                string n = info[i].strAppName;
                if (info[i].Process.dwProcessId == Environment.ProcessId) n = Loc.T("SMass (chính app này)");
                else if (string.IsNullOrWhiteSpace(n)) n = Loc.T("tiến trình ") + info[i].Process.dwProcessId;
                names.Add(n);
            }
            return names.Distinct().ToList();
        }
        finally { RmEndSession(h); }
    }

    /// <summary>Câu tiếng Việt ngắn để ghép vào thông báo lỗi, ví dụ " Đang bị giữ bởi: Microsoft PowerPoint." (rỗng nếu không biết).</summary>
    public static string Describe(string path)
    {
        var h = Holders(path);
        if (h.Count == 0) return "";
        string msg = Loc.T("Đang bị giữ bởi: ") + string.Join(", ", h) + ".";
        Logger.Info($"File bị giữ: {path} <- {string.Join(", ", h)}");
        return " " + msg;
    }
}
