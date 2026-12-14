using System;
using Avalonia;
using Avalonia.Controls;

namespace TrinhChieu.Controls;

/// <summary>Thanh trên: hai nhóm nút nằm chung một hàng nếu đủ chỗ; không đủ thì nhóm phải xuống hàng hai.
/// Không bao giờ để hai nhóm đè lên nhau, ở mọi cỡ cửa sổ và cỡ chữ.</summary>
public class TopBarPanel : Panel
{
    const double Gap = 12, RowGap = 8;
    bool _twoRows;

    protected override Size MeasureOverride(Size available)
    {
        if (Children.Count < 2) return base.MeasureOverride(available);
        Control left = Children[0], right = Children[1];
        var free = Size.Infinity;
        left.Measure(free);
        right.Measure(free);
        double both = left.DesiredSize.Width + Gap + right.DesiredSize.Width;
        _twoRows = both > available.Width;
        if (!_twoRows) return new Size(both, Math.Max(left.DesiredSize.Height, right.DesiredSize.Height));
        var row = new Size(available.Width, double.PositiveInfinity);
        left.Measure(row);    // cửa sổ quá hẹp thì WrapPanel bên trong tự xuống hàng tiếp
        right.Measure(row);
        return new Size(available.Width, left.DesiredSize.Height + RowGap + right.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size size)
    {
        if (Children.Count < 2) return base.ArrangeOverride(size);
        Control left = Children[0], right = Children[1];
        var l = left.DesiredSize;
        var r = right.DesiredSize;
        double rx = Math.Max(0, size.Width - r.Width);
        if (_twoRows)
        {
            left.Arrange(new Rect(0, 0, size.Width, l.Height));
            right.Arrange(new Rect(rx, l.Height + RowGap, r.Width, r.Height));
        }
        else
        {
            left.Arrange(new Rect(0, 0, l.Width, size.Height));
            right.Arrange(new Rect(rx, 0, r.Width, size.Height));
        }
        return size;
    }
}
