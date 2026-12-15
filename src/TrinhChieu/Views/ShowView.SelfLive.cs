using Avalonia.Threading;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>9.3c: màn chiếu theo dõi bộ phát tự động của app (không qua OBS): đồng hồ livestream chạy theo trạng thái thật, lỗi thì báo ngay (hộp thoại có thể đang đóng).</summary>
public partial class ShowView
{
    bool _selfLiveWasOn;

    void HookSelfLive()
    {
        // 9.4b: không ghi được bản dự phòng thì báo to, kể cả khi hộp phát đã đóng
        SelfLive.RecordWarned += msg => Dispatcher.UIThread.Post(() => MainWindow.Current?.Toast(msg, 10));
        // 9.5: máy yếu: báo to cho người chiếu biết, kể cả khi hộp phát đã đóng
        SelfLive.QualityLowered += msg => Dispatcher.UIThread.Post(() => MainWindow.Current?.Toast(Loc.T("LIVESTREAM ĐÃ HẠ XUỐNG 720p. ") + msg, 12));
        SelfLive.LoadWarned += msg => Dispatcher.UIThread.Post(() => MainWindow.Current?.Toast(msg, 12));
        SelfLive.StateChanged += (st, msg) => Dispatcher.UIThread.Post(() =>
        {
            ServiceState.LiveOn = st is LiveStreamer.State.Starting or LiveStreamer.State.Live or LiveStreamer.State.Reconnecting;   // 10.2
            try
            {
                if (st == LiveStreamer.State.Reconnecting)
                {
                    // 9.4a: đồng hồ livestream vẫn chạy (buổi phát chưa kết thúc); chỉ báo to cho người chiếu biết
                    MainWindow.Current?.Toast(Loc.T("MẤT KẾT NỐI LIVESTREAM. ") + msg, 8);
                }
                else if (st == LiveStreamer.State.Live && _selfLiveWasOn)
                {
                    MainWindow.Current?.Toast("Đã nối lại livestream.", 4);
                }
                else if (st == LiveStreamer.State.Live && !_selfLiveWasOn)
                {
                    _selfLiveWasOn = true;
                    _liveTimer.Restart(); UpdateClock();
                    MainWindow.Current?.Toast("Đã lên sóng (phát bằng app)");
                }
                else if (st is LiveStreamer.State.Idle or LiveStreamer.State.Failed && _selfLiveWasOn)
                {
                    _selfLiveWasOn = false;
                    _liveTimer.Stop(); UpdateClock();
                    MainWindow.Current?.Toast(st == LiveStreamer.State.Failed ? Loc.T("PHÁT BỊ NGẮT: ") + msg : Loc.T("Đã dừng phát"), st == LiveStreamer.State.Failed ? 10 : 2.8);
                }
                else if (st == LiveStreamer.State.Failed)
                    MainWindow.Current?.Toast(Loc.T("Phát không được: ") + msg, 10);
            }
            catch (Exception ex) { Logger.Error("Cập nhật màn chiếu theo trạng thái phát lỗi", ex); }
        });
    }
}
