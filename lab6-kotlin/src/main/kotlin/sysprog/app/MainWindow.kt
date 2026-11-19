package sysprog.app

import java.awt.*
import java.nio.file.Path
import javax.swing.*
import javax.swing.table.DefaultTableModel
import javax.swing.table.DefaultTableCellRenderer
import javax.swing.event.DocumentEvent
import javax.swing.event.DocumentListener
import sysprog.shared.*
import sysprog.shared.dto.CommandDto
import sysprog.shared.exceptions.AssemblerException
import sysprog.shared.helpers.*

class MainWindow : JFrame("Однопросмотровый ассемблер в полном перемещаемом формате (ЛР 6)") {
    private val assembler = Assembler()
    private val source = grid(arrayOf("Метка", "Команда", "Операнд 1", "Операнд 2"), true)
    private val commands = grid(arrayOf("Имя", "Код", "Длина"), true)
    private val objectCode = grid(arrayOf("Запись", "Имя / адрес", "Адрес / длина", "Длина / код"), false)
    private val symbols = grid(arrayOf("Имя", "Адрес", "ВИ", "Секция", "Ожидающие команды"), false)
    private val errors = JTextArea().apply { isEditable = false; lineWrap = true; wrapStyleWord = true; font = mono }
    private val progress = JTextField().apply { isEditable = false; font = mono }
    private val mode = JComboBox(AddressingMode.values())
    private val relocations = grid(arrayOf("Адрес команды", "Внешняя ссылка", "Секция"), false)
    private val sections = grid(arrayOf("Имя", "Длина", "Точка входа"), false)
    private val exports = grid(arrayOf("Имя", "Адрес", "Секция"), false)
    private val imports = grid(arrayOf("Имя", "Секция"), false)
    private val save = JButton("Сохранить…").apply { isEnabled = false }

    private val run = JButton("Полный проход")
    private val step = JButton("Шаг")
    private val reset = JButton("Сброс")
    private val samples = JComboBox(Samples.ALL.keys.toTypedArray())
    private var updatingInputs = false
    private var needsReset = false
    private var sourceRows = emptyList<Int>()
    private var highlightedRow = -1

    init {
        defaultCloseOperation = EXIT_ON_CLOSE
        minimumSize = Dimension(1100, 700)
        size = Dimension(1450, 900)
        setLocationRelativeTo(null)
        extendedState = MAXIMIZED_BOTH
        for (command in assembler.getCommands().map { CommandDto.from(it) })
            model(commands).addRow(arrayOf(command.name, command.code, command.length))
        loadSample(Samples.DEFAULT_SAMPLE)
        symbols.columnModel.getColumn(2).apply { minWidth = 30; preferredWidth = 35; maxWidth = 40 }
        symbols.columnModel.getColumn(4).preferredWidth = 160
        source.setDefaultRenderer(Any::class.java, object : DefaultTableCellRenderer() {
            override fun getTableCellRendererComponent(table: JTable, value: Any?, selected: Boolean, focus: Boolean, row: Int, column: Int): Component {
                val component = super.getTableCellRendererComponent(table, value, selected, focus, row, column)
                toolTipText = value?.toString()
                if (row == highlightedRow) {
                    component.background = if (selected) Color(255, 221, 90) else Color(255, 236, 140)
                    component.foreground = Color.BLACK
                } else {
                    component.background = if (selected) table.selectionBackground else table.background
                    component.foreground = if (selected) table.selectionForeground else table.foreground
                }
                return component
            }
        })
        val columns = JPanel(GridLayout(1, 3, 8, 0))
        columns.add(withHeader(titled("Режим адресации (START без операнда или 0)", mode), stack(
            titled("Исходный текст (подсвечена следующая строка)", withRowActions(source)) to 3,
            titled("Таблица кодов операций (код и длина — 16-ричные)", withRowActions(commands)) to 2)))
        columns.add(stack(titled("Секции", JScrollPane(sections)) to 1,
            titled("Таблица символических имён", JScrollPane(symbols)) to 3,
            titled("Внешние имена", JScrollPane(exports)) to 2,
            titled("Внешние ссылки", JScrollPane(imports)) to 2))
        columns.add(withHeader(titled("Ход ассемблирования", progress), stack(
            titled("Таблица настройки", JScrollPane(relocations)) to 2,
            titled("Объектный код (FFFFFF — неизвестный адрес)", JScrollPane(objectCode)) to 5,

            titled("Ошибки", JScrollPane(errors)) to 1)))
        val buttons = JPanel().apply {
            layout = BoxLayout(this, BoxLayout.X_AXIS)
            add(run); add(Box.createHorizontalStrut(8)); add(step); add(Box.createHorizontalStrut(8)); add(reset)
            add(Box.createHorizontalStrut(8)); add(save); save.addActionListener { saveModule() }
            add(Box.createHorizontalGlue()); add(JLabel("Выбор примера: "))
            samples.maximumSize = Dimension(600, samples.preferredSize.height)
            add(samples)
        }
        contentPane = JPanel(BorderLayout(0, 8)).apply {
            border = BorderFactory.createEmptyBorder(8, 8, 8, 8)
            add(columns, BorderLayout.CENTER); add(buttons, BorderLayout.SOUTH)
        }
        run.addActionListener { execute(true) }
        step.addActionListener { execute(false) }
        reset.addActionListener { if (commitEdits()) resetAssembler() }
        samples.addActionListener {
            if (commitEdits()) {
                Samples.ALL[samples.selectedItem]?.let { loadSample(it) }
                resetAssembler()
            }
        }
        for (table in listOf(source, commands)) {
            model(table).addTableModelListener { invalidateInputs() }
            table.addPropertyChangeListener("tableCellEditor") { if (table.isEditing) invalidateInputs() }
        }
        mode.addActionListener { invalidateInputs() }
        resetAssembler()
    }

