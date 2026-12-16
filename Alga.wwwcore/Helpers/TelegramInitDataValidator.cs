using System.Text.Json;
using System.Text;
using System.Security.Cryptography;
using System.Globalization;
using System.Web;

namespace Alga.wwwcore.Helpers;

public static class TelegramInitDataValidator
{
    public class UserData
    {
        public long id { get; set; }
        public string? first_name { get; set; }
        public string? last_name { get; set; }
        public string? username { get; set; }
        public string? language_code { get; set; }
        public bool allows_write_to_pm { get; set; }
        public string? photo_url { get; set; }
    }

    public class InitData
    {
        public UserData? user { get; set; }
        public string? chat_instance { get; set; }
        public string? chat_type { get; set; }
        public long auth_date { get; set; }
        public string? hash { get; set; }
        public string? signature { get; set; }
    }

    public static InitData Parse(string initData)
    {
        if (string.IsNullOrEmpty(initData)) throw new ArgumentNullException(nameof(initData));

        var parsed = HttpUtility.ParseQueryString(initData);

        if (parsed["user"] == null) throw new ArgumentException("Missing 'user' in initData");
        if (parsed["auth_date"] == null) throw new ArgumentException("Missing 'auth_date' in initData");

        return new InitData
        {
            user = JsonSerializer.Deserialize(parsed["user"]!, TelegramJsonContext.Default.UserData)
                ?? throw new ArgumentException("Missing valid user object in initData"),
            chat_instance = parsed["chat_instance"] ?? string.Empty,
            chat_type = parsed["chat_type"] ?? string.Empty,
            auth_date = long.Parse(parsed["auth_date"]!, CultureInfo.InvariantCulture),
            hash = parsed["hash"] ?? string.Empty,
            signature = parsed["signature"] ?? string.Empty
        };
    }

    public static bool IsValid(string initData, string botToken)
        => IsValidCore(initData, botToken, null, DateTimeOffset.UtcNow, TimeSpan.Zero);

    // Opt in to expiration. HMAC alone does not prevent replay of a valid payload.
    public static bool IsValid(string initData, string botToken, TimeSpan maxAge, TimeSpan? clockSkew = null)
    {
        if (maxAge <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(maxAge));
        var skew = clockSkew ?? TimeSpan.FromMinutes(1);
        if (skew < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(clockSkew));
        return IsValidCore(initData, botToken, maxAge, DateTimeOffset.UtcNow, skew);
    }

    private static int Hex(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => c - 'a' + 10,
        >= 'A' and <= 'F' => c - 'A' + 10,
        _ => -1
    };

    private static bool IsValidCore(string initData, string botToken, TimeSpan? maxAge,
        DateTimeOffset now, TimeSpan clockSkew)
    {
        if (string.IsNullOrEmpty(initData) || string.IsNullOrEmpty(botToken)) return false;
        var parsed = HttpUtility.ParseQueryString(initData);
        foreach (var key in parsed.AllKeys)
            if (string.IsNullOrEmpty(key) || parsed.GetValues(key)?.Length != 1) return false;

        var received = parsed["hash"];
        if (received is null || received.Length != 64) return false;
        Span<byte> receivedHash = stackalloc byte[32];
        for (var i = 0; i < receivedHash.Length; i++)
        {
            int high = Hex(received[i * 2]), low = Hex(received[i * 2 + 1]);
            if (high < 0 || low < 0) return false;
            receivedHash[i] = (byte)((high << 4) | low);
        }

        if (maxAge.HasValue)
        {
            if (!long.TryParse(parsed["auth_date"], NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp))
                return false;
            DateTimeOffset authDate;
            try { authDate = DateTimeOffset.FromUnixTimeSeconds(timestamp); }
            catch (ArgumentOutOfRangeException) { return false; }
            var age = now - authDate;
            if (age > maxAge.Value || age < -clockSkew) return false;
        }

        parsed.Remove("hash");
        var keys = parsed.AllKeys;
        Array.Sort(keys, StringComparer.Ordinal);
        var sb = new StringBuilder();
        foreach (var key in keys)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(key).Append('=').Append(parsed[key]);
        }

        Span<byte> secret = stackalloc byte[32];
        Span<byte> computed = stackalloc byte[32];
        var token = Encoding.UTF8.GetBytes(botToken);
        try
        {
            HMACSHA256.HashData("WebAppData"u8, token, secret);
            HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(sb.ToString()), computed);
            return CryptographicOperations.FixedTimeEquals(computed, receivedHash);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(token);
            CryptographicOperations.ZeroMemory(secret);
            CryptographicOperations.ZeroMemory(computed);
        }
    }
}
