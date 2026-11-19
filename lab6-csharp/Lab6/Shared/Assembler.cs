using System.Text.RegularExpressions;
using Sysprog.Shared.Dto;
using Sysprog.Shared.Exceptions;
using Sysprog.Shared.Helpers;
using Sysprog.Shared.Structure;
using static Sysprog.Shared.Helpers.Numbers;

namespace Sysprog.Shared;

public class Assembler
{
    public const string UnresolvedOperand = "FFFFFF";

    private const int MaxAddress = 0xFFFFFF;
    private const int MaxWord = 0xFFFFFF;
    private const int MaxByte = 0xFF;
    private const int MaxRecordLength = 0xFF;
    private const int WordSize = 3;

    private const int AddressingValue = 0;
    private const int AddressingDirect = 1;
    private const int AddressingRelative = 2;

    private const int MaxLabelLength = 10;
    private static readonly Regex LabelPattern = new(@"\A[A-Za-z][A-Za-z0-9_]*\z");
    private static readonly string[] Directives = ["START", "END", "WORD", "BYTE", "RESB", "RESW", "CSECT", "EXTDEF", "EXTREF"];

    private List<Command> commands = new()
    {
            new Command("JMP", 0x01, 4),
            new Command("LOADR1", 0x02, 4),
            new Command("LOADR2", 0x03, 4),
            new Command("ADD", 0x04, 2),
            new Command("SAVER1", 0x05, 4),
            new Command("INT", 0x06, 2),
            new Command("SUB", 0x07, 2),
            new Command("MUL", 0x08, 2),
            new Command("CALL", 0x09, 4),
            new Command("RET", 0x0A, 1)
    };

    private readonly Dictionary<string, Symbol> symbolTable = new();
    private readonly List<string> objectCode = new();
    private List<List<string>> source = new();
    private readonly List<RelocationEntry> relocationTable = new();
    private AddressingMode addressingMode = AddressingMode.Mixed;
    private List<CodeLine>? tableLines;
    private int nextLine;
    private bool started;
    private bool finished;
    private bool failed;
    private string currentSection = "";
    private bool bodyStarted;
    private readonly List<Section> sections = new();
    private readonly List<string> completedCode = new();
    private readonly List<string> declaredExternalNames = new();
    private readonly List<string> declaredExternalReferences = new();
    private readonly HashSet<string> exportedNames = new();
    private readonly List<string> externalReferences = new();
    private readonly List<string> externalReferenceSections = new();
    private int sectionRelocationsFrom;
    private int startAddress;
    private int entryAddress;
    private int locationCounter;

    private sealed class Symbol(string name, string section)
    {
        public string Name { get; } = name;
        public string Section { get; } = section;
        public bool External { get; set; }
        public int? Address { get; set; }
        public List<PendingReference> PendingReferences { get; } = new();
    }

    private sealed record PendingReference(int CommandAddress, int RecordIndex, int NextCommandAddress, int Addressing, string SourceText);

    public IReadOnlyList<Command> Commands => commands.AsReadOnly();
    public IReadOnlyList<SymbolicName> GetSymbolTable() => symbolTable.Values
        .Select(s => new SymbolicName(s.Name, s.Address,
            s.PendingReferences.Select(r => r.CommandAddress).ToArray(), s.External, s.Section)).ToArray();
    public IReadOnlyList<string> GetObjectCode() => completedCode.Concat(CurrentSectionRecords()).ToArray();
    public AddressingMode AddressingMode => addressingMode;
    public void SetAddressingMode(AddressingMode mode)
    {
        if (started && !finished && !failed)
            throw new AssemblerException("Перед сменой режима адресации выполните сброс");
        addressingMode = mode;
    }
    public IReadOnlyList<RelocationEntry> GetRelocationTable() => relocationTable.ToArray();
    public IReadOnlyList<Section> GetSections() => sections.ToArray();
    public string CurrentSection => currentSection;
    public IReadOnlyList<SymbolicName> GetExternalNames() => GetSymbolTable().Where(s => s.External).ToArray();
    public IReadOnlyList<string> GetExternalReferences() => externalReferences.ToArray();
    public IReadOnlyList<string> GetExternalReferenceSections() => externalReferenceSections.ToArray();

