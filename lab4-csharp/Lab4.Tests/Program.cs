using System.Text.Json;
using System.Text.Json.Nodes;
using Sysprog.App;
using Sysprog.Shared;
using Sysprog.Shared.Dto;
using Sysprog.Shared.Exceptions;
using Sysprog.Shared.Helpers;

var fixtures = JsonSerializer.Deserialize<List<Fixture>>(
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "java-reference.json")))!;
var checks = 0;
var failures = new List<string>();
foreach (var fixture in fixtures)
{
    try
    {
        var assembler = new Assembler();
        Equal(fixture.Tokens, Parser.ParseCode(fixture.Source), "parser");
        var setupError = Setup(assembler, fixture);
        Equal(fixture.Commands, assembler.Commands.Select(CommandDto.From)
            .Select(c => new[] { c.Name, c.Code, c.Length }).ToArray(), "commands");
        State(assembler, setupError, fixture.States[0]);
        if (setupError == null)
        {
            foreach (var expected in fixture.States.Skip(1))
                State(assembler, Catch(() => assembler.Step()), expected);

            // Полный проход должен иметь то же состояние, что и последовательность шагов.
            var full = new Assembler();
            Setup(full, fixture);
            var error = Catch(() => full.Run());
            var final = fixture.States.Skip(1).FirstOrDefault(s => s["Error"] != null) ?? fixture.States[^1];
            State(full, error, final);
        }

        // Сброс после успешной сборки или ошибки должен полностью очистить состояние.
        var fresh = new Assembler();
        assembler.SetCommands(fresh.Commands.Select(CommandDto.From).ToList());
        assembler.Reset(Parser.ParseCode(Samples.DefaultSample));
        Equal(0, assembler.NextLine, "reset line");
        Equal(false, assembler.IsFinished, "reset finished");
        Equal(0, assembler.EntryAddress, "reset entry");
        Equal(0, assembler.GetObjectCode().Count, "reset code");
        Equal(0, assembler.GetSymbolTable().Count, "reset symbols");
        fresh.Reset(Parser.ParseCode(Samples.DefaultSample));
        Equal(fresh.Run(), assembler.Run(), "run after reset");
    }
    catch (Exception ex)
    {
        failures.Add(fixture.Name + ": " + ex.Message);
    }
}

// Независимые проверки ключевого примера из Java JUnit-тестов.
var sample = new Assembler();
sample.Reset(Parser.ParseCode(Samples.DefaultSample));
Equal(new[] {
    "H PROG 000100 00001E", "T 000100 04 0500010E", "T 000104 03 000028",
    "T 000107 06 48656C6C6F21", "T 00010D 01 0C", "T 00010E 04 09000104",
    "T 000112 04 0D00010D", "T 000116 02 1001", "T 000118 04 15000104",
    "T 00011C 02 18C8", "E 000100",
}, sample.Run(), "default object code");
foreach (var (name, source) in Samples.All)
{
    sample.Reset(Parser.ParseCode(source));
    var error = Catch(() => sample.Run());
    Equal(name.Contains("без ошибок"), error == null, "sample: " + name);
}

// Табличный ввод сохраняет результаты и пошаговые состояния встроенных примеров.
var commandNames = new Assembler().Commands.Select(c => c.Name).ToArray();
foreach (var (name, source) in Samples.All)
{
    var rows = TableInput.LayoutSample(source, commandNames).Select(row => row.ToList()).ToList();
    rows.Insert(1, new List<string> { "", "", "", "" });
    var table = TableInput.ReadSource(rows);
    Equal(Parser.ParseCode(source), table.Lines, "table round trip: " + name);
    Equal(2, table.RowIndices[1], "blank table row: " + name);
    var fromText = new Assembler();
    var fromTable = new Assembler();
    fromText.Reset(Parser.ParseCode(source));
    fromTable.ResetFromTable(rows);
    for (var step = 0; step <= table.Lines.Count + 1; step++)
    {
        var textError = Catch(() => fromText.Step());
        var tableError = Catch(() => fromTable.Step());
        Equal(textError, tableError, "table error: " + name);
        Equal(fromText.GetObjectCode(), fromTable.GetObjectCode(), "table object code: " + name);
        Equal(fromText.GetSymbolTable(), fromTable.GetSymbolTable(), "table symbols: " + name);
        Equal(fromText.NextLine, fromTable.NextLine, "table step: " + name);
        Equal(fromText.IsFinished, fromTable.IsFinished, "table finished: " + name);
        if (textError != null || fromText.IsFinished) break;
    }
    // Возврат из табличного режима в текстовый очищает сведения о колонках.
    fromTable.Reset(Parser.ParseCode(Samples.DefaultSample));
    Equal(null, Catch(() => fromTable.Run()), "reset table mode");
}

