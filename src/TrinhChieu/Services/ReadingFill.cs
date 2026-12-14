namespace TrinhChieu.Services;

/// <summary>13.6g: điền bài đọc nhập tay của một ngày vào các ô tương ứng của lễ đang soạn (nút "Soạn lễ cho ngày này").
/// Chỉ điền ô TRỐNG và đang bật; ô đã có bài (kể cả bài người dùng đã sửa tay) và ô đang tắt không bao giờ bị đè.
/// Ô nào hợp phần nào: Đáp ca, Alleluia theo đúng tên; Bài đọc 1, Bài đọc 2, Tin Mừng nếu lễ (mẫu tự tạo) có ô cùng tên (mẫu chia slide "Kinh đọc").
/// Phần chỉ có tham chiếu mà chưa có chữ thì bỏ qua (không tạo slide trống).</summary>
public static class ReadingFill
{
    /// <summary>Mẫu chia slide cho một phần bài đọc (kế hoạch 13.6: Đáp ca và Alleluia lặp ĐK, bài đọc dùng mẫu Kinh đọc).</summary>
    public static string TemplateFor(string part) => part is "Đáp ca" or "Alleluia" ? part : "Kinh đọc";

    /// <summary>Chữ nguồn của một phần: dòng đầu là tựa (tên phần kèm tham chiếu), rồi tới chữ người dùng nhập.</summary>
    public static TextSlides.Source SourceFor(Reading r)
    {
        string head = r.Ref.Length > 0 ? $"{r.Part} ({r.Ref})" : r.Part;
        return new TextSlides.Source(TemplateFor(r.Part), head, head + "\n\n" + r.Text);
    }

    /// <summary>Điền vào <paramref name="order"/>; trả tên các phần đã điền. Lỗi từng phần không làm hỏng các phần khác (ghi nhật ký, bỏ qua phần đó).</summary>
    public static List<string> Fill(ServiceOrder order, DateOnly day, ReadingStore store, string textDir)
    {
        var done = new List<string>();
        foreach (var r in store.For(day))
        {
            if (r.Text.Length == 0) continue;
            var slot = order.Slots.FirstOrDefault(s => s.Part == r.Part && s.Empty && !s.Off);
            if (slot == null) continue;
            try
            {
                var src = SourceFor(r);
                var slides = TextSlides.Split(src.Text, src.Template, src.Title);
                if (slides.Count == 0) continue;
                string path = TextSlides.Create(textDir, src, slides);
                OrderStore.Assign(slot, 0, $"{r.Part}{(r.Ref.Length > 0 ? " · " + r.Ref : "")}", path);
                done.Add(r.Part);
            }
            catch (Exception ex) { Logger.Error("Không điền được " + r.Part + " vào lễ", ex); }
        }
        return done;
    }

    public static void SelfTest(Action<string, bool> check)
    {
        string root = Path.Combine(Path.GetTempPath(), "smass-fill-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ReadingStore(Path.Combine(root, "orders"));
            string chu = Path.Combine(root, "orders", "chu");
            var day = new DateOnly(2026, 12, 20);
            store.Save(day, "Đáp ca", "Tv 88", "ĐK. Lạy Chúa, con xin ca ngợi tình thương Chúa.\n\nCâu 1: Tình thương Chúa, con ca ngợi đến muôn đời.\n\nCâu 2: Chúa phán rằng: Ta đã lập giao ước.");
            store.Save(day, "Alleluia", "Lc 1,38", "ĐK. Alleluia, alleluia.\n\nNày tôi là tôi tớ Chúa.");
            store.Save(day, "Tin Mừng", "Lc 1,26-38", "Thiên thần Gáp-ri-en được sai đến một thành xứ Ga-li-lê.");
            store.Save(day, "Bài đọc 1", "Is 7,10-14", "");   // chỉ có tham chiếu
            var o = new OrderStore(Path.Combine(root, "orders")).Current();
            var res = Fill(o, day, store, chu);
            var dapca = o.Slots.First(s => s.Part == "Đáp ca"); var allel = o.Slots.First(s => s.Part == "Alleluia");
            check("điền bài đọc: Đáp ca và Alleluia được điền, Tin Mừng bỏ qua vì lễ không có ô đó", res.SequenceEqual(new[] { "Đáp ca", "Alleluia" })
                && !dapca.Empty && !allel.Empty && dapca.Title == "Đáp ca · Tv 88" && File.Exists(dapca.Path) && File.Exists(allel.Path));
            string back = DeckText.Extract(dapca.Path).Body;
            check("điền bài đọc: slide Đáp ca có tựa, ĐK lặp lại sau mỗi câu, giữ dấu tiếng Việt", back.Contains("Tv 88") && System.Text.RegularExpressions.Regex.Matches(back, "ĐK").Count >= 3 && back.Contains("Chúa phán"));
            var before = dapca.Path;
            store.Save(day, "Đáp ca", "Tv 88", "ĐK. Bản mới sửa.");
            Fill(o, day, store, chu);
            check("điền bài đọc: ô đã có bài không bị đè khi điền lần hai", dapca.Path == before);
            o.Slots.First(s => s.Part == "Đáp ca").Title = ""; o.Slots.First(s => s.Part == "Đáp ca").Off = true;
            check("điền bài đọc: ô đang tắt không được điền", Fill(o, day, store, chu).Count == 0);
            var custom = new ServiceOrder { Slots = { new OrderSlot { Part = "Tin Mừng" }, new OrderSlot { Part = "Bài đọc 1" } } };
            var r2 = Fill(custom, day, store, chu);
            check("điền bài đọc: mẫu tự tạo có ô Tin Mừng được điền, Bài đọc 1 chỉ có tham chiếu thì bỏ qua", r2.SequenceEqual(new[] { "Tin Mừng" }) && custom.Slots[1].Empty);
        }
        finally { try { Directory.Delete(root, true); } catch { /* thư mục tạm */ } }
    }
}