    private List<string> CurrentSectionRecords()
    {
        if (objectCode.Count == 0) return new();
        var records = new List<string> { objectCode[0] };
        foreach (var name in declaredExternalNames)
        {
            var symbol = FindSymbol(name)!;
            records.Add("D " + name + " " + (symbol.Address == null ? UnresolvedOperand : Hex(symbol.Address.Value, 6)));
        }
        foreach (var name in declaredExternalReferences) records.Add("R " + name);
        foreach (var entry in relocationTable.Skip(sectionRelocationsFrom))
            records.Add("M " + Hex(entry.Address, 6) + (entry.ExternalReference == null ? "" : " " + entry.ExternalReference));
        records.AddRange(objectCode.Skip(1));
        return records;
    }

    public int EntryAddress => entryAddress;
    public bool IsFinished => finished;
    public int NextLine => nextLine;
    public int LineCount => source.Count;

    public void SetCommands(List<CommandDto> table)
    {
        if (table.Count == 0)
            throw new AssemblerException("Таблица кодов операций пуста");

        List<Command> newCommands = table.Select(Command.FromDto).ToList();

        RequireUnique(newCommands, c => c.Name.ToUpperInvariant(), "Все имена команд должны быть уникальными");
        if (newCommands.Any(c => IsDirective(c.Name) || Operands.IsRegister(c.Name)))
            throw new AssemblerException("Имена команд не должны совпадать с именами директив и регистров");
        RequireUnique(newCommands, c => c.Code, "Все коды команд должны быть уникальными");

        commands = newCommands;
    }

    public IReadOnlyList<int> ResetFromTable(List<List<string>> rows)
    {
        var table = TableInput.ReadSource(rows);
        Reset(table.Lines);
        tableLines = table.Fields;
        return table.RowIndices;
    }

    public void Reset(List<List<string>> source)
    {
        this.source = source.Select(words => words.ToList()).ToList();
        tableLines = null;
        symbolTable.Clear();
        objectCode.Clear();
        relocationTable.Clear();
        nextLine = 0;
        started = false;
        finished = false;
        failed = false;
        currentSection = "";
        bodyStarted = false;
        sections.Clear();
        completedCode.Clear();
        declaredExternalNames.Clear();
        declaredExternalReferences.Clear();
        exportedNames.Clear();
        externalReferences.Clear();
        externalReferenceSections.Clear();
        sectionRelocationsFrom = 0;
        startAddress = 0;
        entryAddress = 0;
        locationCounter = 0;
    }

    public bool Step()
    {
        if (failed)
            throw new AssemblerException("Ассемблирование остановлено из-за ошибки: исправьте её и нажмите «Сброс»");
        if (finished)
            return true;

        try
        {
            ProcessNextLine();
        }
        catch (AssemblerException)
        {
            failed = true;
            throw;
        }
        return finished;
    }

    public IReadOnlyList<string> Run()
    {
        while (!Step())
        {
        }
        return GetObjectCode();
    }

