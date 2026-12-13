using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

public partial class ShowView
{
    PhoneDialog? _phone;

    void OnPhone(object? s, RoutedEventArgs e)
    {
        try
        {
            if (MainWindow.Current is not { } win) return;
            RemoteServer.Handler = c => Dispatcher.UIThread.InvokeAsync(() => PhoneCommand(c)).GetTask();
            RemoteServer.Start();
            if (_phone != null) { _phone.Activate(); return; }
            _phone = new PhoneDialog();
            _phone.Closed += (_, _) => _phone = null;
            _phone.Show(win);
        }
        catch (Exception ex) { Logger.Error("Bật điều khiển điện thoại lỗi", ex); MainWindow.Current?.Toast("Không bật được: " + ex.Message); }
    }

    /// <summary>6.2: lệnh từ điện thoại đi đúng đường của phím tắt khi GO. Đang EDIT hoặc đang hỏi kết thúc thì không đổi màn chiếu.</summary>
    (string, string) PhoneCommand(string c)
    {
        if (c == "page") return ("text/html", PhonePage);
        Key? key = c switch { "next" => Key.Right, "prev" => Key.Left, "black" => Key.B, _ => null };
        if (key is { } k && _go && !_confirmEnd && !_loadingOrder) OnGoKeys(new KeyEventArgs { Key = k });
        string info = !_go ? "Máy đang soạn (EDIT)" : BlackBtn.IsChecked == true ? "MÀN ĐEN"
            : ParishBtn.IsChecked == true ? "Hình giáo xứ" : WhiteBtn.IsChecked == true ? "MÀN TRẮNG" : "Đang chiếu";
        return ("application/json", System.Text.Json.JsonSerializer.Serialize(new { n = _live + 1, total = _slides.Length, info }));
    }

    const string PhonePage = """
<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>SMass</title><style>body{margin:0;padding:16px;background:#14141c;color:#fff;font-family:system-ui;text-align:center}
button{width:100%;margin-top:12px;border:0;border-radius:14px;font-size:28px;padding:22px;background:#2c2c3c;color:#fff;touch-action:manipulation}
#next{background:#7c5cff;padding:64px}#n{font-size:44px;margin:8px}</style>
<div id="n">–</div><div id="i">Đang kết nối...</div>
<button id="next">Tới ▶</button><button id="prev">◀ Lui</button><button id="black">Màn đen</button>
<script>
const k=new URLSearchParams(location.search).get('k');let busy=false;
async function send(c){if(busy)return;busy=true;try{
const r=await fetch('/api?k='+k+'&c='+c,{signal:AbortSignal.timeout(4000)});
if(r.status==403){i.textContent='Đã bị ngắt. Quét lại mã QR';return}
const d=await r.json();n.textContent=d.n+' / '+d.total;i.textContent=d.info}
catch(e){i.textContent='Mất kết nối, đang thử lại...'}finally{busy=false}}
for(const b of document.querySelectorAll('button'))b.onclick=()=>send(b.id);
send('state');setInterval(()=>send('state'),1500);
</script></html>
""";
}
