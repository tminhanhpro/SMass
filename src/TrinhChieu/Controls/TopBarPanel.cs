using System;
using Avalonia;
using Avalonia.Controls;

namespace TrinhChieu.Controls;

/// <summary>Thanh trên: nhóm trái, nhóm phải và (tuỳ chọn) khối chữ thứ ba là đồng hồ.
/// Đủ chỗ thì cả ba chung một hàng (đồng hồ nằm trước nhóm phải). Không đủ thì nhóm phải xuống hàng hai,
/// còn đồng hồ ở hàng một, sát lề phải. Không bao giờ để các khối đè lên nhau.</summary>
public class TopBarPanel : Panel
{
    const double Gap = 12, RowGap = 8;
    bool _twoRows;

    protected override Size MeasureOverride(Size available)
    {
        if (Children.Count < 2) return base.MeasureOverride(available);
        Control left = Children[0], right = Children[1];
        Control? clock = Children.Count > 2 ? Children[2] : null;
        var free = Size.Infinity;
        left.Measure(free);
        right.Measure(free);
        clock?.Measure(free);
        Control? menu = Children.Count > 3 ? Children[3] : null;
        menu?.Measure(free);
        double mw = menu == null ? 0 : menu.DesiredSize.Width + Gap;
        double cw = clock == null ? 0 : clock.DesiredSize.Width + Gap, ch = clock?.DesiredSize.Height ?? 0;
        double both = left.DesiredSize.Width + mw + cw + Gap + right.DesiredSize.Width;
        _twoRows = both > available.Width;
        if (!_twoRows) return new Size(both, Math.Max(Math.Max(left.DesiredSize.Height, right.DesiredSize.Height), ch));
        left.Measure(new Size(Math.Max(0, available.Width - cw), double.PositiveInfinity));   // cửa sổ quá hẹp thì WrapPanel bên trong tự xuống hàng tiếp
        right.Measure(new Size(available.Width, double.PositiveInfinity));
        return new Size(available.Width, Math.Max(left.DesiredSize.Height, ch) + RowGap + Math.Max(right.DesiredSize.Height, menu?.DesiredSize.Height ?? 0));
    }

    protected override Size ArrangeOverride(Size size)
    {
        if (Children.Count < 2) return base.ArrangeOverride(size);
        Control left = Children[0], right = Children[1];
        Control? clock = Children.Count > 2 ? Children[2] : null;
        var l = left.DesiredSize;
        var r = right.DesiredSize;
        Control? menu = Children.Count > 3 ? Children[3] : null;
        var mz = menu?.DesiredSize ?? default;
        var c = clock?.DesiredSize ?? default;
        double cw = clock == null ? 0 : c.Width + Gap;
        double rx = Math.Max(0, size.Width - r.Width);
        if (_twoRows)
        {
            double h1 = Math.Max(l.Height, c.Height);
            left.Arrange(new Rect(0, 0, Math.Max(0, size.Width - cw), h1));
            clock?.Arrange(new Rect(Math.Max(0, size.Width - c.Width), (h1 - c.Height) / 2, c.Width, c.Height));
            double h2 = Math.Max(r.Height, mz.Height);
            menu?.Arrange(new Rect(0, h1 + RowGap + (h2 - mz.Height) / 2, mz.Width, mz.Height));   // hàng hai, sát lề trái
            right.Arrange(new Rect(rx, h1 + RowGap + (h2 - r.Height) / 2, r.Width, r.Height));
        }
        else
        {
            left.Arrange(new Rect(0, 0, l.Width, size.Height));
            menu?.Arrange(new Rect(l.Width + Gap, (size.Height - mz.Height) / 2, mz.Width, mz.Height));
            clock?.Arrange(new Rect(Math.Max(0, rx - Gap - c.Width), (size.Height - c.Height) / 2, c.Width, c.Height));
            right.Arrange(new Rect(rx, 0, r.Width, size.Height));
        }
        return size;
    }
}