    private void ProcessNextLine()
    {
        if (source.Count == 0)
            throw new AssemblerException("Исходный текст пуст: программа должна начинаться с директивы START");
        if (nextLine >= source.Count)
            throw new AssemblerException("Не найдена директива END (точка входа в программу).");

        List<string> words = source[nextLine];
        string text = string.Join(" ", words);
        CodeLine line = tableLines == null ? ParseSourceLine(words) : ParseTableLine(tableLines[nextLine], text);

        if (!started && line.Command != "START")
            throw Error("Программа должна начинаться с директивы START", text);
        if (line.Command == "END" && line.Label != null)
            throw Error("Перед директивой END не должно быть метки: она указывала бы за пределы программы", text);

        bool declaration = IsExternalDirective(line.Command);
        bool boundary = line.Command == "START" || line.Command == "CSECT" || line.Command == "END";
        if (declaration && bodyStarted)
            throw Error("Директива " + line.Command + " должна стоять сразу после START или CSECT,"
                    + " до первой команды или директивы данных секции", text);
        bool definesLabel = started && line.Label != null && !declaration && !boundary;
        int labelAddress = locationCounter;
        if (definesLabel)
            ValidateSymbolDefinition(line.Label!, text);
        if (!declaration && !boundary)
            bodyStarted = true;

        switch (line.Command)
        {
            case "START": ProcessStart(line, text); break;
            case "END": ProcessEnd(line, text); break;
            case "CSECT":
                ValidateSectionName(line.Label, text);
                FinishSection(line, text);
                StartSection(line.Label!);
                break;
            case "EXTDEF": case "EXTREF": ProcessExternalDeclaration(line, text); break;
            case "WORD": ProcessWord(line, text); break;
            case "BYTE": ProcessByte(line, text); break;
            case "RESB": case "RESW": ProcessReserve(line, text); break;
            default: ProcessCommand(line, text); break;
        }

        if (definesLabel)
            DefineSymbol(line.Label!, labelAddress);
        nextLine++;
    }

    private void ProcessStart(CodeLine line, string text)
    {
        if (started)
            throw Error("START должен быть единственным, в начале исходного кода", text);
        if (line.SecondOperand != null)
            throw Error("Ожидается один операнд, но найдено два", text);
        if (line.Label == null)
            throw Error("Перед директивой START должна быть метка (имя программы)", text);

        startAddress = ParseStartAddress(line.FirstOperand, text);
        ValidateSectionName(line.Label, text);
        StartSection(line.Label!);
        started = true;
    }

    private static int ParseStartAddress(string? operand, string text)
    {
        if (operand != null && !(Numbers.ParseHex(operand) == 0))
            throw Error("Программа в перемещаемом формате ассемблируется с адреса 0:"
                    + " операнд START должен отсутствовать или быть равен 0", text);
        return 0;
    }

    private void ValidateSectionName(string? name, string text)
    {
        if (name == null)
            throw Error("Перед директивой CSECT должна быть метка (имя секции)", text);
        if (name == currentSection || sections.Any(section => section.Name == name))
            throw Error("Имя секции " + name + " уже используется", text);
    }

    private void StartSection(string name)
    {
        currentSection = name;
        locationCounter = 0;
        entryAddress = 0;
        bodyStarted = false;
        declaredExternalNames.Clear();
        declaredExternalReferences.Clear();
        sectionRelocationsFrom = relocationTable.Count;
        objectCode.Add("H " + name + " 000000");
    }

    private void ProcessEnd(CodeLine line, string text)
    {
        if (nextLine + 1 < source.Count)
            throw Error("Текст после директивы END", string.Join(" ", source[nextLine + 1]));
        FinishSection(line, text);
        finished = true;
    }

    private void FinishSection(CodeLine line, string text)
    {
        if (line.SecondOperand != null)
            throw Error("Ожидается максимум один операнд (точка входа), но найдено два", text);
        if (locationCounter == 0)
            throw Error("Секция " + currentSection + " не содержит ни одной команды или данных", text);
        entryAddress = ResolveEntryAddress(line.FirstOperand, text);
        if (!IsInsideProgram(entryAddress))
            throw Error("Адрес входа в секцию " + currentSection + " должен лежать в её пределах (000000-"
                    + Hex(locationCounter - 1, 6) + ")", text);
        foreach (string name in declaredExternalNames)
            if (FindSymbol(name)!.Address == null)
                throw Error("Внешнее имя " + name + ", объявленное в EXTDEF, не определено в программе"
                        + " (секция " + currentSection + ")", text);
        RequireAllSymbolsDefined(text);
        objectCode[0] = objectCode[0] + " " + Hex(locationCounter, 6);
        objectCode.Add("E " + Hex(entryAddress, 6));
        sections.Add(new Section(currentSection, locationCounter, entryAddress));
        completedCode.AddRange(CurrentSectionRecords());
        objectCode.Clear();
    }

