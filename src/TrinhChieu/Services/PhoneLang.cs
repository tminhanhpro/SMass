namespace TrinhChieu.Services;

/// <summary>14.9c: trang điều khiển trên điện thoại theo ngôn ngữ của máy chiếu. Trang gốc viết bằng tiếng Việt;
/// bản English thay từng đoạn chữ dưới đây. Mỗi đoạn kèm dấu bao quanh để không đụng tên id hay lệnh trong mã.
/// Sửa chữ trong trang gốc thì sửa cả ở đây, phép thử <see cref="Check"/> (--smoke) báo đoạn không còn khớp.</summary>
public static class PhoneLang
{
    // Chữ English nằm trong chuỗi JavaScript nháy đơn: không được dùng dấu nháy đơn.
    static readonly (string Vi, string En)[] Parts =
    {
        ("<html lang=\"vi\">", "<html lang=\"en\">"),
        (">Đang kết nối...<", ">Connecting...<"),
        (">🔓 Khoá nút<", ">🔓 Lock buttons<"),
        ("👁 Chỉ xem · máy này không điều khiển được", "👁 View only · this phone cannot control"),
        (">Tới ▶<", ">Next ▶<"),
        (">◀ Lui<", ">◀ Back<"),
        (">Màn đen<", ">Black screen<"),
        (">Màn trắng<", ">White screen<"),
        (">Hình giáo xứ<", ">Parish image<"),
        (">Về điệp khúc<", ">Back to refrain<"),
        (">⏮ Bài trước<", ">⏮ Previous song<"),
        (">Bài sau ⏭<", ">Next song ⏭<"),
        ("placeholder=\"Số slide\"", "placeholder=\"Slide no.\""),
        (">Đến slide<", ">Go to slide<"),
        (">📋 Danh sách lễ<", ">📋 Mass order<"),
        (">Chữ chạy: tắt<", ">Scrolling text: off<"),
        (">Bật/tắt màn chiếu<", ">Output screen on/off<"),
        ("placeholder=\"Dòng chữ chạy\"", "placeholder=\"Scrolling text\""),
        (">Đặt chữ chạy<", ">Set scrolling text<"),
        (">Chữ nhỏ hơn A−<", ">Smaller text A−<"),
        (">Chữ lớn hơn A+<", ">Larger text A+<"),
        (">☀/🌙 Đổi sáng / tối<", ">☀/🌙 Light / dark<"),
        ("'Điện thoại'", "'Phone'"),
        ("'Chuyển bài trên màn chiếu?'", "'Change the song on the output screen?'"),
        ("'TẮT màn chiếu? Tivi sẽ mất hình.'", "'Turn OFF the output screen? The TV will lose the picture.'"),
        ("'Bật màn chiếu trên màn hình thứ hai?'", "'Turn on the output on the second screen?'"),
        ("'Đã bị ngắt. Quét lại mã QR'", "'Disconnected. Scan the QR code again'"),
        ("'Mất kết nối, đang thử lại...'", "'Connection lost, retrying...'"),
        ("'Màn chiếu: '", "'Output: '"),
        ("(d.scr?'BẬT':'tắt')", "(d.scr?'ON':'off')"),
        ("' · đang tập dượt'", "' · rehearsing'"),
        ("'Chữ chạy: '+(d.tick?'BẬT':'tắt')", "'Scrolling text: '+(d.tick?'ON':'off')"),
        ("'Kế: '", "'Next: '"),
        ("'Nhảy tới: '", "'Jump to: '"),
        ("'🔒 Đang khoá · giữ 1 giây để mở'", "'🔒 Locked · hold 1 second to unlock'"),
        ("'🔓 Khoá nút'", "'🔓 Lock buttons'"),
        ("toLocaleTimeString('vi-VN')", "toLocaleTimeString('en-GB')"),
    };

    /// <summary>Trang gửi cho điện thoại theo ngôn ngữ đang chọn.</summary>
    public static string Page(string viPage) => Loc.IsEn ? English(viPage) : viPage;

    static string English(string page)
    {
        foreach (var (vi, en) in Parts) page = page.Replace(vi, en, StringComparison.Ordinal);
        return page;
    }

    /// <summary>Phép thử: mọi đoạn phải còn khớp trang gốc. Trả chuỗi rỗng nếu đạt.</summary>
    public static string Check(string viPage) =>
        string.Join("; ", Parts.Where(p => !viPage.Contains(p.Vi, StringComparison.Ordinal)).Select(p => "không còn khớp: " + p.Vi));
}