    private fun loadSample(sample: String) {
        updatingInputs = true
        try {
            model(source).rowCount = 0
            for (cells in TableInput.layoutSample(sample, Assembler().getCommands().map { it.name }))
                model(source).addRow(cells)
        } finally { updatingInputs = false }
    }
    private fun commitEdits(): Boolean = listOf(source, commands).all { !it.isEditing || it.cellEditor.stopCellEditing() }
    private fun readRows(table: JTable): List<List<String>> = (0 until table.rowCount).map { row ->
        (0 until table.columnCount).map { column -> table.getValueAt(row, column)?.toString() ?: "" }
    }
    private fun clearResults() {
        model(objectCode).rowCount = 0
        model(symbols).rowCount = 0
        model(relocations).rowCount = 0
        model(sections).rowCount = 0; model(exports).rowCount = 0; model(imports).rowCount = 0; save.isEnabled = false
        errors.text = ""
    }
    private fun invalidateInputs() {
        if (updatingInputs) return
        needsReset = true
        clearResults()
        highlight(-1)
        progress.text = "Данные изменены. Нажмите «Шаг» или «Полный проход», чтобы начать заново"
        setRunning(true)
    }
    private fun resetAssembler(): Boolean {
        clearResults()
        sourceRows = emptyList()
        try {
            assembler.setCommands(TableInput.readCommands(readRows(commands)))
            sourceRows = assembler.resetFromTable(readRows(source))
            assembler.setAddressingMode(mode.selectedItem as AddressingMode)
        } catch (ex: AssemblerException) {
            showError(ex)
            progress.text = "Ассемблер не готов к работе: исправьте исходный текст или настройки"
            highlight(-1)
            needsReset = true
            return false
        }
        needsReset = false
        setRunning(true)
        showProgress()
        return true
    }
    private fun execute(toEnd: Boolean) {
        if (!commitEdits()) return
        if (needsReset && !resetAssembler()) return
        try { if (toEnd) assembler.run() else assembler.step() }
        catch (ex: RuntimeException) { showError(ex) }
        model(objectCode).rowCount = 0
        assembler.getObjectCode().forEach { model(objectCode).addRow(it.split(' ').toTypedArray()) }
        model(symbols).rowCount = 0
        assembler.getSymbolTable().forEach { symbol ->
            model(symbols).addRow(arrayOf(symbol.name, symbol.address?.let { Numbers.hex(it, 6) } ?: "------",
                if (symbol.external) "1" else "0", symbol.section, symbol.pendingReferences.joinToString(" ") { Numbers.hex(it, 6) }))
        }
        model(relocations).rowCount = 0
        assembler.getRelocationTable().forEach { model(relocations).addRow(arrayOf(Numbers.hex(it.address, 6), it.externalReference ?: "—", it.section)) }
        model(sections).rowCount = 0
        assembler.getSections().forEach { model(sections).addRow(arrayOf(it.name, Numbers.hex(it.length, 6), Numbers.hex(it.entryAddress, 6))) }
        model(exports).rowCount = 0
        assembler.getExternalNames().forEach { model(exports).addRow(arrayOf(it.name, it.address?.let { address -> Numbers.hex(address, 6) } ?: "------", it.section)) }
        model(imports).rowCount = 0
        assembler.getExternalReferences().forEachIndexed { index, name -> model(imports).addRow(arrayOf(name, assembler.getExternalReferenceSections()[index])) }
        save.isEnabled = assembler.isFinished() && errors.text.isEmpty()

        if (assembler.isFinished()) setRunning(false)
        showProgress()
    }
    private fun showError(ex: RuntimeException) {
        errors.text = if (ex is AssemblerException) "Ошибка: ${ex.message}" else "Непредвиденная ошибка: $ex"
        setRunning(false)
    }
    private fun setRunning(enabled: Boolean) { run.isEnabled = enabled; step.isEnabled = enabled }
    private fun showProgress() {
        val done = assembler.getNextLine(); val total = assembler.getLineCount()
        progress.text = when {
            errors.text.isNotEmpty() -> "Остановлено с ошибкой на строке ${minOf(done + 1, total)} из $total"
            assembler.isFinished() -> "Готово: обработаны все строки ($total), объектный код сформирован"
            else -> "Обработано строк: $done из $total"
        }
        highlight(if (assembler.isFinished()) -1 else done)
    }
    private fun highlight(line: Int) { highlightedRow = sourceRows.getOrNull(line) ?: -1; source.repaint() }
    private fun saveModule() {
        if (!commitEdits() || needsReset || !assembler.isFinished() || errors.text.isNotEmpty()) return
        val chooser = JFileChooser().apply {
            dialogTitle = "Сохранение объектных модулей секций"
            fileFilter = javax.swing.filechooser.FileNameExtensionFilter("Текстовый файл (*.txt)", "txt")
            selectedFile = Path.of(assembler.getSections().first().name + ".txt").toFile()
        }
        if (chooser.showSaveDialog(this) != JFileChooser.APPROVE_OPTION) return
        val path = ObjectModuleFile.withExtension(chooser.selectedFile.toPath())
        if (path.toFile().exists() && JOptionPane.showConfirmDialog(this, "Файл уже существует. Перезаписать?", "Сохранение", JOptionPane.YES_NO_OPTION) != JOptionPane.YES_OPTION) return
        try { ObjectModuleFile.save(path, assembler.getObjectCode()) }
        catch (ex: AssemblerException) { JOptionPane.showMessageDialog(this, ex.message, "Ошибка сохранения", JOptionPane.ERROR_MESSAGE) }
    }
    companion object {
        private val mono = Font(Font.MONOSPACED, Font.PLAIN, 14)
        private fun model(table: JTable) = table.model as DefaultTableModel
        private fun grid(columns: Array<String>, editable: Boolean): JTable = JTable(object : DefaultTableModel(columns, 0) {
            override fun isCellEditable(row: Int, column: Int) = editable
        }).apply {
            font = mono; rowHeight = 24; fillsViewportHeight = true
            gridColor = Color(158, 158, 158); showHorizontalLines = true; showVerticalLines = true
            setDefaultRenderer(Any::class.java, object : DefaultTableCellRenderer() {
                override fun getTableCellRendererComponent(table: JTable, value: Any?, selected: Boolean, focus: Boolean, row: Int, column: Int): Component {
                    val component = super.getTableCellRendererComponent(table, value, selected, focus, row, column)
                    toolTipText = value?.toString()
                    return component
                }
            })
            cellSelectionEnabled = true; setSelectionMode(ListSelectionModel.SINGLE_SELECTION)
            tableHeader.font = mono.deriveFont(Font.BOLD)
            tableHeader.reorderingAllowed = false
            putClientProperty("terminateEditOnFocusLost", true)
            columnModel.columns.asSequence().forEach { it.minWidth = 55 }
        }
        private fun withRowActions(table: JTable): JPanel {
            val add = JButton("Добавить строку")
            val remove = JButton("Удалить строку")
            add.addActionListener {
                if (table.isEditing && !table.cellEditor.stopCellEditing()) return@addActionListener
                val at = if (table.selectedRow < 0) table.rowCount else table.selectedRow + 1
                model(table).insertRow(at, Array(table.columnCount) { "" })
                table.changeSelection(at, 0, false, false)
                table.editCellAt(at, 0); table.editorComponent?.requestFocusInWindow()
            }
            remove.addActionListener {
                if (table.isEditing && !table.cellEditor.stopCellEditing()) return@addActionListener
                val at = if (table.selectedRow < 0) table.rowCount - 1 else table.selectedRow
                if (at >= 0) model(table).removeRow(at)
            }
            return JPanel(BorderLayout()).apply {
                add(JScrollPane(table), BorderLayout.CENTER)
                add(JPanel(FlowLayout(FlowLayout.LEFT, 4, 4)).apply { add(add); add(remove) }, BorderLayout.SOUTH)
            }
        }
        private fun titled(title: String, content: JComponent) = JPanel(BorderLayout()).apply {
            border = BorderFactory.createTitledBorder(title); add(content, BorderLayout.CENTER)
        }
        private fun withHeader(header: JComponent, content: JComponent) = JPanel(BorderLayout(0, 5)).apply {
            add(header, BorderLayout.NORTH); add(content, BorderLayout.CENTER)
        }
        private fun stack(vararg parts: Pair<JComponent, Int>) = JPanel(GridBagLayout()).apply {
            parts.forEachIndexed { index, (part, weight) ->
                add(part, GridBagConstraints().apply {
                    gridx = 0; gridy = index; weightx = 1.0; weighty = weight.toDouble()
                    fill = GridBagConstraints.BOTH; insets = Insets(0, 0, 5, 0)
                })
            }
        }
    }
}

fun main() {
    try { UIManager.setLookAndFeel(UIManager.getSystemLookAndFeelClassName()) } catch (_: Exception) { }
    SwingUtilities.invokeLater { MainWindow().isVisible = true }
}