    private static bool IsExternalDirective(string word)
    {
        return word.Equals("EXTDEF", StringComparison.OrdinalIgnoreCase) || word.Equals("EXTREF", StringComparison.OrdinalIgnoreCase);
    }

    private void ProcessExternalDeclaration(CodeLine line, string text)
    {
        if (line.Label != null)
            throw Error("Перед директивой " + line.Command + " не должно быть метки", text);
        if (line.FirstOperand == null)
            throw Error("Директива " + line.Command + " должна содержать одно или два имени", text);
        List<string> names = new[] { line.FirstOperand, line.SecondOperand }
                .Where(name => name != null).Select(name => name!.ToUpperInvariant()).ToList();
        HashSet<string> seen = new();
        // Validate the whole declaration before changing the tables.
        foreach (string name in names)
        {
            if (!LabelPattern.IsMatch(name))
                throw Error("Операнд директивы " + line.Command + " должен быть именем", text);
            string? problem = LabelProblem(name);
            if (problem != null) throw Error(problem, text);
            if (declaredExternalNames.Contains(name))
                throw Error("Имя " + name + " уже объявлено в EXTDEF", text);
            if (declaredExternalReferences.Contains(name))
                throw Error("Имя " + name + " уже объявлено в EXTREF", text);
            if (!seen.Add(name))
                throw Error("Имя " + name + " уже объявлено в " + line.Command, text);
            if (line.Command == "EXTDEF" && exportedNames.Contains(name))
                throw Error("Внешнее имя " + name + " уже экспортируется другой секцией", text);
        }
        foreach (string name in names)
        {
            if (line.Command == "EXTDEF")
            {
                declaredExternalNames.Add(name);
                exportedNames.Add(name);
                Symbol? symbol = new Symbol(name, currentSection);
                symbol.External = true;
                symbolTable.Add(SymbolKey(name), symbol);
            }
            else
            {
                declaredExternalReferences.Add(name);
                externalReferences.Add(name);
                externalReferenceSections.Add(currentSection);
            }
        }
    }

    private int ResolveEntryAddress(string? operand, string text)
    {
        if (operand == null)
            return startAddress;

        if (declaredExternalReferences.Contains(operand.ToUpperInvariant()))
            throw Error("Точкой входа не может быть внешняя ссылка " + operand.ToUpperInvariant(), text);
        Symbol? symbol = IsLabel(operand) ? FindSymbol(operand) : null;
        if (symbol != null && symbol.Address != null)
            return symbol.Address.Value;
        if (symbol != null)
            throw Error("Метка точки входа " + symbol.Name + " не определена в программе", text);

        int? address = Numbers.ParseHex(operand);
        if (address != null)
            return address.Value;

        if (IsLabel(operand))
            throw Error("Метка точки входа не найдена в ТСИ", text);
        throw Error("Невозможно преобразовать операнд END в метку или 16-ричный адрес входа в программу", text);
    }

    private void RequireAllSymbolsDefined(string text)
    {
        string undefined = string.Join("; ", symbolTable.Values
            .Where(s => s.Section == currentSection && s.Address == null)
            .Select(s => s.Name + " (ссылки из команд по адресам "
                + string.Join(", ", s.PendingReferences.Select(r => Hex(r.CommandAddress, 6))) + ")"));

        if (undefined.Length != 0)
            throw Error("К концу секции " + currentSection + " остались неопределёнными метки, на которые есть ссылки: " + undefined, text);
    }

    private bool IsInsideProgram(int address)
    {
        return address >= startAddress && address < locationCounter;
    }

    private void ProcessWord(CodeLine line, string text)
    {
        RequireOneOperand(line, text);
        int value = ParseDecimal(line.FirstOperand, 0, MaxWord, text);

        Emit(WordSize, Hex(value, 6), text);
    }

