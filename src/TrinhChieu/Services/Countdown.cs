using System.Globalization;

namespace TrinhChieu.Services;

/// <summary>12.8: đếm ngược tới giờ lễ. Hết giờ thì đứng ở 0:00 (không tự sang phần kế).</summary>
public static class Countdown
{
    /// <summary>Nhận "7:00", "07:00", "17h30", "17g30". Trả về "HH:mm", null nếu không phải giờ.</summary>
    public static string? Normalize(string? text)
    {
        var p = (text ?? "").Trim().ToLowerInvariant().Replace('h', ':').Replace('g', ':').Split(':');
        if (p.Length != 2) return null;
        if (p[1].Length == 0) p[1] = "0";
        return int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out int h) && h < 24
            && int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out int m) && m < 60
            ? $"{h:00}:{m:00}" : null;
    }

    /// <summary>Thời gian còn lại tới giờ "HH:mm" gần nhất: lệch quá 12 tiếng thì hiểu là hôm khác (lễ 0:15 đặt lúc 23:50).</summary>
    public static TimeSpan Remaining(string time, DateTime now)
    {
        if (Normalize(time) is not { } t) return TimeSpan.Zero;
        var target = now.Date + TimeSpan.ParseExact(t, @"hh\:mm", CultureInfo.InvariantCulture);
        if (target - now > TimeSpan.FromHours(12)) target = target.AddDays(-1);
        else if (now - target > TimeSpan.FromHours(12)) target = target.AddDays(1);
        return target > now ? target - now : TimeSpan.Zero;
    }

    public static string Format(TimeSpan left)
    {
        long s = (long)Math.Ceiling(left.TotalSeconds);
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }

    public static void SelfTest(Action<string, bool> check)
    {
        check("đếm ngược: nhận giờ 7:00, 17h30; từ chối giờ sai", Normalize("7:00") == "07:00" && Normalize("17h30") == "17:30"
            && Normalize("7g") == "07:00" && Normalize("24:00") == null && Normalize("abc") == null && Normalize("7:60") == null);
        var now = new DateTime(2026, 12, 20, 6, 55, 0);
        check("đếm ngược: còn 5 phút; qua giờ thì đứng ở 0:00", Format(Remaining("07:00", now)) == "5:00"
            && Format(Remaining("06:00", now)) == "0:00" && Format(Remaining("08:00", now)) == "1:05:00");
        check("đếm ngược: lễ sau nửa đêm", Format(Remaining("00:15", new DateTime(2026, 12, 24, 23, 50, 0))) == "25:00");
    }
}
