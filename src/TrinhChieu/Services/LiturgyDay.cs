using System.Text.RegularExpressions;

namespace TrinhChieu.Services;

/// <summary>13.6a: thông tin một ngày phụng vụ tính offline (Công giáo La-tinh, lệ Việt Nam): tên ngày, mùa, màu áo lễ, bậc lễ, tuần, năm A/B/C và năm I/II.
/// Gồm Chúa nhật, ngày thường, Tam nhật Vượt qua, các lễ di động (Tro, Lá, Phục Sinh, Thăng Thiên, Hiện Xuống, Ba Ngôi, Mình Máu, Thánh Tâm, Chúa Kitô Vua...),
/// các lễ trọng và lễ kính của Lịch chung (có dời ngày khi trùng) và lễ riêng của giáo xứ.
/// CHƯA có lễ nhớ của các thánh: phải theo lịch chính thức của Hội đồng Giám mục Việt Nam do chủ dự án duyệt (kế hoạch 13.6). Lễ nhớ đã có chỉ là các lễ nhớ di động gắn với Hiện Xuống.</summary>
public static class LiturgyDay
{
    public sealed record Day(DateOnly Date, string Title, string Season, string Color, string Rank, string Cycle, string Note)
    {
        /// <summary>Khoá theme gợi ý (Tim, Hong, TrangVang, Do, XanhLa) theo màu áo lễ.</summary>
        public string ThemeKey => Color switch { "Tím" => "Tim", "Hồng" => "Hong", "Đỏ" => "Do", "Xanh" => "XanhLa", _ => "TrangVang" };

        // 14.7d-2: các trường trên là dữ liệu tiếng Việt (so sánh, lưu, tô màu dựa vào chúng) nên giữ nguyên; khi HIỂN THỊ thì dùng các thuộc tính *Text dưới đây.
        public string TitleText => Show(Title);
        public string NoteText => Show(Note);
        public string RankText => Show(Rank);
        public string ColorText => Show(Color);
        public string CycleText => Show(Cycle);
    }

    // Mẫu câu có chỗ trống ({0}, {1}: thứ trong tuần, số La Mã, số ngày/tháng, năm A/B/C) mà Get() ghép ra; tra bản dịch theo mẫu.
    static readonly string[] Templates =
    {
        "{0} Tuần Thánh", "{0} trong Tuần Bát nhật Phục Sinh",
        "Chúa nhật {0} Mùa Vọng", "{0} ngày {1}/12 trước Lễ Giáng Sinh", "{0} tuần {1} Mùa Vọng",
        "Ngày {0}/12 trong Tuần Bát nhật Giáng Sinh", "Ngày {0}/1 trước Lễ Hiển Linh", "{0} sau Lễ Hiển Linh",
        "{0} sau lễ Tro", "Chúa nhật {0} Mùa Chay", "{0} tuần {1} Mùa Chay",
        "Chúa nhật {0} Phục Sinh", "Chúa nhật {0} Mùa Phục Sinh", "{0} tuần {1} Phục Sinh",
        "Chúa nhật {0} Thường Niên", "{0} tuần {1} Thường Niên",
        "Dời từ {0}/{1}", "Tuần {0} Thường Niên",
        "Năm {0}", "Năm {0} · bài đọc ngày thường năm {1}",
    };
    const string TplArg = @"(Chúa nhật|Thứ \p{L}+|[IVXLCDM]+|[ABC]|\d+)";
    static readonly List<(Regex Re, string Fmt)> Tpl = Templates
        .Select(f => (new Regex("^" + Regex.Replace(Regex.Escape(f), @"\\\{\d\}", TplArg) + "$"), f)).ToList();

