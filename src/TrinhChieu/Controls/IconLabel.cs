using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Path = Avalonia.Controls.Shapes.Path;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace TrinhChieu.Controls;

/// <summary>Nhãn nút gồm biểu tượng nét + chữ. Biểu tượng đổi màu theo màu chữ của nút.</summary>
public class IconLabel : StackPanel
{
    public static readonly StyledProperty<string> IconProperty =
        AvaloniaProperty.Register<IconLabel, string>(nameof(Icon), "");
    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<IconLabel, string>(nameof(Text), "");
    public static readonly StyledProperty<double> IconSizeProperty =
        AvaloniaProperty.Register<IconLabel, double>(nameof(IconSize), 16);

    public string Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public double IconSize { get => GetValue(IconSizeProperty); set => SetValue(IconSizeProperty, value); }

    static IconLabel()
    {
        IconProperty.Changed.AddClassHandler<IconLabel>((x, _) => x.Rebuild());
        TextProperty.Changed.AddClassHandler<IconLabel>((x, _) => x.Rebuild());
        IconSizeProperty.Changed.AddClassHandler<IconLabel>((x, _) => x.Rebuild());
    }

    public IconLabel()
    {
        Orientation = Orientation.Horizontal;
        Spacing = 8;
        VerticalAlignment = VerticalAlignment.Center;
    }

    void Rebuild()
    {
        Children.Clear();
        if (!string.IsNullOrEmpty(Icon) && Icons.Data.TryGetValue(Icon, out var data))
        {
            var path = new Path
            {
                Data = Geometry.Parse(data),
                StrokeThickness = 1.8,
                StrokeLineCap = PenLineCap.Round,
                StrokeJoin = PenLineJoin.Round,
            };
            // Màu nét = màu chữ hiện tại của nút (đổi theo theme, GO đỏ chữ trắng, v.v.)
            path.Bind(Shape.StrokeProperty, new Binding
            {
                Path = nameof(ContentPresenter.Foreground),
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor)
                {
                    AncestorType = typeof(ContentPresenter),
                    Tree = TreeType.Visual,
                },
                FallbackValue = Brushes.Gray,
            });
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(path);
            Children.Add(new Viewbox { Width = IconSize, Height = IconSize, Child = canvas, VerticalAlignment = VerticalAlignment.Center });
        }
        if (!string.IsNullOrEmpty(Text))
            Children.Add(new TextBlock { Text = Text, VerticalAlignment = VerticalAlignment.Center });
    }
}
