using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrinhChieu.Services;

/// <summary>Bước 3.11: mã PIN cho thao tác xoá, ghi đè hàng loạt và cài đặt. KHÔNG bao giờ hỏi PIN cho việc chiếu.
/// Chỉ lưu dấu băm (PBKDF2) trong pin.json, không lưu PIN. Quên PIN thì dùng mã đặt lại đã hiện lúc đặt PIN.
/// pin.json không nằm trong gói sao lưu nên khôi phục sang máy khác không mang PIN theo.</summary>
public sealed class PinService
{
    public enum Check { Ok, Wrong, Wait }

    const int Rounds = 100_000, MaxTries = 5;
    static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(30);

    sealed class Data
    {
        public string Salt { get; set; } = "";
        public string Pin { get; set; } = "";
        public string Recovery { get; set; } = "";
    }

    readonly string _file;
    int _wrong;
    DateTime _until;

    public PinService(string file) => _file = file;

    public static PinService Instance { get; } = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrinhChieu", "pin.json"));

    Data? Load()
    {
        try
        {
            if (!File.Exists(_file)) return null;
            var d = JsonSerializer.Deserialize<Data>(File.ReadAllText(_file));
            return d is { Salt.Length: > 0, Pin.Length: > 0 } ? d : null;
        }
        catch (Exception ex) { Logger.Error("Không đọc được pin.json, coi như chưa đặt PIN", ex); return null; }
    }

    public bool IsSet => Load() != null;

    /// <summary>PIN hợp lệ: 4 đến 8 chữ số.</summary>
    public static bool ValidPin(string? pin) => pin is { Length: >= 4 and <= 8 } && pin.All(c => c is >= '0' and <= '9');

    static string Hash(string text, string salt) =>
        Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(text), Convert.FromBase64String(salt), Rounds, HashAlgorithmName.SHA256, 32));

    static string Clean(string code) => new(code.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    /// <summary>Đặt hoặc đổi PIN. Trả về mã đặt lại mới (chỉ hiện một lần).</summary>
    public string Set(string pin)
    {
        if (!ValidPin(pin)) throw new ArgumentException(Loc.T("PIN phải gồm 4 đến 8 chữ số"));
        const string abc = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";   // bỏ các ký tự dễ nhầm
        var code = new string(Enumerable.Range(0, 8).Select(_ => abc[RandomNumberGenerator.GetInt32(abc.Length)]).ToArray());
        string salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_file))!);
        File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(new Data { Salt = salt, Pin = Hash(pin, salt), Recovery = Hash(code, salt) }));
        File.Move(_file + ".tmp", _file, true);
        _wrong = 0;
        return code[..4] + "-" + code[4..];
    }

    public Check Verify(string pin) => Try(d => Hash(pin, d.Salt) == d.Pin);

    /// <summary>Quên PIN: nhập đúng mã đặt lại thì bỏ PIN.</summary>
    public Check Reset(string recoveryCode)
    {
        var r = Try(d => Hash(Clean(recoveryCode), d.Salt) == d.Recovery);
        if (r == Check.Ok) Remove();
        return r;
    }

    public void Remove() { if (File.Exists(_file)) File.Delete(_file); _wrong = 0; }

    /// <summary>Sai 5 lần liền thì phải đợi 30 giây.</summary>
    Check Try(Func<Data, bool> match)
    {
        if (DateTime.UtcNow < _until) return Check.Wait;
        var d = Load();
        if (d == null || match(d)) { _wrong = 0; return Check.Ok; }
        if (++_wrong >= MaxTries) { _wrong = 0; _until = DateTime.UtcNow + Cooldown; return Check.Wait; }
        return Check.Wrong;
    }

    public static void SelfTest(Action<string, bool> check)
    {
        string file = Path.Combine(Path.GetTempPath(), "SMass", "pintest-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var p = new PinService(file);
            check("PIN: chưa đặt thì không chặn", !p.IsSet && p.Verify("0000") == Check.Ok);
            check("PIN: chỉ nhận 4 đến 8 chữ số", !ValidPin("12") && !ValidPin("12a4") && !ValidPin("123456789") && ValidPin("2468"));
            string code = p.Set("2468");
            check("PIN: đúng thì qua, sai thì chặn, file không chứa PIN", p.IsSet && p.Verify("2468") == Check.Ok && p.Verify("1111") == Check.Wrong && !File.ReadAllText(file).Contains("2468"));
            check("PIN: quên thì đặt lại bằng mã (không phân biệt hoa thường, gạch nối)", p.Reset("SAI0-SAI0") == Check.Wrong && p.Reset(code.Replace("-", "").ToLowerInvariant()) == Check.Ok && !p.IsSet);
            p.Set("2468");
            for (int i = 0; i < MaxTries; i++) p.Verify("1111");
            check("PIN: sai 5 lần thì phải đợi", p.Verify("2468") == Check.Wait);
        }
        finally { try { File.Delete(file); } catch { /* file tạm */ } }
    }
}
