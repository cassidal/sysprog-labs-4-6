using Sysprog.Shared.Dto;
using Sysprog.Shared.Exceptions;
using Sysprog.Shared.Structure;

namespace Sysprog.Shared.Helpers;

// Преобразование ячеек не зависит от Windows Forms и не сдвигает пустые поля.
public static class TableInput
{
    public static (List<List<string>> Lines, List<int> RowIndices, List<CodeLine> Fields) ReadSource(List<List<string>> rows)
    {
        var lines = new List<List<string>>();
        var indices = new List<int>();
        var fields = new List<CodeLine>();
        for (var index = 0; index < rows.Count; index++)
        {
            var cells = ReadCells(rows[index], 4, index);
            if (cells.All(string.IsNullOrEmpty)) continue;
            if (cells[1].Length == 0)
                throw Error(index, "Заполните колонку «Команда»");
            if (cells[2].Length == 0 && cells[3].Length != 0)
                throw Error(index, "Второй операнд не может быть задан без первого");
            lines.Add(cells.Where(cell => cell.Length != 0).ToList());
            indices.Add(index);
            fields.Add(new CodeLine(cells[0].Length == 0 ? null : cells[0].ToUpperInvariant(),
                cells[1].ToUpperInvariant(), cells[2].Length == 0 ? null : cells[2],
                cells[3].Length == 0 ? null : cells[3]));
        }
        return (lines, indices, fields);
    }

    public static List<CommandDto> ReadCommands(List<List<string>> rows)
    {
        var commands = new List<CommandDto>();
        for (var index = 0; index < rows.Count; index++)
        {
            var cells = ReadCells(rows[index], 3, index);
            if (cells.All(string.IsNullOrEmpty)) continue;
            if (cells.Any(string.IsNullOrEmpty))
                throw Error(index, "Заполните имя, код и длину команды");
            commands.Add(new CommandDto(cells[0], cells[1], cells[2]));
        }
        return commands;
    }

    public static List<string[]> LayoutSample(string source, IEnumerable<string> commandNames)
    {
        var operations = Operations(commandNames);
        var result = new List<string[]>();
        foreach (var line in source.Replace("\r\n", "\n").Split('\n'))
        {
            var parsed = Parser.ParseCode(line);
            if (parsed.Count == 0) continue;
            var words = parsed[0];
            var hasLabel = !operations.Contains(words[0])
                && (words.Count > 1 && operations.Contains(words[1]) || !char.IsWhiteSpace(line[0]));
            var offset = hasLabel ? 0 : 1;
            if (words.Count + offset > 4)
                throw new AssemblerException("В строке примера больше полей, чем колонок таблицы: " + line);
            var cells = new[] { "", "", "", "" };
            words.CopyTo(cells, offset);
            result.Add(cells);
        }
        return result;
    }

    private static List<string> ReadCells(List<string> row, int count, int index)
    {
        if (row.Count != count) throw Error(index, "Неверное количество колонок");
        return row.Select(value =>
        {
            var cell = value.Trim(' ', '\t');
            if (cell.Length == 0) return "";
            if (cell.Contains('\n') || cell.Contains('\r'))
                throw Error(index, "В одной ячейке нельзя вводить несколько строк");
            var words = Parser.ParseCode(cell);
            if (words.Count != 1 || words[0].Count != 1 || words[0][0] != cell)
                throw Error(index, "В каждой ячейке должно быть одно значение; операнды вводятся в отдельные колонки");
            return cell;
        }).ToList();
    }

    private static AssemblerException Error(int index, string message) => new("Строка таблицы " + (index + 1) + ": " + message);

    private static HashSet<string> Operations(IEnumerable<string> commandNames)
    {
        var operations = new HashSet<string>(commandNames, StringComparer.OrdinalIgnoreCase);
        operations.UnionWith(["START", "END", "WORD", "BYTE", "RESB", "RESW", "CSECT", "EXTDEF", "EXTREF"]);
        return operations;
    }
}
