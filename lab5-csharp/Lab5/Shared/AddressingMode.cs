namespace Sysprog.Shared;

public enum AddressingMode { Mixed, DirectOnly, RelativeOnly }

public static class AddressingModeExtensions
{
    public static string Title(this AddressingMode mode) => mode switch
    {
        AddressingMode.DirectOnly => "Только прямая адресация",
        AddressingMode.RelativeOnly => "Только относительная адресация",
        _ => "Смешанная адресация",
    };
}
