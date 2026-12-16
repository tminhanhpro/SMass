using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TrinhChieu.Services;

namespace TrinhChieu.Views;

public partial class ShowView
{
    PhoneDialog? _phone;
    readonly Dictionary<string, string> _phoneText = new();

    // bài nhập từ PowerPoint chỉ có ảnh, nên chữ phải đọc từ file
    string PhoneLine(int j)
    {
        if (j < 0 || j >= _slides.Length) return "";
        if (_slides[j].Text.Length > 0) return _slides[j].Text;
        if (!_deckPath.TryGetValue(_item, out var path) || !_deckIds.TryGetValue(_item, out var ids) || j >= ids.Length
            || !DeckKind.IsOpenXml(path)) return "";
        try
        {
            var key = $"{path}|{ids[j]}|{File.GetLastWriteTimeUtc(path).Ticks}";
            if (!_phoneText.TryGetValue(key, out var text))
                _phoneText[key] = text = string.Join("\n", SlideEditor.Read(path, ids[j]).Select(l => l.Text));
            return text;
        }
        catch (Exception ex) { Logger.Error("Đọc chữ cho điện thoại lỗi", ex); return ""; }
    }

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
        catch (Exception ex) { Logger.Error("Bật điều khiển điện thoại lỗi", ex); MainWindow.Current?.Toast(Loc.T("Không bật được: ") + ex.Message); }
    }

    /// <summary>6.2: lệnh từ điện thoại đi đúng đường của phím tắt khi GO. Đang EDIT hoặc đang hỏi kết thúc thì không đổi màn chiếu.</summary>
    (string, string) PhoneCommand(string c)
    {
        if (c == "page") return ("text/html", PhoneLang.Page(PhonePage));   // 14.9c
        Key? key = c switch { "next" => Key.Right, "prev" => Key.Left, "black" => Key.B, "white" => Key.W, _ => null };
        if (key is { } k && _go && !_confirmEnd && !_loadingOrder) OnGoKeys(new KeyEventArgs { Key = k });
        // 13.4: chữ chạy bật/tắt và đặt nhanh dòng chữ; dùng được cả khi EDIT vì không đổi slide
        if (c == "tick")
        {
            if (TickerDialog.Message.Length == 0) { if (!TickerDialog.On) { /* chưa có chữ để chạy */ } }
            else { TickerDialog.On = !TickerDialog.On; foreach (var o in AllOutputs()) o.ApplyTicker(); }
        }
        else if (c.StartsWith("tickmsg:"))
        {
            string msg = c[8..].Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (msg.Length > 200) msg = msg[..200];
            TickerDialog.Message = msg;
            if (msg.Length == 0) TickerDialog.On = false;
            foreach (var o in AllOutputs()) o.ApplyTicker();
        }
        // 13.4h: bật/tắt màn chiếu từ điện thoại (trang đã hỏi xác nhận). Không đổi slide nên dùng được cả khi EDIT.
        if (c == "screen") OnToggleOutput(null, new RoutedEventArgs());
        if (_go && !_confirmEnd && !_loadingOrder)
        {
            if (c == "parish") ToggleCover(ParishBtn);
            else if (c == "refrain") BackToRefrain();
            else if (c is "songprev" or "songnext")
                JumpSong(c == "songnext" ? 1 : -1);
            else if (c.StartsWith("item") && int.TryParse(c.AsSpan(4), out int to))
                JumpToItem(to);   // 13.4: chọn bài từ danh sách lễ (điện thoại đã hỏi lại)
            else if (c.StartsWith("slide") && int.TryParse(c.AsSpan(5), out int n))
            {
                if (n >= 1 && n <= _slides.Length) { if (Covered) ClearCover(); GoTo(n - 1); }
            }
        }
        string info = !_go ? Loc.T("Máy đang soạn (EDIT)") : BlackBtn.IsChecked == true ? Loc.T("MÀN ĐEN")
            : _counting ? Loc.T("Đếm ngược ") + CountText : ParishBtn.IsChecked == true ? Loc.T("Hình giáo xứ") : WhiteBtn.IsChecked == true ? Loc.T("MÀN TRẮNG") : Loc.T("Đang chiếu");
        var state = new Dictionary<string, object>
        {
            ["n"] = _live + 1, ["total"] = _slides.Length, ["info"] = info, ["cur"] = PhoneLine(_live), ["nxt"] = PhoneLine(_live + 1),
            ["song"] = _deckName.TryGetValue(_item, out var name) ? name : _parts.Length > _item ? Loc.T(_parts[_item]) : "",
            ["item"] = _item,
            ["lang"] = Loc.Lang,   // 14.9c: đổi ngôn ngữ trên máy chiếu thì điện thoại tải lại trang
            ["scr"] = _out != null,   // 13.4h: màn chiếu đang bật
            ["reh"] = _rehearsing,
            ["tick"] = TickerDialog.On && TickerDialog.Message.Length > 0,
            ["tm"] = TickerDialog.Message,
        };
        if (c == "order") state["order"] = PhoneOrder();   // danh sách lễ chỉ gửi khi điện thoại xin, không gửi mỗi 1,5 giây
        return ("application/json", System.Text.Json.JsonSerializer.Serialize(state));
    }

    /// <summary>13.4: danh sách bài trong lễ cho điện thoại: số thứ tự, phần lễ và tên bài.</summary>
    List<object> PhoneOrder()
    {
        var list = new List<object>();
        for (int i = 0; i < _parts.Length; i++)
        {
            string part = _parts[i];
            string name = _deckName.TryGetValue(i, out var dn) ? dn : "";
            list.Add(new { i, t = name.Length > 0 && name != part ? $"{i + 1}. {Loc.T(part)} · {name}" : $"{i + 1}. {Loc.T(part)}" });
        }
        return list;
    }

    internal const string PhonePage = """
<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>SMass</title><style>:root{--bg:#14141c;--fg:#fff;--bt:#2c2c3c;--dim:#aab;--z:1}html.light{--bg:#f2f2f7;--fg:#14141c;--bt:#dcdce6;--dim:#55556a}
body{margin:0;padding:16px;background:var(--bg);color:var(--fg);font-family:system-ui;text-align:center}
button{width:100%;margin-top:12px;border:0;border-radius:14px;font-size:28px;padding:22px;background:var(--bt);color:var(--fg);touch-action:manipulation}
#next{background:#7c5cff;color:#fff;padding:64px}#n{font-size:44px;margin:8px}
#cur{font-size:calc(26px*var(--z));white-space:pre-line;margin-top:8px}#nxt{font-size:calc(19px*var(--z));white-space:pre-line;color:var(--dim);margin-top:8px}
.ui{width:48%;font-size:20px;padding:14px;margin-top:20px}#scr{font-size:18px;color:var(--dim);margin:4px}</style>
<div id="t"></div><div id="song"></div><div id="n">–</div><div id="i">Đang kết nối...</div><div id="scr"></div>
<button id="lock">🔓 Khoá nút</button><div id="ro_" style="display:none;font-size:22px;padding:14px;border-radius:14px;background:#2c2c3c;margin-top:12px">👁 Chỉ xem · máy này không điều khiển được</div>
<div id="cur"></div><div id="nxt"></div>
<button id="next">Tới ▶</button><button id="prev">◀ Lui</button><button id="black">Màn đen</button><button id="white">Màn trắng</button><button id="parish">Hình giáo xứ</button><button id="refrain">Về điệp khúc</button>
<button id="songprev">⏮ Bài trước</button><button id="songnext">Bài sau ⏭</button>
<div style="margin-top:12px"><input id="num" type="number" inputmode="numeric" min="1" placeholder="Số slide" style="width:42%;font-size:24px;padding:16px;border-radius:12px;border:0;box-sizing:border-box"> <button id="goslide" style="width:52%">Đến slide</button></div>
<button id="order">📋 Danh sách lễ</button><div id="list"></div>
<button id="tick">Chữ chạy: tắt</button><button id="screen">Bật/tắt màn chiếu</button>
<div style="margin-top:12px"><input id="tm" type="text" maxlength="200" placeholder="Dòng chữ chạy" style="width:100%;font-size:22px;padding:14px;border-radius:12px;border:0;box-sizing:border-box"><button id="tmset">Đặt chữ chạy</button></div>
<div><button class="ui" id="zm">Chữ nhỏ hơn A−</button> <button class="ui" id="zp">Chữ lớn hơn A+</button><button class="ui" id="th" style="width:100%">☀/🌙 Đổi sáng / tối</button></div>
<script>
const k=new URLSearchParams(location.search).get('k');let busy=false;
let dev='';try{dev=localStorage.getItem('smd')||'';if(!dev){dev=Math.random().toString(36).slice(2,10);localStorage.setItem('smd',dev)}}catch(e){}
if(!dev)dev=Math.random().toString(36).slice(2,10);
const ua=navigator.userAgent;const dn=(/iPhone/.test(ua)?'iPhone':/iPad/.test(ua)?'iPad':/Android/.test(ua)?'Android':'Điện thoại')+' '+dev.slice(0,4);
let seq=Date.now();
async function send(c){if(busy)return;
if(c.startsWith('song')&&!confirm('Chuyển bài trên màn chiếu?'))return;
if(c=='screen'&&!confirm(scrOn?'TẮT màn chiếu? Tivi sẽ mất hình.':'Bật màn chiếu trên màn hình thứ hai?'))return;busy=true;try{
const r=await fetch('/api?k='+k+'&c='+c+'&d='+dev+'&n='+encodeURIComponent(dn)+'&s='+(++seq),{signal:AbortSignal.timeout(4000)});
if(r.status==403){i.textContent='Đã bị ngắt. Quét lại mã QR';return}
apply(await r.json(),c)
}
catch(e){i.textContent='Mất kết nối, đang thử lại...'}finally{busy=false}}
function apply(d,c){if(d.lang&&d.lang!==document.documentElement.lang){location.reload();return}scrOn=!!d.scr;scr.textContent='Màn chiếu: '+(d.scr?'BẬT':'tắt')+(d.reh?' · đang tập dượt':'');if(!!d.ro!==ro){ro=!!d.ro;setLock(locked,true)}tick.textContent='Chữ chạy: '+(d.tick?'BẬT':'tắt');if(document.activeElement!==tm&&c!='tmset')tm.value=d.tm||'';if(d.order)renderList(d.order,d.item);n.textContent=d.n+' / '+d.total;i.textContent=d.info;song.textContent=d.song;if(c!='state')navigator.vibrate?.(30);cur.textContent=d.cur;nxt.textContent=d.nxt?'Kế: '+d.nxt:''}
// 13.4i: kết nối đẩy (SSE). Trạng thái hiện ngay khi máy chiếu đổi; hỏng thì tự quay về hỏi mỗi 1,5 giây.
let es=null,live=false,lastMsg=0;
function startStream(){if(!window.EventSource||es)return;
try{es=new EventSource('/api?k='+k+'&c=stream&d='+dev+'&n='+encodeURIComponent(dn))}catch(e){es=null;return}
es.onmessage=ev=>{live=true;lastMsg=Date.now();try{apply(JSON.parse(ev.data),'state')}catch(e){}};
es.addEventListener('ping',()=>{live=true;lastMsg=Date.now()});
es.onerror=()=>{live=false;if(es&&es.readyState==2){es=null}}}
function watchStream(){if(live&&Date.now()-lastMsg>14000){live=false;try{es.close()}catch(e){}es=null}if(!es)startStream()}
let locked=false,skip=false,ro=false,scrOn=false;
const keys=[...document.querySelectorAll('button')].filter(b=>b!==lock&&!b.classList.contains('ui'));
for(const b of keys)b.onclick=()=>send(b.id);
tmset.onclick=()=>send('tickmsg:'+encodeURIComponent(tm.value));
goslide.onclick=()=>{const v=parseInt(num.value,10);if(v>0)send('slide'+v)};
function renderList(o,cur){list.textContent='';for(const x of o){const b=document.createElement('button');b.textContent=(x.i==cur?'▶ ':'')+x.t;b.style.cssText='font-size:20px;padding:14px;text-align:left';
b.onclick=async()=>{if(locked||ro)return;if(!confirm('Nhảy tới: '+x.t+'?'))return;await send('item'+x.i);send('order')};list.appendChild(b)}}
function setLock(v,quiet){locked=v;const off=v||ro;num.disabled=off;tm.disabled=off;for(const b of keys){b.disabled=off&&!(ro&&b.id=='order');b.style.opacity=off?.35:1}
if(ro){order.style.opacity=1;lock.style.display='none';ro_.style.display='block'}else{lock.style.display='';ro_.style.display='none'}
lock.textContent=v?'🔒 Đang khoá · giữ 1 giây để mở':'🔓 Khoá nút';if(!quiet)navigator.vibrate?.(60)}
lock.style.userSelect=lock.style.webkitUserSelect='none';
lock.oncontextmenu=e=>e.preventDefault();
lock.onclick=()=>{if(!locked&&!skip)setLock(true)};
let timer;
lock.onpointerdown=()=>{skip=false;if(locked)timer=setTimeout(()=>{skip=true;setLock(false)},1000)};
lock.onpointerup=lock.onpointercancel=lock.onpointerleave=()=>clearTimeout(timer);
let zi=2;try{zi=+localStorage.getItem('smz')||2;if(localStorage.getItem('smt')=='l')document.documentElement.classList.add('light')}catch(e){}
function setZ(v){zi=Math.max(1,Math.min(5,v));document.documentElement.style.setProperty('--z',[0,.8,1,1.3,1.7,2.2][zi]);try{localStorage.setItem('smz',zi)}catch(e){}}
setZ(zi);zm.onclick=()=>setZ(zi-1);zp.onclick=()=>setZ(zi+1);
th.onclick=()=>{const l=document.documentElement.classList.toggle('light');try{localStorage.setItem('smt',l?'l':'d')}catch(e){}};
setInterval(()=>t.textContent=new Date().toLocaleTimeString('vi-VN'),1000);
send('state');startStream();setInterval(()=>{if(!live)send('state')},1500);setInterval(watchStream,3000);
</script></html>
""";
}
