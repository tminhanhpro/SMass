using System.Runtime.InteropServices;

namespace TrinhChieu.Services;

/// <summary>5.7: giữ máy và màn hình không ngủ khi đang mở màn chiếu.</summary>
public static class KeepAwake
{
    [DllImport("kernel32.dll")]
    static extern uint SetThreadExecutionState(uint flags);

    public static void Set(bool on)
    {
        if (!OperatingSystem.IsWindows()) return;
        SetThreadExecutionState(on ? 0x80000003u : 0x80000000u);   // liên tục + máy + màn hình
    }
}
