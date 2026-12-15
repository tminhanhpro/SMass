using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>5.8: kiểm tra trước lễ. Xanh là đạt, đỏ là cần xử lý.</summary>
public sealed class PreCheckDialog : Window
{
    [StructLayout(LayoutKind.Sequential)]
    struct Power { public byte Ac, Flag, Percent, Saver; public int Life, FullLife; }

    [DllImport("kernel32.dll")]
    static extern bool GetSystemPowerStatus(out Power p);

    PreCheckDialog(Window owner)
    {
        Title = Loc.T("Kiểm tra trước lễ");
        Width = 720; Height = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var back = new Button { Content = Loc.T("← QUAY LẠI") };
        back.Classes.Add("back");
        back.Click += (_, _) => Close();
        var list = new StackPanel { Spacing = 10, Margin = new Thickness(16) };
        list.Children.Add(back);

        void Row(bool ok, string text) => list.Children.Add(new TextBlock
        {
            Text = (ok ? "✔  " : "✖  ") + Loc.T(text), FontSize = 18, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.Parse(ok ? "#1B9E4B" : "#E00000"))
        });
        void Try(string name, Action check)
        {
            try { check(); }
            catch (Exception ex) { Logger.Error("Kiểm tra trước lễ: " + name, ex); Row(false, Loc.T(name) + Loc.T(": không kiểm tra được")); }
        }

        Try("Màn hình", () => Row(owner.Screens.ScreenCount >= 2,
            owner.Screens.ScreenCount >= 2 ? Loc.T("Đã thấy màn hình thứ hai") : Loc.T("Chưa thấy tivi / máy chiếu")));
        Try("PowerPoint", () => { var p = PowerPointService.Instance.Check(); Row(p.State == PptState.Installed, p.Summary); });
        Try("File bài hát", () =>
        {
            var slots = OrderStore.Active(OrderStore.Instance.Current()).Slots.Where(x => !x.Empty).ToList();
            var missing = slots.Where(x => !File.Exists(x.Path)).Select(x => x.Title).ToList();
            Row(slots.Count > 0 && missing.Count == 0, slots.Count == 0 ? Loc.T("Lễ đang soạn chưa có bài")
                : missing.Count == 0 ? Loc.TF("Đủ file cho {0} bài", slots.Count) : Loc.T("THIẾU FILE: ") + string.Join(", ", missing));
        });
        // 12.16: nội dung buổi lễ
        Try("Phần chưa có bài", () =>
        {
            var empty = OrderStore.Active(OrderStore.Instance.Current()).Slots.Where(x => x.Empty).Select(x => x.Part).ToList();
            Row(empty.Count == 0, empty.Count == 0 ? Loc.T("Phần nào cũng đã có bài") : Loc.T("Chưa có bài: ") + string.Join(", ", empty.Select(Loc.T)));
        });
        Try("Cỡ chữ", () =>
        {
            var bad = OrderStore.Active(OrderStore.Instance.Current()).Slots
                .Where(x => !x.Empty && File.Exists(x.Path) && DeckKind.IsOpenXml(x.Path))
                .Select(x => (x.Title, R: SlideTextCheck.Check(x.Path)))
                .Where(x => x.R.Checked && x.R.Issues.Count > 0)
                .Select(x => Loc.TF("{0} (slide {1})", x.Title, string.Join(", ", x.R.Issues.Select(i => i.Slide).Distinct()))).ToList();
            Row(bad.Count == 0, bad.Count == 0 ? Loc.T("Không thấy slide chữ quá nhỏ hoặc tràn khung") : Loc.T("Chữ quá nhỏ hoặc tràn: ") + string.Join("; ", bad));
        });
        Try("Font", () =>
        {
            var installed = FontManager.Current.SystemFonts.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var miss = OrderStore.Active(OrderStore.Instance.Current()).Slots.Where(x => !x.Empty && File.Exists(x.Path))
                .Select(x => FontChecker.Check(x.Path, installed)).Where(r => r.Checked)
                .SelectMany(r => r.Missing).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            Row(miss.Count == 0, miss.Count == 0 ? Loc.T("Không thiếu font (file .pptx, .ppsx)") : Loc.T("Thiếu font: ") + string.Join(", ", miss) + AppFonts.HintFor(miss));
        });
        Try("Font SMass", () =>   // 13.5b
        {
            if (!FontInstaller.Supported) { Row(true, Loc.T("Bộ font SMass: bỏ qua (cần Windows 10 bản 1809 trở lên)")); return; }
            bool on = FontInstaller.IsInstalled();
            Row(on, Loc.T(on ? "Đã cài bộ font SMass cho PowerPoint" : "CHƯA CÀI bộ font SMass: vào Cài đặt > Giao diện > Cài bộ font của SMass (chỉ cần nếu bài dùng font Be Vietnam Pro)"));
        });
        Try("Ổ đĩa", () =>
        {
            var free = new DriveInfo(Path.GetPathRoot(Path.GetTempPath())!).AvailableFreeSpace / 1e9;
            Row(free >= 2, Loc.TF("Ổ đĩa còn trống {0:0.0} GB", free));
        });
        Try("Pin", () =>
        {
            if (!OperatingSystem.IsWindows() || !GetSystemPowerStatus(out var p)) { Row(false, Loc.T("Không đọc được nguồn điện")); return; }
            Row(p.Ac == 1, p.Ac == 1 ? Loc.T("Đang cắm điện") : Loc.T("CHƯA CẮM ĐIỆN") + (p.Percent <= 100 ? Loc.TF(" · pin {0}%", p.Percent) : ""));
        });
        Try("Mạng", () => Row(NetworkInterface.GetIsNetworkAvailable(),
            NetworkInterface.GetIsNetworkAvailable() ? Loc.T("Có kết nối mạng") : Loc.T("Không có mạng (chiếu trong nhà thờ vẫn được)")));

        // 8.5: OBS và luồng phát. Chỉ hỏi khi đã bật OBS ở Cài đặt > Livestream; chạy nền nên hộp mở ngay.
        if (ObsPreCheck.Enabled)
        {
            var wait = new TextBlock { Text = Loc.T("…  Đang kiểm tra OBS"), FontSize = 18, FontWeight = FontWeight.Bold };
            list.Children.Add(wait);
            Opened += async (_, _) =>
            {
                try
                {
                    var items = await ObsPreCheck.RunAsync();
                    list.Children.Remove(wait);
                    foreach (var it in items) Row(it.Ok, it.Text);
                }
                catch (Exception ex) { Logger.Error("Kiểm tra trước lễ: OBS", ex); wait.Text = Loc.T("✖  OBS: không kiểm tra được"); }
            };
        }
        else list.Children.Add(new TextBlock { Text = Loc.T("OBS: chưa bật (bỏ qua nếu không phát trực tiếp)"), FontSize = 16, Opacity = 0.7, TextWrapping = TextWrapping.Wrap });

        Content = new ScrollViewer { Content = list };
    }

    public static Task ShowAsync(Window owner) => new PreCheckDialog(owner).ShowDialog(owner);
}
