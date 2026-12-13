namespace TrinhChieu.Services;

/// <summary>8.2: đưa slide và chữ chạy sang cảnh "SMass" trong OBS.</summary>
public static class ObsSlides
{
    const string Scene = "SMass", Slide = "SMass Slide", Ticker = "SMass Chu chay";
    static string? _want, _sent;
    static bool _busy;

    public static async Task SetupAsync(bool tickerOn, string text)
    {
        await ObsClient.Request("CreateScene", new { sceneName = Scene }, true);
        await ObsClient.Request("CreateInput", new { sceneName = Scene, inputName = Slide, inputKind = "image_source" }, true);
        await ObsClient.Request("CreateInput", new { sceneName = Scene, inputName = Ticker, inputKind = "text_gdiplus_v3" }, true);
        await ObsClient.Request("CreateSourceFilter", new { sourceName = Ticker, filterName = "Cuon", filterKind = "scroll_filter", filterSettings = new { speed_x = 120 } }, true);
        bool on = tickerOn && text.Length > 0;
        await ObsClient.Request("SetInputSettings", new { inputName = Ticker, inputSettings = new { text = on ? text + "          " : "" } });
        _sent = null;
    }

    /// <summary>Gọi trên luồng giao diện. Đổi nhanh nhiều slide thì chỉ gửi cái mới nhất. null = màn trống.</summary>
    public static async void Show(string? image)
    {
        _want = image ?? "";
        if (_busy || !ObsClient.Load().Enabled) return;
        _busy = true;
        try
        {
            while (_want != _sent)
            {
                string next = _want!;
                await ObsClient.Request("SetInputSettings", new { inputName = Slide, inputSettings = new { file = next } });
                _sent = next;
            }
        }
        catch (Exception ex) { Logger.Error("Gửi slide sang OBS lỗi", ex); }
        finally { _busy = false; }
    }
}
