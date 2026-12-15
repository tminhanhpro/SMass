using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace TrinhChieu.Services;

/// <summary>10.3: mã QR đóng góp ở Cài đặt > Giới thiệu. App KHÔNG tự tạo mã ngân hàng và không giữ số tài khoản nào:
/// chủ dự án chọn đúng ảnh QR do ngân hàng cấp, app chép vào %AppData%\TrinhChieu\donate-qr.img (rút USB hay đổi tên file gốc vẫn còn).
/// Ảnh chỉ được dùng ở màn Giới thiệu; không có mã nào đưa ra màn chiếu, livestream hay điện thoại điều khiển.
/// Nếu có file Assets\qr-dong-gop.png trong mã nguồn thì dùng làm ảnh mặc định khi người dùng chưa chọn ảnh riêng.</summary>
public static class DonateQr
{
    public const long MaxBytes = 5 * 1024 * 1024;
    static readonly string[] Exts = { ".png", ".jpg", ".jpeg", ".bmp" };
    const string DefaultAsset = "avares://TrinhChieu/Assets/qr-dong-gop.png";

    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "donate-qr.img");

    /// <summary>Đã chọn ảnh riêng trên máy này chưa (khác với ảnh mặc định đóng trong app).</summary>
    public static bool HasCustom => File.Exists(FilePath);

    /// <summary>Kiểm tên và dung lượng, không đọc ảnh. Chuỗi rỗng = được.</summary>
    public static string CheckFile(string name, long length)
    {
        string ext = Path.GetExtension(name ?? "").ToLowerInvariant();
        if (Array.IndexOf(Exts, ext) < 0) return Loc.T("Chỉ nhận ảnh .png, .jpg hoặc .bmp (ảnh chụp mã QR từ ứng dụng ngân hàng).");
        if (length <= 0) return Loc.T("File ảnh rỗng.");
        if (length > MaxBytes) return Loc.TF("Ảnh quá lớn ({0} MB). Mã QR chỉ cần vài trăm KB, hãy cắt sát mã rồi chọn lại.", length / 1024 / 1024);
        return "";
    }

    /// <summary>Mã QR phải vuông. Trả về lời nhắc nếu ảnh lệch quá nhiều (thường là ảnh chụp cả màn hình điện thoại), rỗng nếu ổn. Chỉ nhắc, không chặn.</summary>
    public static string AspectHint(int width, int height)
    {
        if (width <= 0 || height <= 0) return "";
        double r = (double)width / height;
        if (r > 1.25 || r < 0.8) return Loc.T("Ảnh không vuông. Nên cắt sát mã QR để người quét thấy rõ và quét nhanh.");
        return "";
    }

    /// <summary>Ảnh để hiện: ảnh riêng của máy, nếu không có hoặc hỏng thì ảnh mặc định trong app, nếu cũng không có thì null.</summary>
    public static Bitmap? Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                using var f = File.OpenRead(FilePath);
                return new Bitmap(f);
            }
        }
        catch (Exception ex) { Logger.Error("Không đọc được ảnh QR đóng góp, dùng ảnh mặc định", ex); }
        try
        {
            var uri = new Uri(DefaultAsset);
            if (AssetLoader.Exists(uri)) { using var s = AssetLoader.Open(uri); return new Bitmap(s); }
        }
        catch (Exception ex) { Logger.Error("Không đọc được ảnh QR mặc định", ex); }
        return null;
    }

    /// <summary>Đọc thử rồi mới chép, nên chọn nhầm file hỏng thì ảnh cũ vẫn còn. Trả về lời nhắc (có thể rỗng); ném lỗi nếu không dùng được.</summary>
    public static string Set(string source)
    {
        var info = new FileInfo(source);
        string bad = CheckFile(info.Name, info.Exists ? info.Length : 0);
        if (bad.Length > 0) throw new InvalidOperationException(bad);
        string hint;
        using (var f = File.OpenRead(source))
        {
            using var bmp = new Bitmap(f);   // ném lỗi nếu không phải ảnh
            hint = AspectHint(bmp.PixelSize.Width, bmp.PixelSize.Height);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        string tmp = FilePath + ".tmp";
        File.Copy(source, tmp, true);
        File.Move(tmp, FilePath, true);
        return hint;
    }

    /// <summary>Bỏ ảnh riêng; nếu app có ảnh mặc định thì quay về ảnh đó.</summary>
    public static void Remove()
    {
        try { if (File.Exists(FilePath)) File.Delete(FilePath); }
        catch (Exception ex) { Logger.Error("Không xoá được ảnh QR đóng góp", ex); throw; }
    }

    /// <summary>Phép thử không cần giao diện, không đụng ảnh thật của người dùng. Trả về chuỗi rỗng nếu đạt.</summary>
    public static string SelfTest()
    {
        var bad = new List<string>();
        if (CheckFile("qr.png", 50_000).Length != 0) bad.Add("png 50 KB phải được");
        if (CheckFile("QR.JPG", 50_000).Length != 0) bad.Add("đuôi hoa .JPG phải được");
        if (CheckFile("qr.pdf", 50_000).Length == 0) bad.Add(".pdf phải bị từ chối");
        if (CheckFile("qr", 50_000).Length == 0) bad.Add("không đuôi phải bị từ chối");
        if (CheckFile("qr.png", 0).Length == 0) bad.Add("file rỗng phải bị từ chối");
        if (CheckFile("qr.png", MaxBytes + 1).Length == 0) bad.Add("quá 5 MB phải bị từ chối");
        if (CheckFile("qr.png", MaxBytes).Length != 0) bad.Add("đúng 5 MB vẫn được");
        if (AspectHint(300, 300).Length != 0) bad.Add("ảnh vuông không được nhắc");
        if (AspectHint(300, 360).Length != 0) bad.Add("lệch nhẹ không được nhắc");
        if (AspectHint(1080, 2340).Length == 0) bad.Add("ảnh chụp cả màn hình điện thoại phải được nhắc");
        if (AspectHint(0, 10).Length != 0) bad.Add("kích thước 0 không được ném lỗi hay nhắc");
        return string.Join("; ", bad);
    }
}
