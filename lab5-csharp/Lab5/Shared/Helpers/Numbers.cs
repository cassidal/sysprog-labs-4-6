namespace Sysprog.Shared.Helpers;

public static class Numbers
{
    public static int? ParseDecimal(string? text) => Parse(text, 10);
    public static int? ParseHex(string? text) => Parse(text, 16);
    public static string Hex(int value, int digits) => value.ToString("X" + digits);

    private static int? Parse(string? text, int radix)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var value = 0;
        foreach (var c in text)
        {
            var digit = c switch
            {
                >= '0' and <= '9' => c - '0',
                >= 'A' and <= 'F' => c - 'A' + 10,
                >= 'a' and <= 'f' => c - 'a' + 10,
                _ => -1,
            };
            if (digit < 0 || digit >= radix) return null;
            value = value > (int.MaxValue - digit) / radix ? int.MaxValue : value * radix + digit;
        }
        return value;
    }
}