    /// <summary>Chữ phụng vụ tiếng Việt (tên ngày, bậc lễ, màu áo, ghi chú, năm) → chữ theo ngôn ngữ đang chọn. Không có bản dịch thì trả nguyên chữ.</summary>
    public static string Show(string vi)
    {
        if (string.IsNullOrEmpty(vi) || !Loc.IsEn) return vi;
        string t = Loc.T(vi);
        if (t != vi) return t;
        foreach (var (re, fmt) in Tpl)
        {
            var m = re.Match(vi);
            if (!m.Success) continue;
            var args = new object?[m.Groups.Count - 1];
            for (int i = 1; i < m.Groups.Count; i++) args[i - 1] = Loc.T(m.Groups[i].Value);
            return Loc.TF(fmt, args);
        }
        return vi;
    }

    /// <summary>Lễ riêng của giáo xứ do người dùng nhập (13.6): tên, ngày tháng cố định, bậc, màu.</summary>
    public sealed record Custom(int Month, int Day, string Name, string Rank, string Color);

    /// <summary>Danh sách lễ riêng hiện hành; nơi khác nạp từ cài đặt. Lễ riêng không đè Tam nhật, Tuần Thánh, bát nhật, Chúa nhật Vọng/Chay/Phục Sinh và các lễ trọng/lễ kính của Lịch chung; Chúa nhật chỉ nhường lễ riêng bậc Lễ trọng hoặc Lễ kính.</summary>
    public static IReadOnlyList<Custom> CustomDays { get; set; } = Array.Empty<Custom>();

    /// <summary>Thăng Thiên ở Việt Nam dời về Chúa nhật VII Phục Sinh (cần chủ dự án duyệt); đặt false thì lễ rơi vào thứ Năm tuần VI.</summary>
    public static bool AscensionOnSunday { get; set; } = true;

    static readonly string[] Dow = { "Chúa nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy" };

