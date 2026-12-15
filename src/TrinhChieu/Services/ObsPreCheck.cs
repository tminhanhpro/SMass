using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>8.5: kiểm tra OBS và luồng phát cho màn "Kiểm tra trước lễ". Không đọc, không hiện khoá luồng.</summary>
public static class ObsPreCheck
{
    public sealed record Item(bool Ok, string Text);

    public static bool Enabled => ObsClient.Load().Enabled;

    public static async Task<List<Item>> RunAsync()
    {
        var items = new List<Item>();

        // 1. Kết nối OBS
        try
        {
            var ver = await ObsClient.Request("GetVersion");
            string v = ver.ValueKind == JsonValueKind.Object && ver.TryGetProperty("obsVersion", out var ov) ? ov.GetString() ?? "" : "";
            items.Add(new Item(true, Loc.T("OBS đã kết nối") + (v.Length > 0 ? Loc.TF(" (phiên bản {0})", v) : "")));
        }
        catch (Exception ex)
        {
            Logger.Error("Kiểm tra OBS: không kết nối", ex);
            items.Add(new Item(false, Loc.T("OBS: chưa kết nối được. Mở OBS rồi kiểm tra Cài đặt > Livestream (địa chỉ, mật khẩu)")));
            return items; // không kết nối thì các mục sau vô nghĩa
        }

        // 2. Cảnh SMass và hai nguồn
        try
        {
            var list = await ObsClient.Request("GetSceneList");
            bool hasScene = list.GetProperty("scenes").EnumerateArray().Any(s => s.GetProperty("sceneName").GetString() == "SMass");
            if (!hasScene) items.Add(new Item(false, Loc.T("OBS chưa có cảnh \"SMass\". Vào Phát trực tiếp > \"Tạo cảnh SMass\"")));
            else
            {
                var inputs = await ObsClient.Request("GetSceneItemList", new { sceneName = "SMass" });
                var names = inputs.GetProperty("sceneItems").EnumerateArray().Select(i => i.GetProperty("sourceName").GetString()).ToHashSet();
                bool slide = names.Contains("SMass Slide");
                items.Add(new Item(slide, slide ? Loc.T("Cảnh SMass có nguồn slide") : Loc.T("Cảnh SMass thiếu nguồn \"SMass Slide\". Bấm lại \"Tạo cảnh SMass\"")));
            }
        }
        catch (Exception ex)
        {
            Logger.Error("Kiểm tra OBS: cảnh", ex);
            items.Add(new Item(false, Loc.T("OBS: không đọc được danh sách cảnh")));
        }

        // 3. Luồng phát (đích YouTube/Facebook): chỉ kiểm tra có điền, không hiện khoá
        try
        {
            var svc = await ObsClient.Request("GetStreamServiceSettings");
            var set = svc.GetProperty("streamServiceSettings");
            string type = svc.TryGetProperty("streamServiceType", out var t) ? t.GetString() ?? "" : "";
            bool hasKey = set.TryGetProperty("key", out var k) && !string.IsNullOrWhiteSpace(k.GetString());
            bool hasServer = type != "rtmp_custom" || (set.TryGetProperty("server", out var sv) && !string.IsNullOrWhiteSpace(sv.GetString()));
            bool ok = hasKey && hasServer;
            items.Add(new Item(ok, ok ? Loc.T("Đã khai báo luồng phát trong OBS (khoá luồng không hiện ở đây)")
                : Loc.T("OBS chưa có luồng phát: vào OBS > Cài đặt > Luồng phát, điền máy chủ và khoá luồng")));
        }
        catch (Exception ex)
        {
            Logger.Error("Kiểm tra OBS: luồng phát", ex);
            items.Add(new Item(false, Loc.T("OBS: không đọc được cài đặt luồng phát")));
        }

        // 4. Đang phát sẵn?
        try
        {
            bool live = (await ObsClient.Request("GetStreamStatus")).GetProperty("outputActive").GetBoolean();
            items.Add(new Item(true, live ? Loc.T("OBS ĐANG PHÁT (chủ ý thì bỏ qua)") : Loc.T("OBS chưa phát (đúng, bấm Bắt đầu khi tới giờ lễ)")));
        }
        catch (Exception ex) { Logger.Error("Kiểm tra OBS: trạng thái phát", ex); }

        return items;
    }
}