    private void ProcessByte(CodeLine line, string text)
    {
        RequireOneOperand(line, text);
        string operand = line.FirstOperand!;

        if (Operands.IsCharacterString(operand))
        {
            string symbols = Operands.Content(operand);
            EmitString(symbols.Length, Operands.ToAsciiHex(symbols), text);
            return;
        }

        if (Operands.IsHexString(operand))
        {
            string digits = Operands.Content(operand).ToUpperInvariant();
            EmitString(digits.Length / 2, digits, text);
            return;
        }

        if (Numbers.ParseDecimal(operand) == null)
            throw Error("Невозможно преобразовать первый операнд в число, символьную или шестнадцатеричную строку", text);

        int value = ParseDecimal(operand, 0, MaxByte, text);
        Emit(1, Hex(value, 2), text);
    }

    private void ProcessReserve(CodeLine line, string text)
    {
        RequireOneOperand(line, text);
        bool words = line.Command == "RESW";
        int count = ParseDecimal(line.FirstOperand, 1, words ? MaxRecordLength / WordSize : MaxRecordLength, text);

        Emit(words ? count * WordSize : count, null, text);
    }

    private void EmitString(int size, string? code, string text)
    {
        if (size > MaxRecordLength)
            throw Error("Длина строки не должна превышать " + MaxRecordLength + " байт (сейчас " + size + ")", text);
        Emit(size, code, text);
    }

    private void ProcessCommand(CodeLine line, string text)
    {
        Command? command = FindCommand(line.Command);
        if (command == null)
            throw Error("Неизвестная команда", text);

        switch (command.Length)
        {
            case 1: ProcessCommandWithoutOperands(command, line, text); break;
            case 2: ProcessShortCommand(command, line, text); break;
            default: ProcessLongCommand(command, line, text); break;
        }
    }

    private void ProcessCommandWithoutOperands(Command command, CodeLine line, string text)
    {
        if (line.FirstOperand != null)
            throw Error("Ожидается ноль операндов", text);

        Emit(command.Length, Opcode(command, AddressingValue), text);
    }

    private void ProcessShortCommand(Command command, CodeLine line, string text)
    {
        string? first = line.FirstOperand;
        string? second = line.SecondOperand;

        if (first == null)
            throw Error("Ожидается минимум один операнд, но было получено ноль", text);

        if (second != null)
        {
            if (!Operands.IsRegister(first) || !Operands.IsRegister(second))
                throw Error("Неверный формат команды. Ожидалось два регистра", text);

            Emit(command.Length, Opcode(command, AddressingValue)
                    + Hex(Operands.RegisterNumber(first.ToUpperInvariant()), 1)
                    + Hex(Operands.RegisterNumber(second.ToUpperInvariant()), 1), text);
            return;
        }

        int value = ParseDecimal(first, 0, MaxByte, text);
        Emit(command.Length, Opcode(command, AddressingValue) + Hex(value, 2), text);
    }

    private void ProcessLongCommand(Command command, CodeLine line, string text)
    {
        RequireOneOperand(line, text);
        string operand = line.FirstOperand!;

        if (Operands.IsRelative(operand))
        {
            string target = Operands.RelativeTarget(operand);
            if (!LooksLikeLabel(target))
                throw Error("В квадратных скобках относительной адресации ожидается метка", text);
            ProcessLabelOperand(command, target, AddressingRelative, text);
            return;
        }

        if (LooksLikeLabel(operand))
        {
            ProcessLabelOperand(command, operand, AddressingDirect, text);
            return;
        }

        int? value = Numbers.ParseDecimal(operand);
        if (value == null || value > MaxWord)
            throw Error("Недопустимое значение операнда", text);

        Emit(command.Length, Opcode(command, AddressingValue) + Hex(value.Value, 6), text);
    }