    static string Roman(int n)
    {
        var map = new (int, string)[] { (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") };
        var sb = new System.Text.StringBuilder();
        foreach (var (v, s) in map) while (n >= v) { sb.Append(s); n -= v; }
        return sb.ToString();
    }

    sealed record Fixed(int M, int D, string Title, string Color, string Rank, bool OfLord = false);

    // Lễ trọng và lễ kính của Lịch chung (ngày cố định). "OfLord" = lễ của Chúa, được thay cả Chúa nhật Thường Niên.
    static readonly Fixed[] FixedDays =
    {
        new(1, 1, "Lễ Đức Maria, Mẹ Thiên Chúa", "Trắng", "Lễ trọng"),
        new(2, 2, "Lễ Dâng Chúa Giêsu trong đền thánh", "Trắng", "Lễ kính", true),
        new(2, 22, "Lễ Ngai tòa thánh Phêrô, Tông đồ", "Trắng", "Lễ kính"),
        new(3, 19, "Lễ Thánh Giuse, Bạn Đức Mẹ Maria", "Trắng", "Lễ trọng"),
        new(3, 25, "Lễ Truyền Tin", "Trắng", "Lễ trọng", true),
        new(4, 25, "Lễ Thánh Máccô, Thánh sử", "Đỏ", "Lễ kính"),
        new(5, 3, "Lễ Thánh Philípphê và Giacôbê, Tông đồ", "Đỏ", "Lễ kính"),
        new(5, 14, "Lễ Thánh Mátthia, Tông đồ", "Đỏ", "Lễ kính"),
        new(5, 31, "Lễ Đức Maria thăm viếng bà Êlisabét", "Trắng", "Lễ kính"),
        new(6, 24, "Lễ Sinh nhật thánh Gioan Tẩy Giả", "Trắng", "Lễ trọng"),
        new(6, 29, "Lễ Thánh Phêrô và Thánh Phaolô, Tông đồ", "Đỏ", "Lễ trọng"),
        new(7, 3, "Lễ Thánh Tôma, Tông đồ", "Đỏ", "Lễ kính"),
        new(7, 25, "Lễ Thánh Giacôbê, Tông đồ", "Đỏ", "Lễ kính"),
        new(8, 6, "Lễ Chúa Hiển Dung", "Trắng", "Lễ kính", true),
        new(8, 10, "Lễ Thánh Laurensô, Phó tế, Tử đạo", "Đỏ", "Lễ kính"),
        new(8, 15, "Lễ Đức Mẹ hồn xác lên trời", "Trắng", "Lễ trọng"),
        new(8, 24, "Lễ Thánh Batôlômêô, Tông đồ", "Đỏ", "Lễ kính"),
        new(9, 8, "Lễ Sinh nhật Đức Mẹ", "Trắng", "Lễ kính"),
        new(9, 14, "Lễ Suy tôn Thánh Giá", "Đỏ", "Lễ kính", true),
        new(9, 29, "Lễ Các Tổng lãnh Thiên thần Micae, Gabriel và Raphael", "Trắng", "Lễ kính"),
        new(10, 18, "Lễ Thánh Luca, Thánh sử", "Đỏ", "Lễ kính"),
        new(10, 28, "Lễ Thánh Simon và Thánh Giuđa, Tông đồ", "Đỏ", "Lễ kính"),
        new(11, 1, "Lễ Các Thánh Nam Nữ", "Trắng", "Lễ trọng"),
        new(11, 2, "Lễ Cầu cho các tín hữu đã qua đời", "Tím", "Ngày đặc biệt"),
        new(11, 9, "Lễ Cung hiến Đền thờ Latêranô", "Trắng", "Lễ kính", true),
        new(12, 8, "Lễ Đức Maria Vô nhiễm Nguyên tội", "Trắng", "Lễ trọng"),
        new(12, 25, "Lễ Chúa Giáng Sinh", "Trắng", "Lễ trọng"),
        new(12, 26, "Lễ Thánh Stêphanô, Tử đạo tiên khởi", "Đỏ", "Lễ kính"),
        new(12, 27, "Lễ Thánh Gioan, Tông đồ, Thánh sử", "Trắng", "Lễ kính"),
        new(12, 28, "Lễ Các Thánh Anh Hài, Tử đạo", "Đỏ", "Lễ kính"),
    };

    public static string SundayCycle(DateOnly d)
    {
        int y = d >= LiturgyCalendar.Advent1(d.Year) ? d.Year : d.Year - 1;
        return (y % 3) switch { 1 => "B", 2 => "C", _ => "A" };
    }

    public static string WeekdayCycle(DateOnly d) => d.Year % 2 == 1 ? "I" : "II";

    // số của Chúa nhật Thường Niên (null nếu không phải Chúa nhật Thường Niên)
    static int? OtSunday(DateOnly sun)
    {
        int y = sun.Year;
        var easter = LiturgyCalendar.Easter(y);
        var ash = easter.AddDays(-46);
        var pentecost = easter.AddDays(49);
        var advent1 = LiturgyCalendar.Advent1(y);
        var bap = LiturgyCalendar.Baptism(y);
        var bapSun = LiturgyCalendar.BaptismSunday(y);
        if (sun > bap && sun < ash) return (sun.DayNumber - bapSun.DayNumber) / 7 + (bap == bapSun ? 1 : 2);
        if (sun > pentecost && sun < advent1) return 34 - (advent1.AddDays(-7).DayNumber - sun.DayNumber) / 7;
        return null;
    }

    /// <summary>Tuần Thường Niên của một ngày (thứ Hai đến thứ Bảy theo Chúa nhật đứng trước; Chúa nhật theo chính nó). 0 nếu không thuộc Thường Niên.</summary>
    static int OtWeek(DateOnly d)
    {
        int y = d.Year;
        var easter = LiturgyCalendar.Easter(y);
        var ash = easter.AddDays(-46);
        var pentecost = easter.AddDays(49);
        var advent1 = LiturgyCalendar.Advent1(y);
        var bap = LiturgyCalendar.Baptism(y);
        if (d <= bap || (d >= ash && d <= pentecost) || d >= advent1) return 0;
        var sun = d.AddDays(-(int)d.DayOfWeek);
        if (d < ash)
        {
            if (sun <= bap) return 1;   // các ngày giữa lễ Chúa chịu phép rửa và Chúa nhật II
            return OtSunday(sun) ?? 1;
        }
        // sau Hiện Xuống: tuần của thứ Hai ngay sau Hiện Xuống tính ngược từ tuần 34
        return 34 - (advent1.AddDays(-7).DayNumber - sun.DayNumber) / 7;
    }

    static DateOnly SolemnityDate(int y, Fixed f)
    {
        var easter = LiturgyCalendar.Easter(y);
        var palm = easter.AddDays(-7);
        var lent1 = easter.AddDays(-42);
        var d = new DateOnly(y, f.M, f.D);
        bool lentSunday = d.DayOfWeek == DayOfWeek.Sunday && d >= lent1 && d < palm;
        bool holyWeekOrOctave = d >= palm && d <= easter.AddDays(7);
        if (f.M == 3 && f.D == 19)
        {
            if (holyWeekOrOctave) return palm.AddDays(-1);   // thứ Bảy trước Chúa nhật Lễ Lá
            if (lentSunday) return d.AddDays(1);
        }
        else if (f.M == 3 && f.D == 25)
        {
            if (holyWeekOrOctave) return easter.AddDays(8);   // thứ Hai sau Chúa nhật II Phục Sinh
            if (lentSunday) return d.AddDays(1);
        }
        else if (f.M == 12 && f.D == 8)
        {
            if (d.DayOfWeek == DayOfWeek.Sunday) return d.AddDays(1);
        }
        else if (f.M == 6 && f.D == 24)
        {
            if (d == easter.AddDays(49 + 19)) return d.AddDays(-1);   // trùng Lễ Thánh Tâm thì dời lên 23/6
        }
        return d;
    }

    public static Day Get(DateOnly d)
    {
        int y = d.Year;
        var easter = LiturgyCalendar.Easter(y);
        var ash = easter.AddDays(-46);
        var lent1 = easter.AddDays(-42);
        var palm = easter.AddDays(-7);
        var pentecost = easter.AddDays(49);
        var advent1 = LiturgyCalendar.Advent1(y);
        var epiphany = LiturgyCalendar.EpiphanySunday(y);
        var baptism = LiturgyCalendar.Baptism(y);
        bool sun = d.DayOfWeek == DayOfWeek.Sunday;
        string dow = Dow[(int)d.DayOfWeek];
        string cycle = sun ? $"Năm {SundayCycle(d)}" : $"Năm {SundayCycle(d)} · bài đọc ngày thường năm {WeekdayCycle(d)}";
        Day Mk(string title, string season, string color, string rank, string note = "") => new(d, title, season, color, rank, cycle, note);

        // ---- Mùa Phục Sinh và Tam nhật Vượt qua ----
        if (d == palm) return Mk("Chúa nhật Lễ Lá và Cuộc Thương Khó của Chúa", "Chay", "Đỏ", "Chúa nhật");
        if (d > palm && d < easter.AddDays(-3)) return Mk($"{dow} Tuần Thánh", "Chay", "Tím", "Ngày thường Tuần Thánh");
        if (d == easter.AddDays(-3)) return Mk("Thứ Năm Tuần Thánh · Lễ Tiệc Ly", "Chay", "Trắng", "Tam nhật Vượt qua", "Sáng có Thánh lễ Truyền dầu (màu Trắng)");
        if (d == easter.AddDays(-2)) return Mk("Thứ Sáu Tuần Thánh · Cuộc Khổ Nạn của Chúa", "Chay", "Đỏ", "Tam nhật Vượt qua");
        if (d == easter.AddDays(-1)) return Mk("Thứ Bảy Tuần Thánh", "Chay", "Tím", "Tam nhật Vượt qua", "Lễ Vọng Phục Sinh buổi tối dùng màu Trắng");
        if (d == easter) return Mk("Chúa nhật Phục Sinh · Chúa Kitô Sống Lại", "PhucSinh", "Trắng", "Lễ trọng");
        if (d > easter && d < easter.AddDays(7)) return Mk($"{dow} trong Tuần Bát nhật Phục Sinh", "PhucSinh", "Trắng", "Lễ trọng (bát nhật)");
        if (d == easter.AddDays(7)) return Mk("Chúa nhật II Phục Sinh · Chúa Lòng Thương Xót", "PhucSinh", "Trắng", "Chúa nhật");
        if (d == easter.AddDays(42) && AscensionOnSunday) return Mk("Lễ Chúa Thăng Thiên", "PhucSinh", "Trắng", "Lễ trọng", "Ở Việt Nam dời về Chúa nhật VII Phục Sinh");
        if (d == easter.AddDays(39) && !AscensionOnSunday) return Mk("Lễ Chúa Thăng Thiên", "PhucSinh", "Trắng", "Lễ trọng");
        if (d == pentecost) return Mk("Lễ Chúa Thánh Thần Hiện Xuống", "PhucSinh", "Đỏ", "Lễ trọng");

        // ---- Lễ trọng di động sau Hiện Xuống ----
        if (d == pentecost.AddDays(7)) return Mk("Lễ Chúa Ba Ngôi", "ThuongNien", "Trắng", "Lễ trọng");
        if (d == pentecost.AddDays(14)) return Mk("Lễ Mình và Máu Thánh Chúa Kitô", "ThuongNien", "Trắng", "Lễ trọng", "Ở Việt Nam cử hành vào Chúa nhật");
        if (d == pentecost.AddDays(19)) return Mk("Lễ Thánh Tâm Chúa Giêsu", "ThuongNien", "Trắng", "Lễ trọng");
        if (d == advent1.AddDays(-7)) return Mk("Lễ Chúa Giêsu Kitô, Vua Vũ Trụ", "ThuongNien", "Trắng", "Lễ trọng", "Chúa nhật cuối năm phụng vụ (tuần XXXIV)");

        // ---- Chúa nhật Mùa Vọng, Chay, Phục Sinh (nhường lễ trọng cố định chỉ khi lễ đó đã được dời, xem SolemnityDate) ----
        bool adventSun = sun && d >= advent1 && d < new DateOnly(y, 12, 25);
        bool lentSun = sun && d >= lent1 && d < palm;
        bool easterSun = sun && d > easter.AddDays(7) && d < pentecost;

        // lễ trọng cố định (có dời)
        foreach (var f in FixedDays.Where(x => x.Rank == "Lễ trọng" || x.Title.StartsWith("Lễ Cầu cho")))
        {
            if (SolemnityDate(y, f) != d) continue;
            if (d >= palm && d <= easter.AddDays(7)) continue;   // đã dời ra ngoài Tuần Thánh/bát nhật
            bool moved = d.Month != f.M || d.Day != f.D;
            return Mk(f.Title, SeasonOf(d), f.Color, f.Rank, moved ? $"Dời từ {f.D:00}/{f.M:00}" : "");
        }

        // ---- Mùa Giáng Sinh ----
        if (d == new DateOnly(y, 12, 25)) return Mk("Lễ Chúa Giáng Sinh", "GiangSinh", "Trắng", "Lễ trọng");
        if (d.Month == 12 && d.Day >= 26 && d.Day <= 31 && sun) return Mk("Lễ Thánh Gia Thất", "GiangSinh", "Trắng", "Lễ kính", "Chúa nhật trong Tuần Bát nhật Giáng Sinh");
        if (d == new DateOnly(y, 12, 30) && new DateOnly(y, 12, 25).DayOfWeek == DayOfWeek.Sunday) return Mk("Lễ Thánh Gia Thất", "GiangSinh", "Trắng", "Lễ kính", "Giáng Sinh rơi vào Chúa nhật nên lễ này vào 30/12");
        if (d == epiphany) return Mk("Lễ Chúa Hiển Linh", "GiangSinh", "Trắng", "Lễ trọng", "Ở Việt Nam dời về Chúa nhật từ 2 đến 8/1");
        if (d == baptism) return Mk("Lễ Chúa Giêsu chịu phép rửa", "GiangSinh", "Trắng", "Lễ kính");

        // ---- lễ kính cố định (không đè Chúa nhật Mùa Vọng/Chay/Phục Sinh, Tuần Thánh, bát nhật; Chúa nhật Thường Niên chỉ nhường lễ của Chúa) ----
        bool holy = d >= ash && d <= easter.AddDays(7) && (d == ash || d >= palm);
        if (!holy && !adventSun && !lentSun && !easterSun)
            foreach (var f in FixedDays.Where(x => x.Rank == "Lễ kính"))
                if (f.M == d.Month && f.D == d.Day && (!sun || f.OfLord))   // Chúa nhật chỉ nhường lễ của Chúa
                    return Mk(f.Title, SeasonOf(d), f.Color, f.Rank);

        // ---- lễ riêng của giáo xứ (13.6): không đè Tam nhật, Tuần Thánh, bát nhật, Chúa nhật Vọng/Chay/Phục Sinh; Chúa nhật chỉ nhường lễ trọng hoặc lễ kính ----
        if (!holy && !adventSun && !lentSun && !easterSun)
        {
            var custom = CustomDays.FirstOrDefault(c => c.Month == d.Month && c.Day == d.Day && (!sun || c.Rank is "Lễ trọng" or "Lễ kính"));
            if (custom != null) return Mk(custom.Name, SeasonOf(d), custom.Color, custom.Rank, "Lễ riêng của giáo xứ");
        }

        // ---- Mùa Vọng ----
        if (d >= advent1 && d < new DateOnly(y, 12, 25))
        {
            int w = (d.DayNumber - advent1.DayNumber) / 7 + 1;
            if (sun) return Mk($"Chúa nhật {Roman(w)} Mùa Vọng", "Vong", w == 3 ? "Hồng" : "Tím", "Chúa nhật", w == 3 ? "Chúa nhật Vui Mừng (Gaudete)" : "");
            if (d.Month == 12 && d.Day >= 17) return Mk($"{dow} ngày {d.Day}/12 trước Lễ Giáng Sinh", "Vong", "Tím", "Ngày thường (ưu tiên)");
            return Mk($"{dow} tuần {Roman(w)} Mùa Vọng", "Vong", "Tím", "Ngày thường");
        }
        // ---- bát nhật và các ngày Giáng Sinh còn lại ----
        if (d.Month == 12 && d.Day >= 25 || d.Month == 1 && d <= baptism)
        {
            if (d.Month == 12 || d.Day == 1) return Mk(d.Day == 1 ? "Lễ Đức Maria, Mẹ Thiên Chúa" : $"Ngày {d.Day}/12 trong Tuần Bát nhật Giáng Sinh", "GiangSinh", "Trắng", d.Day == 1 ? "Lễ trọng" : "Ngày thường (bát nhật)");
            return d < epiphany
                ? Mk($"Ngày {d.Day}/1 trước Lễ Hiển Linh", "GiangSinh", "Trắng", "Ngày thường")
                : Mk($"{dow} sau Lễ Hiển Linh", "GiangSinh", "Trắng", "Ngày thường");
        }
        // ---- Mùa Chay ----
        if (d == ash) return Mk("Thứ Tư lễ Tro", "Chay", "Tím", "Ngày đặc biệt", "Ăn chay, kiêng thịt");
        if (d > ash && d < lent1) return Mk($"{dow} sau lễ Tro", "Chay", "Tím", "Ngày thường");
        if (d >= lent1 && d < palm)
        {
            int w = (d.DayNumber - lent1.DayNumber) / 7 + 1;
            if (sun) return Mk($"Chúa nhật {Roman(w)} Mùa Chay", "Chay", w == 4 ? "Hồng" : "Tím", "Chúa nhật", w == 4 ? "Chúa nhật Hồng (Laetare)" : "");
            return Mk($"{dow} tuần {Roman(w)} Mùa Chay", "Chay", "Tím", "Ngày thường", d.DayOfWeek == DayOfWeek.Friday ? "Kiêng thịt" : "");
        }
        // ---- Mùa Phục Sinh (sau bát nhật) ----
        if (d > easter.AddDays(7) && d < pentecost)
        {
            int w = (d.DayNumber - easter.DayNumber) / 7 + 1;
            if (sun) return Mk($"Chúa nhật {Roman(w)} Phục Sinh", "PhucSinh", "Trắng", "Chúa nhật");
            return Mk($"{dow} tuần {Roman(w)} Phục Sinh", "PhucSinh", "Trắng", "Ngày thường");
        }
        // ---- Thường Niên ----
        int ow = OtWeek(d);
        if (d == pentecost.AddDays(1)) return Mk("Lễ nhớ Đức Maria, Mẹ Hội Thánh", "ThuongNien", "Trắng", "Lễ nhớ", $"Tuần {Roman(ow)} Thường Niên");
        if (d == pentecost.AddDays(20)) return Mk("Lễ nhớ Trái Tim Vô Nhiễm Đức Mẹ", "ThuongNien", "Trắng", "Lễ nhớ", $"Tuần {Roman(ow)} Thường Niên");
        if (sun) return Mk($"Chúa nhật {Roman(ow)} Thường Niên", "ThuongNien", "Xanh", "Chúa nhật");
        return Mk($"{dow} tuần {Roman(ow)} Thường Niên", "ThuongNien", "Xanh", "Ngày thường");
    }

    public static readonly string[] CustomRanks = { "Lễ trọng", "Lễ kính", "Lễ nhớ", "Lễ nhớ tuỳ ý" };
    public static readonly string[] CustomColors = { "Trắng", "Đỏ", "Xanh", "Tím", "Hồng" };

    /// <summary>13.6e: kiểm một lễ riêng của giáo xứ; trả null nếu hợp lệ, không thì câu báo lỗi tiếng Việt. Ngày 29/2 được chấp nhận (chỉ hiện ở năm nhuận).</summary>
    public static string? ValidateCustom(Custom c)
    {
        if (string.IsNullOrWhiteSpace(c.Name)) return Loc.T("Chưa nhập tên lễ.");
        if (c.Name.Length > 120) return Loc.T("Tên lễ dài quá 120 ký tự.");
        if (c.Month < 1 || c.Month > 12) return Loc.T("Tháng phải từ 1 đến 12.");
        if (c.Day < 1 || c.Day > DateTime.DaysInMonth(2024, c.Month)) return Loc.TF("Tháng {0} không có ngày {1}.", c.Month, c.Day);
        if (!CustomRanks.Contains(c.Rank)) return Loc.T("Bậc lễ không hợp lệ.");
        if (!CustomColors.Contains(c.Color)) return Loc.T("Màu áo lễ không hợp lệ.");
        return null;
    }

    /// <summary>13.6b: số hàng (tuần) của lịch tháng, tuần bắt đầu từ Chúa nhật; 4 đến 6.</summary>
    public static int MonthRows(int year, int month)
    {
        int offset = (int)new DateOnly(year, month, 1).DayOfWeek;
        return (offset + DateTime.DaysInMonth(year, month) + 6) / 7;
    }

    static string SeasonOf(DateOnly d) => LiturgyCalendar.Describe(d).Season;
}
