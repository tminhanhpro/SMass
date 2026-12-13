using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using TrinhChieu.Services;

namespace TrinhChieu.Controls;

/// <summary>Khung slide 16:9 (thiết kế 960x540) tự co theo chỗ chứa.</summary>
public partial class SlidePreview : UserControl
{
    public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<SlidePreview, string>(nameof(Text), "");
    public static readonly StyledProperty<double> TextSizeProperty = AvaloniaProperty.Register<SlidePreview, double>(nameof(TextSize), 56);

    public static readonly StyledProperty<string?> ImagePathProperty = AvaloniaProperty.Register<SlidePreview, string?>(nameof(ImagePath));

    /// <summary>Ảnh slide thật (xuất từ PowerPoint). Có ảnh thì hiện ảnh, không thì hiện chữ mẫu.</summary>
    public string? ImagePath { get => GetValue(ImagePathProperty); set => SetValue(ImagePathProperty, value); }

    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public double TextSize { get => GetValue(TextSizeProperty); set => SetValue(TextSizeProperty, value); }

    static SlidePreview()
    {
        TextProperty.Changed.AddClassHandler<SlidePreview>((s, _) => s.Label.Text = s.Text);
        ImagePathProperty.Changed.AddClassHandler<SlidePreview>((s, _) => s.ShowImage());
        TextSizeProperty.Changed.AddClassHandler<SlidePreview>((s, _) => s.Label.FontSize = s.TextSize);
    }

    public SlidePreview()
    {
        InitializeComponent();
        Label.Text = Text;
        Label.FontSize = TextSize;
    }

    void ShowImage()
    {
        Bitmap? bmp = null;
        if (!string.IsNullOrEmpty(ImagePath))
        {
            try { bmp = new Bitmap(ImagePath); }
            catch (Exception ex) { Logger.Error("Không đọc được ảnh slide " + ImagePath, ex); }
        }
        Pic.Source = bmp;
        Pic.IsVisible = bmp != null;
        Label.IsVisible = bmp == null;
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
