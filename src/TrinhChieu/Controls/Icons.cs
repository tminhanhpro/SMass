namespace TrinhChieu.Controls;

/// <summary>Biểu tượng nét (khung 24×24), vẽ bằng đường nét mảnh bo tròn đầu.</summary>
public static class Icons
{
    public static readonly Dictionary<string, string> Data = new()
    {
        ["palette"]  = "M12 3 A9 9 0 1 0 12 21 C13.5 21 14 20 13.5 18.8 C13 17.5 13.8 16.5 15.2 16.5 H18 C20 16.5 21 15 21 12.5 C21 7.3 17 3 12 3 Z M7.5 11.5 H7.6 M10 7.5 H10.1 M15 7.7 H15.1",
        ["play"]     = "M7 4.5 L19 12 L7 19.5 Z",
        ["pause"]    = "M8 5 V19 M16 5 V19",
        ["edit"]     = "M4 20 L4.8 16 L16.5 4.3 A1.4 1.4 0 0 1 18.5 4.3 L19.7 5.5 A1.4 1.4 0 0 1 19.7 7.5 L8 19.2 Z M14.5 6.3 L17.7 9.5",
        ["bolt"]     = "M13 3 L5 14 H11.5 L10.5 21 L19 9.5 H12.5 Z",
        ["sliders"]  = "M4 7 H20 M4 17 H20 M9 4 V10 M15 14 V20",
        ["phone"]    = "M8 3 H16 A1 1 0 0 1 17 4 V20 A1 1 0 0 1 16 21 H8 A1 1 0 0 1 7 20 V4 A1 1 0 0 1 8 3 Z M11 18 H13",
        ["live"]     = "M7.8 7.8 A6 6 0 0 0 7.8 16.2 M16.2 7.8 A6 6 0 0 1 16.2 16.2 M12 10 A2 2 0 1 0 12 14 A2 2 0 1 0 12 10 M4.9 4.9 A10 10 0 0 0 4.9 19.1 M19.1 4.9 A10 10 0 0 1 19.1 19.1",
        ["check"]    = "M4.5 12.5 L9.5 17.5 L19.5 6.5",
        ["rehearse"] = "M4 12 A8 8 0 1 0 6.3 6.3 M4 4 V8.5 H8.5",
        ["restore"]  = "M4 12 A8 8 0 1 0 6.3 6.3 M4 4 V8.5 H8.5 M12 8 V12 L15 14",
        ["library"]  = "M4 5 H10 V19 H4 Z M10 5 H15 V19 H10 Z M16 6.5 L20.5 5.5 L22 18 L17.5 19",
        ["refrain"]  = "M17 3 L21 7 L17 11 M3 11 V9 A2 2 0 0 1 5 7 H21 M7 21 L3 17 L7 13 M21 13 V15 A2 2 0 0 1 19 17 H3",
        ["open"]     = "M3 7 A2 2 0 0 1 5 5 H9 L11 7 H19 A2 2 0 0 1 21 9 V17 A2 2 0 0 1 19 19 H5 A2 2 0 0 1 3 17 Z",
        ["save"]     = "M5 4 H16 L20 8 V20 H5 Z M8 4 V9 H15 V4 M8 20 V14 H17 V20",
        ["monitor"]  = "M3 5 H21 V16 H3 Z M9 20 H15 M12 16 V20",
        ["ticker"]   = "M3 7 H21 V17 H3 Z M7 12 H15 M12.5 9.5 L15 12 L12.5 14.5",
        ["resume"]   = "M4 12 A8 8 0 1 0 6.3 6.3 M4 4 V8.5 H8.5 M10.5 9 L15 12 L10.5 15 Z",
    };
}
