using System.Text;
using System.Text.RegularExpressions;

namespace Sysprog.Shared.Helpers;

public static class Operands
{
    private static readonly Regex Register = new(@"\AR(?:[1-9]|1[0-6])\z", RegexOptions.Compiled);
    private static readonly Regex HexDigits = new(@"\A[0-9A-Fa-f]+\z", RegexOptions.Compiled);
    private static readonly Regex Ascii = new(@"\A[\x00-\x7F]+\z", RegexOptions.Compiled);

    public static bool IsRegister(string? operand) =>
        operand != null && Register.IsMatch(operand.ToUpperInvariant());

    public static int RegisterNumber(string register) =>
        int.Parse(register.Substring(1)) - 1;

    public static bool IsCharacterString(string? operand) =>
        IsQuoted(operand, 'C') && Ascii.IsMatch(Content(operand!));

    public static bool IsHexString(string? operand)
    {
        if (!IsQuoted(operand, 'X')) return false;
        var digits = Content(operand!);
        return digits.Length % 2 == 0 && HexDigits.IsMatch(digits);
    }

    public static bool IsRelative(string? operand) =>
        operand != null && operand.Length > 2 && operand.StartsWith("[") && operand.EndsWith("]");

    public static string RelativeTarget(string operand) =>
        operand.Substring(1, operand.Length - 2);

    public static string Content(string quoted) =>
        quoted.Substring(2, quoted.Length - 3);

    public static string ToAsciiHex(string text)
    {
        var result = new StringBuilder();
        foreach (var b in Encoding.ASCII.GetBytes(text))
            result.Append(Numbers.Hex(b & 0xFF, 2));
        return result.ToString();
    }

    private static bool IsQuoted(string? operand, char prefix) =>
        operand != null
        && operand.Length >= 4
        && char.ToUpperInvariant(operand[0]) == prefix
        && operand[1] == '"'
        && operand.EndsWith("\"");
}
