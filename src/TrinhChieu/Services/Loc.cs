using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.LogicalTree;
using TrinhChieu.Controls;

namespace TrinhChieu.Services;

/// <summary>Đa ngôn ngữ (Tiếng Việt / English). Chữ tiếng Việt trong code và XAML là "khoá" gốc; tiếng Anh tra trong bảng
/// (các file Loc.En.*.cs, mỗi phần làm thêm một file). Chữ nào chưa có bản dịch thì giữ nguyên tiếng Việt (an toàn, không lỗi).
/// Chữ viết sẵn trong XAML được <see cref="Apply"/> dịch tự động; chữ do code gán thì bọc <see cref="T"/> hoặc <see cref="TF"/>.</summary>
public static partial class Loc
{
    public static string Lang { get; private set; } = "vi";
    public static bool IsEn => Lang == "en";

    /// <summary>Báo cho các màn tự cập nhật những chữ do code gán, sau khi đổi ngôn ngữ.</summary>
    public static event Action? Changed;

    static readonly Dictionary<string, string> En = BuildEn();
    static readonly Dictionary<string, string?> Rev = BuildRev();

    sealed class Pair { public string Vi = "", Shown = ""; }
    static readonly ConditionalWeakTable<AvaloniaObject, Dictionary<string, Pair>> Seen = new();

    static Dictionary<string, string> BuildEn()
    {
        var d = new Dictionary<string, string>();
        FillShell(d);
        FillShow(d);
        FillLibrary(d);
        FillSettings(d);
        FillPaste(d);
        FillDialogs(d);
        FillLive(d);
        FillSync(d);
        FillSongBook(d);
        FillPrayer(d);
        FillSlideStyle(d);
        FillServices(d);
        FillViews8a(d);
        FillFit(d);
        FillSupport(d);
        return d;
    }

    /// <summary>Tra ngược Anh → Việt để đưa chữ về khoá gốc khi đổi ngôn ngữ (null = hai khoá trùng một bản dịch, không tra ngược được).</summary>
    static Dictionary<string, string?> BuildRev()
    {
        var r = new Dictionary<string, string?>();
        foreach (var kv in En)
        {
            if (kv.Value == kv.Key) continue;
            r[kv.Value] = r.ContainsKey(kv.Value) ? null : kv.Key;
        }
        return r;
    }

    public static void Init()
    {
        try { Lang = SettingsStore.Load().Lang == "en" ? "en" : "vi"; }
        catch (Exception ex) { Logger.Error("Không đọc được ngôn ngữ, dùng Tiếng Việt", ex); Lang = "vi"; }
    }

    /// <summary>Chỉ cho tự kiểm tra: ép ngôn ngữ (không lưu vào cài đặt) để các câu so chữ tiếng Việt luôn đúng.</summary>
    public static void ForceLang(string lang) => Lang = lang == "en" ? "en" : "vi";

    public static void Set(string lang)
    {
        lang = lang == "en" ? "en" : "vi";
        if (lang == Lang) return;
        Lang = lang;
        try { var st = SettingsStore.Load(); st.Lang = lang; SettingsStore.Save(st); }
        catch (Exception ex) { Logger.Error("Không lưu được ngôn ngữ", ex); }
        ApplyAll();
        Changed?.Invoke();
    }

    /// <summary>Chữ tiếng Việt gốc → chữ theo ngôn ngữ đang chọn. Không có bản dịch thì trả lại nguyên chữ gốc.</summary>
    public static string T(string vi) => IsEn && vi != null && En.TryGetValue(vi, out var e) ? e : vi!;

    /// <summary>Như <see cref="T"/> cho chuỗi có chỗ trống {0}, {1}...: dịch mẫu rồi mới điền số liệu.</summary>
    public static string TF(string viFormat, params object?[] args) => string.Format(T(viFormat), args);

    /// <summary>Mẫu hiện cho ô chọn có dữ liệu lưu bằng tiếng Việt: chỉ chữ hiện lên được dịch, giá trị chọn vẫn là khoá gốc.</summary>
    public static IDataTemplate Items => new FuncDataTemplate<string>((v, _) => new TextBlock { Text = T(v ?? "") });

    /// <summary>Dịch mọi cửa sổ đang mở.</summary>
    public static void ApplyAll()
    {
        try
        {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
                foreach (var w in d.Windows.ToList()) Apply(w);
        }
        catch (Exception ex) { Logger.Error("Dịch các cửa sổ lỗi", ex); }
    }

    /// <summary>Dịch một màn hoặc hộp thoại (cả chữ nằm sâu bên trong). Gọi lại bao nhiêu lần cũng được; đổi qua lại hai ngôn ngữ đều đúng.</summary>
    public static void Apply(Control? root)
    {
        if (root == null) return;
        try
        {
            Translate(root);
            foreach (var l in root.GetLogicalDescendants().ToList())
                if (l is Control c) Translate(c);
        }
        catch (Exception ex) { Logger.Error("Dịch giao diện lỗi", ex); }
    }

    static void Translate(Control c)
    {
        switch (c)
        {
            case TextBlock tb: Tr(tb, "text", tb.Text, v => tb.Text = v); break;
            case TextBox bx: Tr(bx, "mark", bx.Watermark, v => bx.Watermark = v); break;
            case IconLabel il: Tr(il, "icon", il.Text, v => il.Text = v); break;
            case Window w: Tr(w, "title", w.Title, v => w.Title = v); break;
        }
        if (c is ContentControl cc && cc.Content is string s) Tr(cc, "content", s, v => cc.Content = v);
        if (c is HeaderedContentControl hc && hc.Header is string hs) Tr(hc, "header", hs, v => hc.Header = v);
        if (c is MenuItem mi && mi.Header is string ms) Tr(mi, "header", ms, v => mi.Header = v);
        if (ToolTip.GetTip(c) is string tip) Tr(c, "tip", tip, v => ToolTip.SetTip(c, v));
        var an = AutomationProperties.GetName(c);
        if (!string.IsNullOrEmpty(an)) Tr(c, "auto", an, v => AutomationProperties.SetName(c, v));
        // Menu nổi (Flyout) chưa nằm trong cây giao diện khi chưa mở, nên đi vào nội dung của nó
        if (c is Button { Flyout: Flyout { Content: Control fc } })
        {
            Translate(fc);
            foreach (var l in fc.GetLogicalDescendants().ToList())
                if (l is Control x) Translate(x);
        }
    }

    static void Tr(AvaloniaObject o, string slot, string? cur, Action<string> set)
    {
        if (string.IsNullOrEmpty(cur)) return;
        var rec = Seen.GetOrCreateValue(o);
        string vi;
        if (rec.TryGetValue(slot, out var p) && p.Shown == cur) vi = p.Vi;                 // chữ này do Loc đặt: về khoá gốc đã nhớ
        else if (Rev.TryGetValue(cur, out var r) && r != null) vi = r;                      // chữ tiếng Anh do code gán
        else vi = cur;                                                                      // chữ gốc (hoặc chữ không có trong bảng)
        string shown = IsEn ? T(vi) : vi;
        rec[slot] = new Pair { Vi = vi, Shown = shown };
        if (shown != cur) set(shown);
    }
}
