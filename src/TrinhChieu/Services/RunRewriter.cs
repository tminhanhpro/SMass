using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace TrinhChieu.Services;

/// <summary>13.2a: đổi chữ của một đoạn, chỉ đụng phần thật sự khác, giữ kiểu (màu, đậm) của phần còn lại.</summary>
public static class RunRewriter
{
    static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";

    public static void Apply(XElement p, string text)
    {
        var src = p.Elements().Where(e => e.Name == A + "r" || e.Name == A + "br" || e.Name == A + "fld").ToList();
        var sb = new StringBuilder();
        var own = new List<int>();   // mỗi ký tự cũ thuộc phần tử nào
        for (int i = 0; i < src.Count; i++)
        {
            var t = src[i].Name == A + "br" ? "\n" : (string?)src[i].Element(A + "t") ?? "";
            sb.Append(t);
            for (int k = 0; k < t.Length; k++) own.Add(i);
        }
        var old = sb.ToString();
        text = new string(text.Replace("\r", "").Where(c => c == '\n' || System.Xml.XmlConvert.IsXmlChar(c) || char.IsSurrogate(c)).ToArray());
        if (text == old || src.Count == 0) return;

        int pre = 0, suf = 0, max = System.Math.Min(old.Length, text.Length);
        while (pre < max && old[pre] == text[pre]) pre++;
        while (suf < max - pre && old[^(suf + 1)] == text[^(suf + 1)]) suf++;
        // chữ thay thế lấy kiểu của chữ bị thay; chèn thêm thì lấy kiểu chữ đứng trước
        int mid = own.Count == 0 ? 0 : own[old.Length - pre - suf > 0 ? pre : System.Math.Max(pre - 1, 0)];
        int Owner(int k) => k < pre ? own[k] : k >= text.Length - suf ? own[old.Length - (text.Length - k)] : mid;

        var nodes = new List<XElement>();
        XElement? Style(int i) => src[i].Element(A + "rPr") is { } s ? new XElement(s) : null;
        for (int k = 0; k < text.Length;)
        {
            int o = Owner(k);
            if (text[k] == '\n') { nodes.Add(new XElement(A + "br", Style(o))); k++; continue; }
            int end = k + 1;
            while (end < text.Length && text[end] != '\n' && Owner(end) == o) end++;
            var part = text[k..end];
            // trường tự động (số slide, ngày) còn nguyên chữ thì giữ là trường
            nodes.Add(src[o].Name == A + "fld" && (string?)src[o].Element(A + "t") == part
                ? new XElement(src[o])
                : new XElement(A + "r", Style(o), new XElement(A + "t", part)));
            k = end;
        }
        // xoá hết chữ vẫn giữ một đoạn rỗng để thứ tự các đoạn không bị lệch
        if (nodes.Count == 0) nodes.Add(new XElement(A + "r", Style(0), new XElement(A + "t", "")));
        foreach (var e in src) e.Remove();
        if (p.Element(A + "endParaRPr") is { } tail) tail.AddBeforeSelf(nodes);
        else p.Add(nodes);
    }
}
