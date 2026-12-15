using Avalonia.Automation;
using Avalonia.Controls;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

/// <summary>13.1: nút nào chưa dùng được thì mờ đi và chú thích nói rõ vì sao. Nút vẫn bấm được (báo lý do bằng thông báo ngắn) nên chú thích luôn hiện.</summary>
public partial class ShowView
{
    const string NoFileWhy = "Chưa dùng được: bài này chưa có file .pptx. Bấm nút Mở file .pptx ở đầu hàng để gắn file";

    PptState _pptState;
    DateTime _pptStateAt = DateTime.MinValue;

    /// <summary>Đọc registry không quá một lần mỗi phút (mỗi lần kiểm tra đều ghi nhật ký).</summary>
    bool PowerPointInstalled()
    {
        if (DateTime.Now - _pptStateAt > TimeSpan.FromMinutes(1))
        {
            _pptState = PowerPointService.Instance.Check().State;
            _pptStateAt = DateTime.Now;
        }
        return _pptState == PptState.Installed;
    }

    static void SetBtn(Button b, bool ok, string tip, string why)
    {
        b.Opacity = ok ? 1 : 0.45;
        string t = Loc.T(ok ? tip : why);
        ToolTip.SetTip(b, t);
        AutomationProperties.SetName(b, t);
    }

    void RefreshToolbar()
    {
        try
        {
            bool hasFile = _deckPath.TryGetValue(_item, out var path);
            bool ppt = hasFile && PowerPointInstalled();
            SetBtn(EditPptBtn, ppt, "Sửa bài này trong PowerPoint (app sao lưu trước rồi mở bản làm việc)",
                hasFile ? "Chưa dùng được: máy này chưa có Microsoft PowerPoint" : NoFileWhy);
            SetBtn(SavePptBtn, hasFile, "Lưu thay đổi đè lên file gốc, app giữ lại 3 bản cũ gần nhất", NoFileWhy);
            bool hasBackup = hasFile && BackupService.List(path!).Count > 0;
            SetBtn(RestoreBtn, hasBackup, "Khôi phục một trong 3 bản cũ của file này",
                hasFile ? "Chưa dùng được: file này chưa có bản sao lưu nào" : NoFileWhy);
            bool canMark = hasFile && _refrain.ContainsKey(_item) && _deckIds.TryGetValue(_item, out var ids) && _sel < ids.Length;
            SetBtn(MarkBtn, canMark, "Đánh dấu hoặc bỏ đánh dấu slide đang chọn là điệp khúc (ĐK)", NoFileWhy);
            SetBtn(ResumeBtn, File.Exists(ResumeFile), "Mở lại lễ đang chiếu dở lần trước",
                "Chưa dùng được: chưa có lễ nào chiếu dở");
        }
        catch (Exception ex) { Logger.Error("Cập nhật hàng nút lỗi", ex); }
    }
}
