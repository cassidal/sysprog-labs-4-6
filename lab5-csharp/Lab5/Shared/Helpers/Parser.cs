using System.Text.RegularExpressions;
using Sysprog.Shared.Dto;
using Sysprog.Shared.Exceptions;

namespace Sysprog.Shared.Helpers;

public static class Parser
{
    // Сохраняем правила токенизации исходной Java-версии, включая кавычки внутри строк.
    private static readonly Regex Word = new("[CXcx]\"[^\"]*(?:\"[^\"]*)*\"|\\S+", RegexOptions.ECMAScript);

    public static List<List<string>> ParseCode(string text) => Regex.Split(text, "\\r?\\n")
        .Select(line => Word.Matches(line).Select(match => match.Value).ToList())
        .Where(words => words.Count > 0).ToList();

    public static List<CommandDto> ParseCommandTable(string text) => ParseCode(text).Select(line =>
    {
        if (line.Count != 3)
            throw new AssemblerException("Неправильный формат строки: " + string.Join(" ", line));
        return new CommandDto(line[0], line[1], line[2]);
    }).ToList();
}
