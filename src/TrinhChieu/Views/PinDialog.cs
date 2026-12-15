using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>Bước 3.11: hộp hỏi PIN, đặt PIN, quên PIN. Dựng bằng code nên không có file .axaml. Esc là huỷ.</summary>
public sealed class PinDialog : Window
{
    readonly StackPanel _body = new() { Spacing = 10, Margin = new Thickness(20) };
    readonly TextBlock _note = new() { TextWrapping = TextWrapping.Wrap };

    PinDialog()
    {
        Title = Loc.T("Mã PIN");
        Width = 400;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = _body;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(false); };
    }

    /// <summary>true nếu được làm: chưa đặt PIN, hoặc nhập đúng PIN.</summary>
    public static async Task<bool> AllowAsync(Window owner, string action)
    {
        if (!PinService.Instance.IsSet) return true;
        var d = new PinDialog();
        d.AskPin(action);
        return await d.ShowDialog<bool>(owner);
    }

    /// <summary>Đặt, đổi hoặc bỏ PIN. Đang có PIN thì phải nhập PIN cũ trước.</summary>
    public static async Task ManageAsync(Window owner)
    {
        if (!await AllowAsync(owner, Loc.T("đổi hoặc bỏ PIN"))) return;
        var d = new PinDialog();
        d.AskNew();
        await d.ShowDialog<bool>(owner);
    }

    void Start(string heading)
    {
        _body.Children.Clear();
        _note.Text = "";
        _body.Children.Add(new TextBlock { Text = heading, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
    }

    TextBox Box(string hint, bool secret, Action onEnter)
    {
        var t = new TextBox { Watermark = hint };
        if (secret) t.PasswordChar = '•';
        t.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; onEnter(); } };
        _body.Children.Add(t);
        return t;
    }

    void Buttons(params (string Text, Action Run)[] items)
    {
        var p = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var (text, run) in items)
        {
            var b = new Button { Content = text };
            b.Classes.Add("chip");
            b.Click += (_, _) => run();
            p.Children.Add(b);
        }
        _body.Children.Add(_note);
        _body.Children.Add(p);
    }

    void Fail(PinService.Check r, string wrong) => _note.Text = r == PinService.Check.Wait ? Loc.T("Sai quá nhiều lần, đợi 30 giây rồi thử lại.") : wrong;

    void AskPin(string action)
    {
        Start(Loc.TF("Nhập PIN để {0}", Loc.T(action)));
        TextBox? box = null;
        void Ok()
        {
            var r = PinService.Instance.Verify(box!.Text ?? "");
            if (r == PinService.Check.Ok) Close(true); else { Fail(r, Loc.T("PIN không đúng.")); box.Text = ""; }
        }
        box = Box("PIN", true, Ok);
        Buttons((Loc.T("Quên PIN"), AskRecovery), (Loc.T("Huỷ"), () => Close(false)), (Loc.T("Đồng ý"), Ok));
        Opened += (_, _) => box.Focus();
    }

    void AskRecovery()
    {
        Start(Loc.T("Quên PIN: nhập mã đặt lại đã chép lúc đặt PIN"));
        TextBox? box = null;
        void Ok()
        {
            var r = PinService.Instance.Reset(box!.Text ?? "");
            if (r == PinService.Check.Ok) { MainWindow.Current?.Toast(Loc.T("Đã bỏ PIN. Vào Cài đặt để đặt PIN mới."), 6); Close(true); }
            else Fail(r, Loc.T("Mã đặt lại không đúng."));
        }
        box = Box("XXXX-XXXX", false, Ok);
        _body.Children.Add(new TextBlock { Text = Loc.T("Mất cả mã đặt lại: đóng app, xoá file %AppData%\\TrinhChieu\\pin.json rồi mở lại."), TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 12 });
        Buttons((Loc.T("Huỷ"), () => Close(false)), (Loc.T("Bỏ PIN"), Ok));
        box.Focus();
    }

    void AskNew()
    {
        Start(Loc.T("Đặt PIN mới (4 đến 8 chữ số)"));
        TextBox? a = null, b = null;
        void Save()
        {
            if (!PinService.ValidPin(a!.Text)) { _note.Text = Loc.T("PIN phải gồm 4 đến 8 chữ số."); return; }
            if (a.Text != b!.Text) { _note.Text = Loc.T("Hai lần nhập không giống nhau."); return; }
            try { ShowCode(PinService.Instance.Set(a.Text!)); }
            catch (Exception ex) { Logger.Error("Không lưu được PIN", ex); _note.Text = Loc.T("Không lưu được PIN: ") + ex.Message; }
        }
        a = Box(Loc.T("PIN mới"), true, () => b!.Focus());
        b = Box(Loc.T("Nhập lại PIN"), true, Save);
        var buttons = new List<(string, Action)> { (Loc.T("Huỷ"), () => Close(false)) };
        if (PinService.Instance.IsSet)
            buttons.Add((Loc.T("Bỏ PIN"), () => { PinService.Instance.Remove(); MainWindow.Current?.Toast(Loc.T("Đã bỏ PIN")); Close(true); }));
        buttons.Add((Loc.T("Lưu PIN"), Save));
        Buttons(buttons.ToArray());
        Opened += (_, _) => a.Focus();
    }

    void ShowCode(string code)
    {
        Start(Loc.T("Đã đặt PIN. Chép mã đặt lại này ra giấy, app chỉ hiện một lần:"));
        _body.Children.Add(new TextBox { Text = code, IsReadOnly = true, FontSize = 24 });
        Buttons((Loc.T("Đã chép xong"), () => Close(true)));
    }
}
