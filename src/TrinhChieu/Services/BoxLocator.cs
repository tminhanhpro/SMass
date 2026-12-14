using System.Linq;
using System.Xml.Linq;

namespace TrinhChieu.Services;

/// <summary>13.2b: vị trí hộp chữ, tính theo tỉ lệ 0..1 của slide.</summary>
public sealed record TextBox01(double X, double Y, double W, double H)
{
    public bool Contains(double x, double y) => x >= X && x <= X + W && y >= Y && y <= Y + H;
}

public static class BoxLocator
{
    static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    static readonly XNamespace P = "http://schemas.openxmlformats.org/presentationml/2006/main";

    /// <summary>null = không xác định được (hình xoay, nhóm, bảng): giao diện mở khung sửa phủ cả slide.</summary>
    public static TextBox01? Locate(XElement paragraph, XDocument? layout, XDocument? master, double cx, double cy)
    {
        var sp = paragraph.Ancestors(P + "sp").FirstOrDefault();
        if (sp == null || sp.Ancestors(P + "grpSp").Any() || cx <= 0 || cy <= 0) return null;
        var ph = sp.Element(P + "nvSpPr")?.Element(P + "nvPr")?.Element(P + "ph");
        var xfrm = Xfrm(sp) ?? (ph == null ? null : Inherited(layout, ph) ?? Inherited(master, ph));
        if (xfrm?.Element(A + "off") is not { } off || xfrm.Element(A + "ext") is not { } ext) return null;
        if (((long?)xfrm.Attribute("rot") ?? 0) != 0) return null;
        return new TextBox01((long)off.Attribute("x")! / cx, (long)off.Attribute("y")! / cy,
                             (long)ext.Attribute("cx")! / cx, (long)ext.Attribute("cy")! / cy);
    }

    static XElement? Xfrm(XElement sp) => sp.Element(P + "spPr")?.Element(A + "xfrm");

    // tìm hộp cùng idx trước, rồi cùng loại
    static XElement? Inherited(XDocument? doc, XElement ph)
    {
        if (doc == null) return null;
        var all = doc.Descendants(P + "ph").ToList();
        var idx = (string?)ph.Attribute("idx");
        static string Kind(XElement e) => (string?)e.Attribute("type") switch
        {
            "ctrTitle" or "title" => "title",
            null or "obj" or "subTitle" or "body" => "body",
            var t => t
        };
        var hit = all.FirstOrDefault(e => idx != null && (string?)e.Attribute("idx") == idx)
                  ?? all.FirstOrDefault(e => Kind(e) == Kind(ph));
        var sp = hit?.Ancestors(P + "sp").FirstOrDefault();
        return sp == null ? null : Xfrm(sp);
    }
}
