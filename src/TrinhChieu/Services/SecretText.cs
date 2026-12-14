using System.Security.Cryptography;
using System.Text;

namespace TrinhChieu.Services;

/// <summary>9.1c: cất chuỗi bí mật (địa chỉ camera điện thoại có mật khẩu, về sau là khoá luồng 9.3) vào file cấu hình.
/// Windows: mã hoá bằng DPAPI của tài khoản đang dùng (như mật khẩu OBS ở 8.1), chép file sang máy khác thì không đọc được.
/// Hệ điều hành khác (chỉ để chạy thử): chỉ mã hoá Base64, KHÔNG phải bảo mật.</summary>
public static class SecretText
{
    const string Dpapi = "dpapi:", Plain = "plain:";

    public static string Protect(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        byte[] raw = Encoding.UTF8.GetBytes(text);
        if (OperatingSystem.IsWindows())
            return Dpapi + Convert.ToBase64String(ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser));
        return Plain + Convert.ToBase64String(raw);
    }

    /// <summary>Giải mã; không giải được (khác tài khoản, file hỏng) thì trả chuỗi rỗng, không ném lỗi.</summary>
    public static string Unprotect(string stored)
    {
        if (string.IsNullOrEmpty(stored)) return "";
        try
        {
            if (stored.StartsWith(Dpapi, StringComparison.Ordinal) && OperatingSystem.IsWindows())
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(stored[Dpapi.Length..]), null, DataProtectionScope.CurrentUser));
            if (stored.StartsWith(Plain, StringComparison.Ordinal))
                return Encoding.UTF8.GetString(Convert.FromBase64String(stored[Plain.Length..]));
        }
        catch (Exception ex) { Logger.Error("Không giải mã được chuỗi đã cất", ex); }
        return "";
    }
}
