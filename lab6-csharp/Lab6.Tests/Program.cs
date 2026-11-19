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
        assembler.SetAddressingMode(AddressingMode.Mixed);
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

// Сопоставление текстового и табличного ввода на каждом шаге всех примеров.
foreach (var (name, source) in Samples.All)
{
    var textAssembler = new Assembler();
    var tableAssembler = new Assembler();
    var rows = TableInput.LayoutSample(source, textAssembler.Commands.Select(c => c.Name)).Select(row => row.ToList()).ToList();
    rows.Insert(1, new() { "", "", "", "" });
    textAssembler.Reset(Parser.ParseCode(source));
    var indices = tableAssembler.ResetFromTable(rows);
    Equal(2, indices[1], "blank table row");
    for (var step = 0; step <= indices.Count + 1; step++)
    {
        var textError = Catch(() => textAssembler.Step());
        Equal(textError, Catch(() => tableAssembler.Step()), "table error: " + name);
        Equal(textAssembler.GetObjectCode(), tableAssembler.GetObjectCode(), "table code: " + name);
        Equal(textAssembler.GetSymbolTable(), tableAssembler.GetSymbolTable(), "table symbols: " + name);
        Equal(textAssembler.GetRelocationTable(), tableAssembler.GetRelocationTable(), "table relocations: " + name);
        Equal(textAssembler.NextLine, tableAssembler.NextLine, "table next line: " + name);
        Equal(textAssembler.IsFinished, tableAssembler.IsFinished, "table completion: " + name);
        if (textError != null || textAssembler.IsFinished) break;
    }
}

var saved = new Assembler();
saved.Reset(Parser.ParseCode(Samples.ControlSectionSample));
var savedCode = saved.Run();
var temporary = Path.Combine(Path.GetTempPath(), "lab6-" + Guid.NewGuid().ToString("N"));
var filename = ObjectModuleFile.WithExtension(temporary);
try
{
    ObjectModuleFile.Save(filename, savedCode);
    Equal(savedCode, File.ReadAllLines(filename), "saved object modules");
    Equal(true, filename.EndsWith(".txt"), "default file extension");
    Equal(true, Catch(() => ObjectModuleFile.Save(filename, Array.Empty<string>())) != null, "empty module rejected");
}
finally { File.Delete(filename); }

foreach (var failure in failures) Console.Error.WriteLine(failure);
Console.WriteLine($"{fixtures.Count} Java reference cases; {checks} checks; {failures.Count} failures.");
return failures.Count == 0 ? 0 : 1;

string? Setup(Assembler assembler, Fixture fixture) => Catch(() =>
{
    if (fixture.Table != null) assembler.SetCommands(Parser.ParseCommandTable(fixture.Table));
    assembler.Reset(Parser.ParseCode(fixture.Source));
    assembler.SetAddressingMode(fixture.Mode switch { "DIRECT_ONLY" => AddressingMode.DirectOnly, "RELATIVE_ONLY" => AddressingMode.RelativeOnly, _ => AddressingMode.Mixed });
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
        Symbols = assembler.GetSymbolTable().Select(s => new object?[] { s.Name, s.Address, s.PendingReferences, s.External, s.Section }),
        Relocations = assembler.GetRelocationTable().Select(e => new object?[] { e.Address, e.ExternalReference, e.Section }),
        Sections = assembler.GetSections().Select(e => new object[] { e.Name, e.Length, e.EntryAddress }),
        ExternalReferences = assembler.GetExternalReferences(),
        ExternalReferenceSections = assembler.GetExternalReferenceSections(),
        assembler.CurrentSection,
        assembler.NextLine,
        Finished = assembler.IsFinished,
        assembler.EntryAddress,
        Error = error,
    });
    checks++;
    if (!JsonNode.DeepEquals(expected, actual))
        throw new Exception("state\nExpected: " + expected + "\nActual: " + actual);
}

internal record Fixture(string Name, string Source, string? Load, string? Table, string Mode,
    List<List<string>> Tokens, List<List<string>> Commands, List<JsonNode> States);