foreach (var row in new[]
{
    new[] { "", "", "RET", "" },
    new[] { "", "ADD", "", "R2" },
    new[] { "", "ADD", "R1 R2", "" },
    new[] { "", "BYTE", "1\nRET", "" },
})
    Equal(true, Catch(() => TableInput.ReadSource(new() { row.ToList() })) != null, "invalid source cells");
Equal("C\"Hello world\"", TableInput.ReadSource(new()
{
    new() { "", "BYTE", "C\"Hello world\"", "" },
}).Lines[0][1], "string in one cell");
Equal(true, Catch(() => TableInput.ReadCommands(new() { new() { "JMP", "", "4" } })) != null, "missing opcode");
Equal(new[] { new CommandDto("JMP", "01", "4") }, TableInput.ReadCommands(new()
{
    new() { "", "", "" }, new() { " JMP ", "01", "4" },
}), "command table cells");
foreach (var row in new[]
{
    new[] { "ADD", "R1", "R2", "" },
    new[] { "", "UNKNOWN", "RET", "" },
})
{
    var tableAssembler = new Assembler();
    tableAssembler.ResetFromTable(new()
    {
        new() { "P", "START", "100", "" }, row.ToList(), new() { "", "END", "", "" },
    });
    tableAssembler.Step();
    Equal(true, Catch(() => tableAssembler.Step()) != null, "columns keep their meaning");
    Equal(1, tableAssembler.NextLine, "error at the offending table row");
}

foreach (var failure in failures) Console.Error.WriteLine(failure);
Console.WriteLine($"{fixtures.Count} Java reference cases; {checks} checks; {failures.Count} failures.");
return failures.Count == 0 ? 0 : 1;

string? Setup(Assembler assembler, Fixture fixture) => Catch(() =>
{
    if (fixture.Table != null) assembler.SetCommands(Parser.ParseCommandTable(fixture.Table));
    assembler.Reset(Parser.ParseCode(fixture.Source), fixture.Load);
});

static string? Catch(Action action)
{
    try { action(); return null; }
    catch (AssemblerException ex) { return ex.Message; }
}

void Equal(object? expected, object? actual, string context)
{
    checks++;
    var expectedNode = JsonSerializer.SerializeToNode(expected);
    var actualNode = JsonSerializer.SerializeToNode(actual);
    if (!JsonNode.DeepEquals(expectedNode, actualNode))
        throw new Exception(context + "\nExpected: " + expectedNode + "\nActual: " + actualNode);
}

void State(Assembler assembler, string? error, JsonNode expected)
{
    var actual = JsonSerializer.SerializeToNode(new
    {
        Code = assembler.GetObjectCode(),
        Symbols = assembler.GetSymbolTable().Select(s => new object?[] { s.Name, s.Address, s.PendingReferences }),
        assembler.NextLine,
        Finished = assembler.IsFinished,
        assembler.EntryAddress,
        Error = error,
    });
    checks++;
    if (!JsonNode.DeepEquals(expected, actual))
        throw new Exception("state\nExpected: " + expected + "\nActual: " + actual);
}

internal record Fixture(string Name, string Source, string? Load, string? Table,
    List<List<string>> Tokens, List<List<string>> Commands, List<JsonNode> States);