    private void ProcessLabelOperand(Command command, string operand, int addressing, string text)
    {
        if (declaredExternalReferences.Contains(operand.ToUpperInvariant()))
        {
            if (addressing == AddressingRelative)
                throw Error("Внешнюю ссылку " + operand.ToUpperInvariant() + " нельзя адресовать относительно:"
                        + " её адрес станет известен только при загрузке", text);
            if (addressingMode == AddressingMode.RelativeOnly)
                throw Error("Внешняя ссылка " + operand.ToUpperInvariant() + " адресуется только прямо,"
                        + " а прямая адресация запрещена в режиме «" + addressingMode.Title() + "»", text);
            int address = locationCounter;
            Emit(command.Length, Opcode(command, AddressingDirect) + "000000", text);
            relocationTable.Add(new RelocationEntry(address, operand.ToUpperInvariant(), currentSection));
            return;
        }
        RequireAddressingAllowed(addressing, text);
        string? problem = LabelProblem(operand);
        if (problem != null)
            throw Error("Операнд не может быть меткой. " + problem, text);

        Symbol? symbol = FindSymbol(operand);
        if (symbol != null && symbol.Address != null)
        {
            int knownCommandAddress = locationCounter;
            Emit(command.Length, Opcode(command, addressing)
                    + EncodeTarget(symbol.Address!.Value, locationCounter + command.Length, addressing, text), text);
            if (addressing == AddressingDirect)
                relocationTable.Add(new RelocationEntry(knownCommandAddress, null, currentSection));
            return;
        }

        if (symbol == null)
        {
            symbol = new Symbol(operand.ToUpperInvariant(), currentSection);
            symbolTable.Add(SymbolKey(symbol.Name), symbol);
        }

        int commandAddress = locationCounter;
        Emit(command.Length, Opcode(command, addressing) + UnresolvedOperand, text);
        symbol.PendingReferences.Add(new PendingReference(commandAddress, objectCode.Count - 1,
                locationCounter, addressing, text));
        if (addressing == AddressingDirect)
            relocationTable.Add(new RelocationEntry(commandAddress, null, currentSection));
    }

    private void RequireAddressingAllowed(int addressing, string text)
    {
        if (addressing == AddressingDirect && addressingMode == AddressingMode.RelativeOnly)
            throw Error("Прямая адресация запрещена в режиме «" + addressingMode.Title() + "»:"
                    + " операнд-метку нужно записать в квадратных скобках [метка]", text);
        if (addressing == AddressingRelative && addressingMode == AddressingMode.DirectOnly)
            throw Error("Относительная адресация [метка] запрещена в режиме «" + addressingMode.Title() + "»:"
                    + " операнд-метку нужно записать без квадратных скобок", text);
    }

    private static string EncodeTarget(int target, int nextAddress, int addressing, string text)
    {
        if (addressing == AddressingDirect)
            return Hex(target, 6);
        int offset = target - nextAddress;
        if (offset < -0x800000 || offset > 0x7FFFFF)
            throw Error("Смещение до метки не помещается в 3 байта", text);
        return Hex(offset & MaxWord, 6);
    }

    private static string Opcode(Command command, int addressing)
    {
        return Hex(command.Code << 2 | addressing, 2);
    }

    private void Emit(int size, string? code, string text)
    {
        if ((long)locationCounter + size > MaxAddress)
            throw Error("Длина секции не помещается в 3 байта (максимум FFFFFF)", text);

        objectCode.Add("T " + Hex(locationCounter, 6) + " " + Hex(size, 2) + (code == null ? "" : " " + code));
        locationCounter += size;
    }

    private void ValidateSymbolDefinition(string label, string text)
    {
        if (declaredExternalReferences.Contains(label.ToUpperInvariant()))
            throw Error("Метка " + label + " объявлена в EXTREF как внешняя ссылка и не может определяться в этой секции", text);
        Symbol? symbol = FindSymbol(label);
        if (symbol != null && symbol.Address != null)
            throw Error("Такая метка уже есть в ТСИ", text);
        if (symbol != null)
            foreach (PendingReference reference in symbol.PendingReferences)
                EncodeTarget(locationCounter, reference.NextCommandAddress, reference.Addressing, reference.SourceText);
    }

