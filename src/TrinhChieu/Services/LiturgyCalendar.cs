namespace TrinhChieu.Services;

/// <summary>Lịch phụng vụ offline (Công giáo La-tinh): mùa, tên Chúa nhật, màu theme gợi ý.</summary>
public static class LiturgyCalendar
{
    public sealed record Info(string Season, string ThemeKey, string Label)
    {
        /// <summary>14.7d-2: tên để HIỂN THỊ theo ngôn ngữ đang chọn. <see cref="Label"/> giữ tiếng Việt vì được dùng làm tên lễ lưu và để so sánh.</summary>
        public string Display => LiturgyDay.Show(Label);
    }

    public static DateOnly Easter(int y)
    {
        int a = y % 19, b = y / 100, c = y % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
        int h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7;
        int m = (a + 11 * h + 22 * l) / 451;
        int month = (h + l - 7 * m + 114) / 31, day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(y, month, day);
    }

    public static DateOnly Advent1(int y)
    {
        var xmas = new DateOnly(y, 12, 25);
        int dow = (int)xmas.DayOfWeek;
        return xmas.AddDays(dow == 0 ? -28 : -(dow + 21));
    }

    /// <summary>Chúa nhật Lễ Hiển Linh theo lệ Việt Nam: dời về Chúa nhật từ 2 đến 8/1 (cần chủ dự án đối chiếu lịch giáo phận).</summary>
    public static DateOnly EpiphanySunday(int y)
    {
        var d = new DateOnly(y, 1, 2);
        while (d.DayOfWeek != DayOfWeek.Sunday) d = d.AddDays(1);
        return d;
    }

    /// <summary>Chúa nhật đứng sau Lễ Hiển Linh. Tuần Thường Niên số 1 bắt đầu từ thứ Hai sau ngày này (hoặc sau Lễ Chúa chịu phép rửa dời sang thứ Hai).</summary>
    public static DateOnly BaptismSunday(int y) => EpiphanySunday(y).AddDays(7);

    /// <summary>Ngày Lễ Chúa Giêsu chịu phép rửa: Chúa nhật sau Hiển Linh; nếu Hiển Linh rơi vào 7 hoặc 8/1 thì lễ dời sang thứ Hai liền sau.</summary>
    public static DateOnly Baptism(int y)
    {
        var e = EpiphanySunday(y);
        return e.Day >= 7 ? e.AddDays(1) : e.AddDays(7);
    }

    public static DateOnly NextSunday(DateOnly d)
    {
        while (d.DayOfWeek != DayOfWeek.Sunday) d = d.AddDays(1);
        return d;
    }

    static string Roman(int n)
    {
        var map = new (int, string)[] { (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") };
        var sb = new System.Text.StringBuilder();
        foreach (var (v, s) in map) while (n >= v) { sb.Append(s); n -= v; }
        return sb.ToString();
    }

    /// <summary>Đổi mã mùa của lịch (Vong, GiangSinh...) sang đúng tên mùa dùng trong thư viện (SampleData.Seasons).</summary>
    public static string LibrarySeason(string seasonKey) => seasonKey switch
    {
        "Vong" => "Mùa Vọng",
        "GiangSinh" => "Giáng Sinh",
        "Chay" => "Mùa Chay",
        "PhucSinh" => "Phục Sinh",
        "ThuongNien" => "Thường Niên",
        _ => "",
    };

    /// <summary>Mùa của Chúa nhật tới (tính từ ngày d; d là Chúa nhật thì chính ngày đó), theo tên mùa trong thư viện.</summary>
    public static string NextSundaySeason(DateOnly d) => LibrarySeason(Describe(NextSunday(d)).Season);

    public static Info Describe(DateOnly d)
    {
        int y = d.Year;
        var easter = Easter(y);
        var ash = easter.AddDays(-46);
        var pentecost = easter.AddDays(49);
        var advent1 = Advent1(y);
        var baptism = Baptism(y);
        var baptismSunday = BaptismSunday(y);
        bool sunday = d.DayOfWeek == DayOfWeek.Sunday;

        if (d >= new DateOnly(y, 12, 25))
            return new Info("GiangSinh", "TrangVang", "Mùa Giáng Sinh");
        if (d >= advent1)
        {
            int n = (d.DayNumber - advent1.DayNumber) / 7 + 1;
            if (sunday) return new Info("Vong", n == 3 ? "Hong" : "Tim", $"Chúa nhật {Roman(n)} Mùa Vọng");
            return new Info("Vong", "Tim", "Mùa Vọng");
        }
        if (d <= baptism)
            return new Info("GiangSinh", "TrangVang", d == baptism ? "Lễ Chúa Giêsu chịu phép rửa" : "Mùa Giáng Sinh");
        if (d >= ash && d < easter)
        {
            var lent1 = easter.AddDays(-42);
            if (sunday && d >= lent1)
            {
                int n = (d.DayNumber - lent1.DayNumber) / 7 + 1;
                if (n == 6) return new Info("Chay", "Do", "Chúa nhật Lễ Lá");
                return new Info("Chay", n == 4 ? "Hong" : "Tim", $"Chúa nhật {Roman(n)} Mùa Chay");
            }
            if (d == easter.AddDays(-2)) return new Info("Chay", "Do", "Thứ Sáu Tuần Thánh");
            return new Info("Chay", "Tim", "Mùa Chay");
        }
        if (d >= easter && d <= pentecost)
        {
            if (d == pentecost) return new Info("PhucSinh", "Do", "Lễ Chúa Thánh Thần Hiện Xuống");
            if (sunday)
            {
                int n = (d.DayNumber - easter.DayNumber) / 7 + 1;
                return new Info("PhucSinh", "TrangVang", n == 1 ? "Chúa nhật Phục Sinh" : $"Chúa nhật {Roman(n)} Mùa Phục Sinh");
            }
            return new Info("PhucSinh", "TrangVang", "Mùa Phục Sinh");
        }
        if (sunday)
        {
            int n;
            if (d < ash) n = (d.DayNumber - baptismSunday.DayNumber) / 7 + (baptism == baptismSunday ? 1 : 2);   // lễ Chúa chịu phép rửa dời sang thứ Hai thì Chúa nhật này đã là Chúa nhật II
            else n = 34 - (advent1.AddDays(-7).DayNumber - d.DayNumber) / 7;
            return new Info("ThuongNien", "XanhLa", $"Chúa nhật {Roman(n)} Thường Niên");
        }
        return new Info("ThuongNien", "XanhLa", "Mùa Thường Niên");
    }
}
