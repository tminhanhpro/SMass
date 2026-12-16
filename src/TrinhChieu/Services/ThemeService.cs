using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;

namespace TrinhChieu.Services;

public sealed record ThemeInfo(string Key, string Name, string Seasons, Color Tile, Color Accent);

public static class ThemeService
{
    static Color C(string hex) => Color.Parse(hex);

    public static readonly ThemeInfo[] All =
    {
        new("Tim", "Tím", "Vọng, Chay", C("#5B2D8A"), C("#8B7CFF")),
        new("Hong", "Hồng", "CN III Vọng, IV Chay", C("#B6476F"), C("#E0668F")),
        new("TrangVang", "Trắng vàng", "Giáng Sinh, Phục Sinh", C("#8A6A14"), C("#D9A441")),
        new("XanhLa", "Xanh lá", "Thường Niên", C("#22703C"), C("#3FB06A")),
        new("Do", "Đỏ", "Hiện Xuống, Tử đạo", C("#8E1F1D"), C("#E5484D")),
        new("XanhDuong", "Xanh dương", "Đức Mẹ", C("#1D4F9C"), C("#4C8DF0")),
        new("Cam", "Cam", "Tự chọn", C("#A8500F"), C("#F28C28")),
        new("XanhNgoc", "Xanh ngọc", "Tự chọn", C("#0F6E66"), C("#2DC5B8")),
        new("Xam", "Xám", "Tự chọn", C("#4B5563"), C("#A3ABB9")),
        new("Den", "Đen", "An táng", C("#000000"), C("#D5D8DE")),
    };

    public static AppSettings Settings { get; } = LoadSettings();

    static AppSettings LoadSettings()
    {
        var st = SettingsStore.Load();
        PushCustomDays(st);
        return st;
    }

    static void PushCustomDays(AppSettings st) =>
        LiturgyDay.CustomDays = st.CustomDays.Select(c => new LiturgyDay.Custom(c.Month, c.Day, c.Name.Trim(), c.Rank, c.Color))
            .Where(c => LiturgyDay.ValidateCustom(c) == null).ToList();

    /// <summary>13.6e: lưu danh sách lễ riêng của giáo xứ (đã kiểm hợp lệ) và áp ngay cho lịch.</summary>
    public static void SetCustomDays(IEnumerable<CustomDayEntry> list)
    {
        Settings.CustomDays = list.ToList();
        PushCustomDays(Settings);
        Save();
    }
    public static event Action? Changed;

    public static double Scale => Settings.FontSize switch { "Lon" => 1.2, "RatLon" => 1.4, _ => 1.0 };

    /// <summary>Theme đang có hiệu lực (nếu chọn Tự đổi thì lấy theo Chúa nhật sắp tới).</summary>
    public static ThemeInfo Current
    {
        get
        {
            string key = Settings.Theme;
            if (key == "Auto")
                key = LiturgyCalendar.Describe(LiturgyCalendar.NextSunday(DateOnly.FromDateTime(DateTime.Today))).ThemeKey;
            return All.FirstOrDefault(t => t.Key == key) ?? All[0];
        }
    }

    static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    static bool IsDark(Application app)
    {
        switch (Settings.Mode)
        {
            case "Toi": return true;
            case "Sang": return false;
            default:
                try { return app.PlatformSettings?.GetColorValues().ThemeVariant != PlatformThemeVariant.Light; }
                catch { return true; }
        }
    }

    static void Set(Application app, string key, Color c) => app.Resources[key] = new SolidColorBrush(c);

    public static void SetMode(string mode) { Settings.Mode = mode; Save(); }
    public static void SetTheme(string key) { Settings.Theme = key; Save(); }
    public static void SetFontSize(string size) { Settings.FontSize = size; Save(); }

    static void Save() { SettingsStore.Save(Settings); Apply(); }

    public static void Apply()
    {
        var app = Application.Current;
        if (app == null) return;
        bool dark = IsDark(app);
        app.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;

        var th = Current;
        bool den = th.Key == "Den";
        Color acc = dark ? th.Accent : Mix(th.Accent, Colors.Black, den ? 0.9 : 0.25);
        Color bg = dark ? C("#07080C") : C("#F3F4F7");
        Color panel = dark ? C("#0E1016") : Colors.White;
        Color panelAlt = dark ? C("#141720") : C("#F7F8FA");
        Color border = dark ? C("#252936") : C("#D5D9E2");
        Color text = dark ? C("#F2F4F8") : C("#12151C");
        Color muted = dark ? C("#8D93A3") : C("#5B6272");
        Color title = den ? (dark ? Colors.Black : C("#E5E7EB")) : Mix(bg, acc, dark ? 0.16 : 0.12);

        Set(app, "BgBrush", bg);
        Set(app, "PanelBrush", panel);
        Set(app, "PanelAltBrush", panelAlt);
        Set(app, "BorderBrush", border);
        Set(app, "TextBrush", text);
        Set(app, "MutedBrush", muted);
        Set(app, "AccentBrush", acc);
        // Chữ của nút đang chọn: nền tối dùng chữ thường, nền sáng dùng màu nhấn đậm (như ảnh 02)
        Set(app, "ActiveTextBrush", dark ? text : Mix(th.Accent, Colors.Black, den ? 0.9 : 0.5));
        Set(app, "AccentSoftBrush", Color.FromArgb(dark ? (byte)56 : (byte)34, acc.R, acc.G, acc.B));
        // Nút hiện đại (class "pill"), thẻ bài trong thư viện và ô nét đứt của thứ tự lễ: màu pha từ màu nhấn nên rõ trên cả nền sáng lẫn tối
        Set(app, "ChipFillBrush", dark ? Mix(panelAlt, acc, 0.12) : Colors.White);
        Set(app, "ChipHoverBrush", dark ? Mix(panelAlt, acc, 0.30) : Mix(Colors.White, acc, 0.16));
        Set(app, "ChipEdgeBrush", Mix(border, acc, dark ? 0.55 : 0.50));
        Set(app, "CardBrush", Mix(bg, acc, dark ? 0.22 : 0.13));      // cùng sắc với nền thẻ Soạn lễ (AccentSoftBrush đặt trên nền)
        Set(app, "CardEdgeBrush", Mix(border, acc, dark ? 0.60 : 0.55));
        Set(app, "SlotFillBrush", dark ? Mix(bg, acc, 0.07) : Colors.White);
        Set(app, "SlotDashBrush", dark ? Mix(acc, Colors.White, 0.25) : acc);
        Set(app, "TitleBarBrush", title);
        Set(app, "GoBrush", C("#D92D33"));
        Set(app, "GoTextBrush", Colors.White);
        // nút lớn EDIT đang bật: trắng (tối) hoặc xanh đậm tối (sáng)
        Set(app, "BigBtnBrush", dark ? Colors.White : C("#12307A"));
        Set(app, "BigBtnTextBrush", dark ? C("#12151C") : Colors.White);
        // nút GO: xanh lá khi tắt, đỏ khi bật (cả hai giao diện)
        Set(app, "GoOffBrush", dark ? C("#1E9E57") : C("#1A8F4C"));
        Set(app, "GoOnBrush", C("#D92D33"));
        Changed?.Invoke();
    }
}