    // Commit a definition only after the labelled instruction/data has been validated and emitted.
    private void DefineSymbol(string label, int address)
    {
        Symbol? symbol = FindSymbol(label);
        if (symbol == null)
        {
            symbol = new Symbol(label, currentSection);
            symbolTable.Add(SymbolKey(label), symbol);
        }
        symbol.Address = address;
        ResolvePendingReferences(symbol);
    }

    private void ResolvePendingReferences(Symbol symbol)
    {
        foreach (PendingReference reference in symbol.PendingReferences)
        {
            string address = EncodeTarget(symbol.Address!.Value, reference.NextCommandAddress,
                    reference.Addressing, reference.SourceText);
            string record = objectCode[reference.RecordIndex];
            objectCode[reference.RecordIndex] = record[..(record.Length - address.Length)] + address;
        }
        symbol.PendingReferences.Clear();
    }

    private CodeLine ParseTableLine(CodeLine line, string text)
    {
        // В таблице положение метки и команды задано колонками, а не угадывается по словам.
        if (line.Label != null && !IsLabel(line.Label))
            throw Error(LabelProblem(line.Label) ?? "Некорректная метка: " + line.Label, text);
        if (!IsCommandOrDirective(line.Command))
            throw UnknownCommandError(line.Command, text);
        return line;
    }

    private CodeLine ParseSourceLine(List<string> words)
    {
        string first = words[0];
        string second = words.Count > 1 ? words[1] : "";
        string? third = words.Count > 2 ? words[2] : null;
        string? fourth = words.Count > 3 ? words[3] : null;

        switch (words.Count)
        {
            case 1:
                if (IsCommand(first) || first.Equals("END", StringComparison.OrdinalIgnoreCase) || first.Equals("CSECT", StringComparison.OrdinalIgnoreCase))
                    return new CodeLine(null, first.ToUpperInvariant(), null, null);
                break;
            case 2:
                if (IsLabel(first) && (IsCommand(second) || second.Equals("START", StringComparison.OrdinalIgnoreCase)
                        || second.Equals("END", StringComparison.OrdinalIgnoreCase) || second.Equals("CSECT", StringComparison.OrdinalIgnoreCase)))
                    return new CodeLine(first.ToUpperInvariant(), second.ToUpperInvariant(), null, null);
                if (IsCommand(first) || IsDirective(first))
                    return new CodeLine(null, first.ToUpperInvariant(), second, null);
                break;
            case 3:
                if (IsLabel(first) && (IsCommand(second) || IsDirective(second)))
                    return new CodeLine(first.ToUpperInvariant(), second.ToUpperInvariant(), third, null);
                if (IsCommand(first) || IsExternalDirective(first))
                    return new CodeLine(null, first.ToUpperInvariant(), second, third);
                break;
            case 4:
                if (IsLabel(first) && (IsCommand(second) || IsExternalDirective(second)))
                    return new CodeLine(first.ToUpperInvariant(), second.ToUpperInvariant(), third, fourth);
                break;
        }

        throw MalformedLineError(words);
    }

    private AssemblerException MalformedLineError(List<string> words)
    {
        string text = string.Join(" ", words);
        string first = words[0];
        string? second = words.Count > 1 ? words[1] : null;

        if (words.Count > 4)
            return Error("Слишком много слов в строке: ожидается [метка] команда [операнд1] [операнд2]", text);

        if (second != null && (!IsCommandOrDirective(first) || IsCommandOrDirective(second)))
        {
            string? reason = LabelProblem(first);
            if (reason != null)
                return Error(reason, text);
        }

        if (IsCommandOrDirective(first))
            return Error("Неверное количество операндов для " + first.ToUpperInvariant(), text);

        if (second != null && IsCommandOrDirective(second))
        {
            if (IsLabel(first))
                return Error("Неверное количество операндов для " + second.ToUpperInvariant(), text);
            return Error("Некорректная метка \"" + first + "\": метка должна начинаться с латинской буквы"
                    + " и состоять из латинских букв, цифр и _", text);
        }

        if (second != null && IsLabel(first))
        {
            string? command = words.Skip(2).FirstOrDefault(IsCommandOrDirective);
            if (command != null)
                return Error("Лишнее слово \"" + second + "\" между меткой и командой " + command.ToUpperInvariant(), text);
            if (!LooksLikeOperand(second))
                return UnknownCommandError(second, text);
        }

        return UnknownCommandError(first, text);
    }

