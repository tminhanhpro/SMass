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
        Title = "Kiểm tra trước lễ";
        Width = 720; Height = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var back = new Button { Content = "← QUAY LẠI" };
        back.Classes.Add("back");
        back.Click += (_, _) => Close();
        var list = new StackPanel { Spacing = 10, Margin = new Thickness(16) };
        list.Children.Add(back);

        void Row(bool ok, string text) => list.Children.Add(new TextBlock
        {
            Text = (ok ? "✔  " : "✖  ") + text, FontSize = 18, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.Parse(ok ? "#1B9E4B" : "#E00000"))
        });
        void Try(string name, Action check)
        {
            try { check(); }
            catch (Exception ex) { Logger.Error("Kiểm tra trước lễ: " + name, ex); Row(false, name + ": không kiểm tra được"); }
        }

        Try("Màn hình", () => Row(owner.Screens.ScreenCount >= 2,
            owner.Screens.ScreenCount >= 2 ? "Đã thấy màn hình thứ hai" : "Chưa thấy tivi / máy chiếu"));
        Try("PowerPoint", () => { var p = PowerPointService.Instance.Check(); Row(p.State == PptState.Installed, p.Summary); });
        Try("File bài hát", () =>
        {
            var slots = OrderStore.Instance.Current().Slots.Where(x => !x.Empty).ToList();
            var missing = slots.Where(x => !File.Exists(x.Path)).Select(x => x.Title).ToList();
            Row(slots.Count > 0 && missing.Count == 0, slots.Count == 0 ? "Lễ đang soạn chưa có bài"
                : missing.Count == 0 ? $"Đủ file cho {slots.Count} bài" : "THIẾU FILE: " + string.Join(", ", missing));
        });
        Try("Font", () =>
        {
            var installed = FontManager.Current.SystemFonts.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var miss = OrderStore.Instance.Current().Slots.Where(x => !x.Empty && File.Exists(x.Path))
                .Select(x => FontChecker.Check(x.Path, installed)).Where(r => r.Checked)
                .SelectMany(r => r.Missing).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            Row(miss.Count == 0, miss.Count == 0 ? "Không thiếu font (file .pptx)" : "Thiếu font: " + string.Join(", ", miss));
        });
        Try("Ổ đĩa", () =>
        {
            var free = new DriveInfo(Path.GetPathRoot(Path.GetTempPath())!).AvailableFreeSpace / 1e9;
            Row(free >= 2, $"Ổ đĩa còn trống {free:0.0} GB");
        });
        Try("Pin", () =>
        {
            if (!OperatingSystem.IsWindows() || !GetSystemPowerStatus(out var p)) { Row(false, "Không đọc được nguồn điện"); return; }
            Row(p.Ac == 1, p.Ac == 1 ? "Đang cắm điện" : "CHƯA CẮM ĐIỆN" + (p.Percent <= 100 ? $" · pin {p.Percent}%" : ""));
        });
        Try("Mạng", () => Row(NetworkInterface.GetIsNetworkAvailable(),
            NetworkInterface.GetIsNetworkAvailable() ? "Có kết nối mạng" : "Không có mạng (chiếu trong nhà thờ vẫn được)"));

        // 8.5: OBS và luồng phát. Chỉ hỏi khi đã bật OBS ở Cài đặt > Livestream; chạy nền nên hộp mở ngay.
        if (ObsPreCheck.Enabled)
        {
            var wait = new TextBlock { Text = "…  Đang kiểm tra OBS", FontSize = 18, FontWeight = FontWeight.Bold };
            list.Children.Add(wait);
            Opened += async (_, _) =>
            {
                try
                {
                    var items = await ObsPreCheck.RunAsync();
                    list.Children.Remove(wait);
                    foreach (var it in items) Row(it.Ok, it.Text);
                }
                catch (Exception ex) { Logger.Error("Kiểm tra trước lễ: OBS", ex); wait.Text = "✖  OBS: không kiểm tra được"; }
            };
        }
        else list.Children.Add(new TextBlock { Text = "OBS: chưa bật (bỏ qua nếu không phát trực tiếp)", FontSize = 16, Opacity = 0.7, TextWrapping = TextWrapping.Wrap });

        Content = new ScrollViewer { Content = list };
    }

    public static Task ShowAsync(Window owner) => new PreCheckDialog(owner).ShowDialog(owner);
}
