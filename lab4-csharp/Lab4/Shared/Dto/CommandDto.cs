using Sysprog.Shared.Helpers;
using Sysprog.Shared.Structure;

namespace Sysprog.Shared.Dto;

public record CommandDto(string Name, string Code, string Length)
{
    public static CommandDto From(Command command) =>
        new(command.Name, Numbers.Hex(command.Code, 2), Numbers.Hex(command.Length, 1));
}