    private AssemblerException UnknownCommandError(string word, string text)
    {
        if (LabelPattern.IsMatch(word))
            return Error("Неизвестная команда: \"" + word + "\"", text);

        string message = "Неизвестная команда: \"" + word + "\" — имя команды должно начинаться с латинской буквы"
                + " и состоять из латинских букв и цифр";

        string upper = word.ToUpperInvariant();
        string? known = commands.Select(c => c.Name).Concat(Directives)
                .Select(name => name.ToUpperInvariant())
                .Where(name => upper.Length > name.Length && upper.EndsWith(name, StringComparison.Ordinal))
                .OrderByDescending(name => name.Length).FirstOrDefault();
        if (known != null)
            message += ". Лишние символы \"" + word[..(word.Length - known.Length)] + "\" перед " + known;

        return Error(message, text);
    }

    private bool IsCommandOrDirective(string word)
    {
        return IsCommand(word) || IsDirective(word);
    }

    private static bool LooksLikeOperand(string word)
    {
        return LabelPattern.IsMatch(word)
                || Numbers.ParseDecimal(word) != null
                || Operands.IsCharacterString(word)
                || Operands.IsHexString(word)
                || Operands.IsRelative(word);
    }

    private string? LabelProblem(string word)
    {
        if (!LabelPattern.IsMatch(word))
            return null;
        if (word.Length > MaxLabelLength)
            return "Длина метки не должна превышать " + MaxLabelLength + " символов: \"" + word + "\"";
        if (Operands.IsRegister(word))
            return "Имя метки не должно совпадать с именем регистра: \"" + word + "\"";
        if (IsCommand(word))
            return "Имя метки не должно совпадать с именем команды: \"" + word + "\"";
        if (IsDirective(word))
            return "Имя метки не должно совпадать с именем директивы: \"" + word + "\"";
        return null;
    }

    private string SymbolKey(string name)
    {
        return currentSection + ":" + name.ToUpperInvariant();
    }

    private Symbol? FindSymbol(string name)
    {
        return symbolTable.GetValueOrDefault(SymbolKey(name));
    }

    private Command? FindCommand(string name)
    {
        return commands.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    private bool IsCommand(string word)
    {
        return FindCommand(word) != null;
    }

    private static bool IsDirective(string word)
    {
        return Directives.Contains(word.ToUpperInvariant());
    }

    private bool IsLabel(string word)
    {
        return word.Length <= MaxLabelLength
                && LabelPattern.IsMatch(word)
                && !Operands.IsRegister(word)
                && !IsCommand(word)
                && !IsDirective(word);
    }

    private bool LooksLikeLabel(string word)
    {
        return LabelPattern.IsMatch(word);
    }

    private static void RequireOneOperand(CodeLine line, string text)
    {
        if (line.FirstOperand == null)
            throw Error("Ожидается один операнд, но было получено ноль", text);
        if (line.SecondOperand != null)
            throw Error("Ожидается один операнд, но найдено два", text);
    }

    private static int ParseDecimal(string? operand, int min, int max, string text)
    {
        int? value = Numbers.ParseDecimal(operand);
        if (value == null)
            throw Error("Невозможно преобразовать первый операнд в число", text);
        if (value < min || value > max)
            throw Error("Значение первого операнда выходит за границы допустимого диапазона (" + min + "-" + max + ")", text);
        return value.Value;
    }

    private static void RequireUnique<T>(List<Command> commands, Func<Command, T> key, string message)
    {
        HashSet<T> seen = new();
        foreach (Command command in commands)
            if (!seen.Add(key(command)))
                throw new AssemblerException(message);
    }

    private static AssemblerException Error(string message, string text)
    {
        return new AssemblerException(message + ": " + text);
    }
}
