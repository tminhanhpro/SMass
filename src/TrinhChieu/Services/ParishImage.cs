using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace TrinhChieu.Services;

/// <summary>5.3: hình chờ giáo xứ. Chép vào %AppData%\TrinhChieu\parish.img nên rút USB hay đổi tên file gốc vẫn còn.</summary>
public static class ParishImage
{
    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "parish.img");
    static IBrush? _brush;
    static bool _loaded;

    /// <summary>null = chưa chọn hình (hoặc hình hỏng) thì dùng nền màu như trước.</summary>
    public static IBrush? Brush
    {
        get
        {
            if (_loaded) return _brush;
            _loaded = true;
            try { if (File.Exists(FilePath)) _brush = Make(FilePath); }
            catch (Exception ex) { Logger.Error("Không đọc được hình giáo xứ", ex); }
            return _brush;
        }
    }

    static IBrush Make(string path)
    {
        using var f = File.OpenRead(path);
        return new ImageBrush(new Bitmap(f)) { Stretch = Stretch.UniformToFill };
    }

    /// <summary>Đọc thử trước rồi mới chép đè, nên chọn nhầm file hỏng thì hình cũ vẫn còn.</summary>
    public static void Set(string source)
    {
        var brush = Make(source);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.Copy(source, FilePath, true);
        _brush = brush;
        _loaded = true;
    }
}
