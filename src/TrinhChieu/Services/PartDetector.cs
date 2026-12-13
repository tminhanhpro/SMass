namespace TrinhChieu.Services;

/// <summary>Đoán phần lễ của một file pptx: theo tên file, thư mục rồi tới chữ trong slide.</summary>
public static class PartDetector
{
    public static readonly string[] MassOrder = { "Nhập lễ", "Bộ lễ", "Đáp ca", "Alleluia", "Lễ cưới", "Dâng lễ", "Hiệp lễ", "Kết lễ" };

    static readonly (string Part, string[] Cues)[] TextCues =
    {
        ("Nhập lễ", new[] { "nhập lễ" }),
        ("Đáp ca", new[] { "đáp ca", "thánh vịnh" }),
        ("Alleluia", new[] { "alleluia", "tung hô tin mừng" }),
        ("Bộ lễ", new[] { "bộ lễ", "xin chúa thương xót", "vinh danh thiên chúa", "thánh! thánh", "thánh, thánh", "lạy chiên thiên chúa" }),
        ("Dâng lễ", new[] { "dâng lễ", "của lễ" }),
        ("Hiệp lễ", new[] { "hiệp lễ", "rước lễ" }),
        ("Kết lễ", new[] { "kết lễ" }),
    };

    public static string? Detect(string path)
    {
        var byName = Suggester.Suggest(path).Parts.FirstOrDefault(p => MassOrder.Contains(p));
        if (byName != null) return byName;
        var body = DeckText.Extract(path).Body.Normalize();
        var head = body.Length > 400 ? body[..400] : body;
        return TextCues.FirstOrDefault(c => c.Cues.Any(k => head.Contains(k, StringComparison.OrdinalIgnoreCase))).Part;
    }

    /// <summary>Xếp vào ô trống đúng phần; chưa có ô thì chèn thêm đúng thứ tự thánh lễ.</summary>
    public static void Place(ServiceOrder o, string part, long id, string title, string path)
    {
        int i = o.Slots.FindIndex(s => s.Empty && s.Part == part);
        if (i < 0)
        {
            int rank = Array.IndexOf(MassOrder, part);
            i = o.Slots.FindIndex(s => Array.IndexOf(MassOrder, s.Part) > rank);
            if (i < 0) i = o.Slots.Count;
            o.Slots.Insert(i, new OrderSlot { Part = part });
        }
        OrderStore.Assign(o.Slots[i], id, title, path);
    }
}
