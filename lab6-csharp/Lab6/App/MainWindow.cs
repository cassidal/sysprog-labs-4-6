using Sysprog.Shared;
using Sysprog.Shared.Dto;
using Sysprog.Shared.Exceptions;
using Sysprog.Shared.Helpers;

namespace Sysprog.App;

public sealed class MainWindow : Form
{
    private static readonly Font Mono = new(FontFamily.GenericMonospace, 10f, FontStyle.Regular);

    private readonly Assembler _assembler = new();
    private readonly ComboBox _mode = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DataGridView _relocations = CreateGrid(["Адрес команды", "Внешняя ссылка", "Секция"], false);
    private readonly DataGridView _source = CreateGrid(["Метка", "Команда", "Операнд 1", "Операнд 2"], true);
    private readonly DataGridView _commands = CreateGrid(["Имя", "Код", "Длина"], true);
    private readonly TextBox _progress = CreateField(false);
    private readonly DataGridView _objectCode = CreateGrid(["Запись", "Имя / адрес", "Адрес / длина", "Длина / код"], false);
    private readonly DataGridView _symbols = CreateGrid(["Имя", "Адрес", "ВИ", "Секция", "Ожидающие команды"], false);
    private readonly TextBox _errors = new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        WordWrap = true,
        ScrollBars = ScrollBars.Vertical,
        Font = Mono,
        BackColor = SystemColors.Window,
    };
    private readonly Button _run = new() { Text = "Полный проход", AutoSize = true };
    private readonly Button _step = new() { Text = "Шаг", AutoSize = true };
    private readonly Button _reset = new() { Text = "Сброс", AutoSize = true };
    private readonly ComboBox _samples = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly DataGridView _sections = CreateGrid(["Имя", "Длина", "Точка входа"], false);
    private readonly DataGridView _exports = CreateGrid(["Имя", "Адрес", "Секция"], false);
    private readonly DataGridView _imports = CreateGrid(["Имя", "Секция"], false);
    private readonly Button _save = new() { Text = "Сохранить…", AutoSize = true, Enabled = false };
    private bool _updatingInputs;
    private bool _needsReset;
    private List<int> _sourceRowIndices = new();

    private sealed record ModeOption(AddressingMode Value)
    {
        public override string ToString() => Value.Title();
    }

    public MainWindow()
    {
        Text = "Однопросмотровый ассемблер в полном перемещаемом формате (ЛР 6)";
        AutoScaleMode = AutoScaleMode.Dpi;
        Size = new Size(1400, 850);
        MinimumSize = new Size(1000, 650);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;

        foreach (var command in _assembler.Commands.Select(CommandDto.From))
            _commands.Rows.Add(command.Name, command.Code, command.Length);
        LoadSample(Samples.DefaultSample);
        _symbols.Columns[4].FillWeight = 180;
        _objectCode.Columns[0].FillWeight = 55;
        _objectCode.Columns[3].FillWeight = 180;
        _samples.Items.AddRange(Samples.All.Keys.Cast<object>().ToArray());
        _samples.SelectedIndex = 0;
        _samples.DropDownWidth = 500;
        // Items are available during construction, before WinForms creates a binding context.
        _mode.Items.AddRange(Enum.GetValues<AddressingMode>().Select(mode => new ModeOption(mode)).ToArray());
        _mode.SelectedIndex = 0;

        var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
        columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        columns.Controls.Add(BuildSourcePanel(), 0, 0);
        columns.Controls.Add(BuildTablesPanel(), 1, 0);
        columns.Controls.Add(BuildResultPanel(), 2, 0);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(8),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(columns, 0, 0);
        root.Controls.Add(BuildButtonsPanel(), 0, 1);
        Controls.Add(root);

        _save.Click += (_, _) => SaveModule();
        _run.Click += (_, _) => Execute(toEnd: true);
        _step.Click += (_, _) => Execute(toEnd: false);
        _reset.Click += (_, _) => { CommitEdits(); ResetAssembler(); };
        _samples.SelectedIndexChanged += (_, _) =>
        {
            if (_samples.SelectedItem is string key && Samples.All.TryGetValue(key, out var sample))
            {
                CommitEdits();
                LoadSample(sample);
                ResetAssembler();
            }
        };
        foreach (var grid in new[] { _source, _commands })
        {
            grid.CellValueChanged += (_, _) => InvalidateInputs();
            grid.CurrentCellDirtyStateChanged += (_, _) =>
            {
                if (grid.IsCurrentCellDirty) InvalidateInputs();
            };
            grid.RowsAdded += (_, _) => InvalidateInputs();
            grid.RowsRemoved += (_, _) => InvalidateInputs();
        }
        _mode.SelectedIndexChanged += (_, _) => InvalidateInputs();
        ResetAssembler();
    }

    private Control BuildSourcePanel() => WithHeader(
        Titled("Режим адресации (START без операнда или 0)", _mode),
        Stack(
            (Titled("Исходный текст (подсвечена следующая строка)", WithRowActions(_source)), 3),
            (Titled("Таблица кодов операций (имя, код, длина — 16-ричные)", WithRowActions(_commands)), 2)));

    private Control BuildTablesPanel() => Stack(
        (Titled("Секции", _sections), 1),
        (Titled("Таблица символических имён", _symbols), 3),
        (Titled("Внешние имена", _exports), 2),
        (Titled("Внешние ссылки", _imports), 2));

    private Control BuildResultPanel() => WithHeader(
        Titled("Ход ассемблирования", _progress),
        Stack(
            (Titled("Таблица настройки", _relocations), 2),
            (Titled("Двоичный код (" + Assembler.UnresolvedOperand + " — адрес метки ещё не известен)", _objectCode), 4),
            (Titled("Ошибки", _errors), 1)));

    private Control BuildButtonsPanel()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 1 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        buttons.Controls.AddRange([_run, _step, _reset, _save]);
        panel.Controls.Add(buttons, 0, 0);
        panel.Controls.Add(new Label
        {
            Text = "Выбор примера:",
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8),
        }, 1, 0);
        panel.Controls.Add(_samples, 2, 0);
        return panel;
    }

    private void LoadSample(string sample)
    {
        _updatingInputs = true;
        try
        {
            _source.Rows.Clear();
            foreach (var cells in TableInput.LayoutSample(sample, new Assembler().Commands.Select(c => c.Name)))
                _source.Rows.Add(cells.Cast<object>().ToArray());
        }
        finally
        {
            _updatingInputs = false;
        }
    }

    private static List<List<string>> ReadRows(DataGridView grid) => grid.Rows.Cast<DataGridViewRow>()
        .Where(row => !row.IsNewRow)
        .Select(row => row.Cells.Cast<DataGridViewCell>().Select(cell => cell.Value?.ToString() ?? "").ToList()).ToList();

    private void CommitEdits()
    {
        foreach (var grid in new[] { _source, _commands })
            if (grid.IsCurrentCellInEditMode) grid.EndEdit();
    }

    private void InvalidateInputs()
    {
        if (_updatingInputs) return;
        _needsReset = true;
        _relocations.Rows.Clear();
        _objectCode.Rows.Clear();
        _symbols.Rows.Clear();
        _errors.Clear();
        _sections.Rows.Clear();
        _exports.Rows.Clear();
        _imports.Rows.Clear();
        _save.Enabled = false;
        HighlightLine(-1);
        _progress.Text = "Данные изменены. Нажмите «Шаг» или «Полный проход», чтобы начать заново";
        SetRunning(true);
    }

    private bool ResetAssembler()
    {
        _relocations.Rows.Clear();
        _objectCode.Rows.Clear();
        _symbols.Rows.Clear();
        _errors.Clear();
        _sections.Rows.Clear();
        _exports.Rows.Clear();
        _imports.Rows.Clear();
        _save.Enabled = false;
        _sourceRowIndices.Clear();
        try
        {
            _assembler.SetCommands(TableInput.ReadCommands(ReadRows(_commands)));
            _sourceRowIndices = _assembler.ResetFromTable(ReadRows(_source)).ToList();
            _assembler.SetAddressingMode(((ModeOption)_mode.SelectedItem!).Value);
        }
        catch (AssemblerException ex)
        {
            ShowError(ex);
            _progress.Text = "Ассемблер не готов к работе: исправьте исходный текст, ТКО";
            HighlightLine(-1);
            _needsReset = true;
            return false;
        }
        _needsReset = false;
        SetRunning(true);
        ShowProgress();
        return true;
    }

    private void Execute(bool toEnd)
    {
        CommitEdits();
        if (_needsReset && !ResetAssembler()) return;
        try
        {
            if (toEnd) _assembler.Run();
            else _assembler.Step();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
        _relocations.Rows.Clear();
        _objectCode.Rows.Clear();
        foreach (var record in _assembler.GetObjectCode())
            _objectCode.Rows.Add(record.Split(' ').Cast<object>().ToArray());
        _symbols.Rows.Clear();
        foreach (var symbol in _assembler.GetSymbolTable())
            _symbols.Rows.Add(symbol.Name,
                symbol.Address is int address ? Numbers.Hex(address, 6) : "------",
                symbol.External ? "1" : "0", symbol.Section,
                string.Join(" ", symbol.PendingReferences.Select(a => Numbers.Hex(a, 6))));
        foreach (var entry in _assembler.GetRelocationTable())
            _relocations.Rows.Add(Numbers.Hex(entry.Address, 6), entry.ExternalReference ?? "—", entry.Section);
        _sections.Rows.Clear();
        foreach (var section in _assembler.GetSections())
            _sections.Rows.Add(section.Name, Numbers.Hex(section.Length, 6), Numbers.Hex(section.EntryAddress, 6));
        _exports.Rows.Clear();
        foreach (var symbol in _assembler.GetExternalNames())
            _exports.Rows.Add(symbol.Name, symbol.Address is int address ? Numbers.Hex(address, 6) : "------", symbol.Section);
        _imports.Rows.Clear();
        for (var i = 0; i < _assembler.GetExternalReferences().Count; i++)
            _imports.Rows.Add(_assembler.GetExternalReferences()[i], _assembler.GetExternalReferenceSections()[i]);
        _save.Enabled = _assembler.IsFinished && _errors.TextLength == 0;
        if (_assembler.IsFinished) SetRunning(false);
        ShowProgress();
    }

    private void SaveModule()
    {
        CommitEdits();
        if (_needsReset || !_assembler.IsFinished || _errors.TextLength > 0) return;
        using var dialog = new SaveFileDialog
        {
            Title = "Сохранение объектных модулей секций",
            Filter = "Текстовый файл (*.txt)|*.txt|Все файлы (*.*)|*.*",
            DefaultExt = "txt",
            AddExtension = true,
            OverwritePrompt = true,
            FileName = _assembler.GetSections()[0].Name + ".txt",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { ObjectModuleFile.Save(dialog.FileName, _assembler.GetObjectCode()); }
        catch (AssemblerException ex) { MessageBox.Show(this, ex.Message, "Ошибка сохранения", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void ShowError(Exception ex)
    {
        _errors.Text = ex is AssemblerException ? "Ошибка: " + ex.Message : "Непредвиденная ошибка: " + ex;
        SetRunning(false);
    }

    private void SetRunning(bool running) => _run.Enabled = _step.Enabled = running;

    private void ShowProgress()
    {
        var done = _assembler.NextLine;
        var total = _assembler.LineCount;
        _progress.Text = _errors.TextLength > 0
            ? "Остановлено с ошибкой на строке " + Math.Min(done + 1, total) + " из " + total
                + ". Исправьте исходный текст или ТКО — ассемблер сбросится сам"
            : _assembler.IsFinished
                ? "Готово: обработаны все строки (" + total + "), двоичный код сформирован"
                : "Обработано строк: " + done + " из " + total;
        HighlightLine(_assembler.IsFinished ? -1 : done);
    }

    private void HighlightLine(int sourceLine)
    {
        var rowIndex = sourceLine >= 0 && sourceLine < _sourceRowIndices.Count
            ? _sourceRowIndices[sourceLine] : -1;
        foreach (DataGridViewRow row in _source.Rows)
        {
            var current = row.Index == rowIndex;
            row.DefaultCellStyle.BackColor = current ? Color.FromArgb(255, 236, 140) : SystemColors.Window;
            row.DefaultCellStyle.SelectionBackColor = current ? Color.FromArgb(255, 221, 90) : SystemColors.Highlight;
            row.DefaultCellStyle.SelectionForeColor = current ? SystemColors.WindowText : SystemColors.HighlightText;
        }
    }

    private static Control WithRowActions(DataGridView grid)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        grid.Dock = DockStyle.Fill;
        panel.Controls.Add(grid, 0, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0),
        };

        var addBtn = new Button { Text = "Добавить строку", AutoSize = true };
        var removeBtn = new Button { Text = "Удалить строку", AutoSize = true };

        int DataRowCount() => grid.AllowUserToAddRows ? Math.Max(0, grid.Rows.Count - 1) : grid.Rows.Count;

        addBtn.Click += (_, _) =>
        {
            if (grid.IsCurrentCellInEditMode) grid.EndEdit();
            var current = grid.CurrentCell?.RowIndex ?? -1;
            var dataRows = DataRowCount();
            var insertAt = current >= 0 && current < dataRows ? current + 1 : dataRows;
            grid.Rows.Insert(insertAt, 1);
            grid.ClearSelection();
            grid.CurrentCell = grid.Rows[insertAt].Cells[0];
            grid.Rows[insertAt].Selected = true;
            grid.BeginEdit(true);
        };

        removeBtn.Click += (_, _) =>
        {
            if (grid.IsCurrentCellInEditMode) grid.EndEdit();
            var current = grid.CurrentCell?.RowIndex ?? -1;
            var dataRows = DataRowCount();
            // The built-in new-row placeholder is not an existing source line.
            if (current >= 0 && grid.Rows[current].IsNewRow) return;
            int target;
            if (current >= 0 && current < dataRows) target = current;
            else if (dataRows > 0) target = dataRows - 1;
            else return;
            grid.Rows.RemoveAt(target);
            var remaining = DataRowCount();
            if (remaining > 0)
            {
                var next = Math.Min(target, remaining - 1);
                grid.CurrentCell = grid.Rows[next].Cells[0];
                grid.Rows[next].Selected = true;
            }
        };

        actions.Controls.Add(addBtn);
        actions.Controls.Add(new Label { Width = 6 });
        actions.Controls.Add(removeBtn);

        panel.Controls.Add(actions, 0, 1);
        return panel;
    }

    private static DataGridView CreateGrid(string[] columns, bool editable)
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            Font = Mono,
            BackgroundColor = SystemColors.Window,
            BorderStyle = BorderStyle.Fixed3D,
            CellBorderStyle = DataGridViewCellBorderStyle.Single,
            GridColor = Color.FromArgb(0x9E, 0x9E, 0x9E),
            RowHeadersVisible = false,
            AllowUserToResizeRows = false,
            AllowUserToAddRows = editable,
            AllowUserToDeleteRows = editable,
            ReadOnly = !editable,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ScrollBars = ScrollBars.Both,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            EnableHeadersVisualStyles = false,
        };
        grid.ColumnHeadersDefaultCellStyle.Font = new Font(Mono, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.BackColor = SystemColors.Control;
        grid.DefaultCellStyle.Font = Mono;

        foreach (var name in columns)
        {
            var col = new DataGridViewTextBoxColumn
            {
                HeaderText = name,
                Name = name,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                MinimumWidth = 60,
            };
            grid.Columns.Add(col);
        }
        return grid;
    }

    private static TextBox CreateField(bool editable) => new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = !editable,
        Font = Mono,
        BackColor = SystemColors.Window,
    };

    private static Control Titled(string title, Control content)
    {
        var group = new GroupBox { Text = title, Dock = DockStyle.Fill, Padding = new Padding(8) };
        group.Controls.Add(content);
        return group;
    }

    private static Control WithHeader(Control header, Control content)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.Controls.Add(header, 0, 0);
        panel.Controls.Add(content, 0, 1);
        return panel;
    }

    private static Control Stack(params (Control Control, int Weight)[] parts)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = parts.Length };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var total = parts.Sum(part => part.Weight);
        for (var i = 0; i < parts.Length; i++)
        {
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f * parts[i].Weight / total));
            panel.Controls.Add(parts[i].Control, 0, i);
        }
        return panel;
    }
}
