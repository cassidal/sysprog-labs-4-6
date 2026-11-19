using System.Text.RegularExpressions;
using Sysprog.Shared.Dto;
using Sysprog.Shared.Exceptions;
using Sysprog.Shared.Helpers;

namespace Sysprog.Shared.Structure;

public record Command(string Name, int Code, int Length)
{
    public const int MaxCode = 0x3F;
    private static readonly Regex ValidName = new(@"\A[A-Za-z][A-Za-z0-9]*\z");

    public static Command FromDto(CommandDto dto)
    {
        var text = dto.Name + " " + dto.Code + " " + dto.Length;
        if (!ValidName.IsMatch(dto.Name))
            throw new AssemblerException("Название команды должно начинаться с латинской буквы и состоять из латинских букв и цифр: " + text);
        var code = Numbers.ParseHex(dto.Code);
        if (code == null)
            throw new AssemblerException("Код команды должен быть целым числом в 16-ричном формате: " + text);
        if (code > MaxCode)
            throw new AssemblerException("Код команды должен быть значением от 00 до 3F (6 бит): " + text);
        var length = Numbers.ParseHex(dto.Length);
        if (length == null)
            throw new AssemblerException("Длина команды должна быть целым числом в 16-ричном формате: " + text);
        if (length is not (1 or 2 or 4))
            throw new AssemblerException("Длина команды должна быть 1, 2 или 4: " + text);
        return new Command(dto.Name, code.Value, length.Value);
    }
}
