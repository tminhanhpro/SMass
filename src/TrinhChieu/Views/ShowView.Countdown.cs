using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>12.8: đếm ngược trên tivi. Là một "màn phủ" như đen/trắng: bấm Tới/Lui hoặc bấm nút lần nữa thì về slide.</summary>
public partial class ShowView
{
    bool _counting;
    string _countTime = "", _countNote = "";
    DispatcherTimer? _countTimer;

    string CountText => Countdown.Format(Countdown.Remaining(_countTime, DateTime.Now));

    void UseCountdown(ServiceOrder o)
    {
        StopCountdown();
        _countTime = o.CountdownTime;
        _countNote = o.CountdownNote;
    }

    async void OnCountdown(object? s, RoutedEventArgs e)
    {
        try
        {
            if (_counting) { StopCountdown(); RefreshAll(); return; }
            CountBtn.IsChecked = false;
            if (Countdown.Normalize(_countTime) == null)
            {
                if (MainWindow.Current is not { } win) return;
                var r = await CountdownDialog.AskAsync(win, _countTime, _countNote);
                if (r == null || r.Time.Length == 0) return;
                (_countTime, _countNote) = (r.Time, r.Note);
            }
            BlackBtn.IsChecked = WhiteBtn.IsChecked = ParishBtn.IsChecked = false;
            _counting = true;
            CountBtn.IsChecked = true;
            if (_countTimer == null)
            {
                _countTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                // chỉ vẽ lại khi con số đổi
                _countTimer.Tick += (_, _) => { if (_counting && !(LiveCoverText.Text ?? "").EndsWith("\n" + CountText)) { ApplyCover(); UpdateOutput(); } };
            }
            _countTimer.Start();
            RefreshAll();
        }
        catch (Exception ex) { Logger.Error("Đếm ngược lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không bật được đếm ngược: ") + ex.Message); }
    }

    void StopCountdown()
    {
        _counting = false;
        _countTimer?.Stop();
        CountBtn.IsChecked = false;
    }
}
