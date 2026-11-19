package sysprog.shared
import sysprog.shared.dto.CommandDto
import sysprog.shared.exceptions.AssemblerException
import sysprog.shared.helpers.*
import sysprog.shared.helpers.Numbers.hex
import sysprog.shared.structure.*

class Assembler {
    companion object {
        const val UNRESOLVED_OPERAND = "FFFFFF"
        private const val MAX_ADDRESS = 0xFFFFFF
        private const val MAX_WORD = 0xFFFFFF
        private const val MAX_BYTE = 0xFF
        private const val MAX_RECORD_LENGTH = 0xFF
        private const val WORD_SIZE = 3
        private const val ADDRESSING_VALUE = 0
        private const val ADDRESSING_LABEL = 1
        private const val ADDRESSING_DIRECT = 1
        private const val ADDRESSING_RELATIVE = 2
        private const val MAX_LABEL_LENGTH = 10
        private val LABEL = Regex("[A-Za-z][A-Za-z0-9_]*")
        private val DIRECTIVES = listOf("START", "END", "WORD", "BYTE", "RESB", "RESW", "CSECT", "EXTDEF", "EXTREF")
    }
    private var commands = listOf(
        Command("JMP", 0x01, 4), Command("LOADR1", 0x02, 4), Command("LOADR2", 0x03, 4),
        Command("ADD", 0x04, 2), Command("SAVER1", 0x05, 4), Command("INT", 0x06, 2),
        Command("SUB", 0x07, 2), Command("MUL", 0x08, 2), Command("CALL", 0x09, 4), Command("RET", 0x0A, 1))
    private val symbolTable = linkedMapOf<String, Symbol>()
    private val objectCode = mutableListOf<String>()
    private var tableLines: List<CodeLine>? = null
    private var source: List<List<String>> = emptyList()
    private var nextLine = 0
    private var started = false
    private var finished = false
    private var failed = false
    private var startAddress = 0
    private var entryAddress = 0
    private var locationCounter = 0
    private var addressingMode = AddressingMode.MIXED
    private val relocationTable = mutableListOf<RelocationEntry>()
    private var currentSection = ""
    private var bodyStarted = false
    private val sections = mutableListOf<Section>()
    private val completedCode = mutableListOf<String>()
    private val declaredExternalNames = mutableListOf<String>()
    private val declaredExternalReferences = mutableListOf<String>()
    private val exportedNames = mutableSetOf<String>()
    private val externalReferences = mutableListOf<String>()
    private val externalReferenceSections = mutableListOf<String>()
    private var sectionRelocationsFrom = 0
    private class Symbol(val name: String, val section: String) {
        var address: Int? = null
        val pendingReferences = mutableListOf<PendingReference>()
        var external = false
    }
    private data class PendingReference(val commandAddress: Int, val recordIndex: Int, val nextCommandAddress: Int, val addressing: Int, val sourceText: String)

    fun getRelocationTable(): List<RelocationEntry> {
        return relocationTable.toList()
    }

    fun getAddressingMode(): AddressingMode {
        return addressingMode
    }

    fun setAddressingMode(mode: AddressingMode) {
        if (started && !finished && !failed)
            throw AssemblerException("Перед сменой режима адресации выполните сброс")
        addressingMode = mode
    }

    fun getCommands(): List<Command> {
        return commands
    }

    fun getSymbolTable(): List<SymbolicName> = symbolTable.values.map { s ->
        SymbolicName(s.name, s.address, s.pendingReferences.map { it.commandAddress }, s.external, s.section)
    }



    fun getObjectCode(): List<String> {
        val result = completedCode.toMutableList()
        result.addAll(currentSectionRecords())
        return result.toList()
    }

    // Packaging already generated records does not traverse source or encode commands again.
    private fun currentSectionRecords(): List<String> {
        if (objectCode.isEmpty()) return emptyList()
        val records = mutableListOf<String>()
        records.add(objectCode.get(0))
        for (name in declaredExternalNames) {
            val symbol = findSymbol(name)!!
            records.add("D " + name + " " + (if (symbol.address == null) UNRESOLVED_OPERAND else hex(symbol.address!!, 6)))
        }
        for (name in declaredExternalReferences)
            records.add("R " + name)
        for (entry in relocationTable.subList(sectionRelocationsFrom, relocationTable.size))
            records.add("M " + hex(entry.address, 6)
                    + (if (entry.externalReference == null) "" else " " + entry.externalReference))
        records.addAll(objectCode.subList(1, objectCode.size))
        return records
    }

    fun getSections(): List<Section> { return sections.toList() }
    fun getCurrentSection(): String { return currentSection }
    fun getExternalNames(): List<SymbolicName> {
        return getSymbolTable().filter { it.external }
    }
    fun getExternalReferences(): List<String> { return externalReferences.toList() }
    fun getExternalReferenceSections(): List<String> { return externalReferenceSections.toList() }


    fun getEntryAddress(): Int {
        return entryAddress
    }

    fun isFinished(): Boolean {
        return finished
    }

    fun getNextLine(): Int {
        return nextLine
    }

    fun getLineCount(): Int {
        return source.size
    }

    fun setCommands(table: List<CommandDto>) {
        if (table.isEmpty())
            throw AssemblerException("Таблица кодов операций пуста")

        val newCommands = table.map { Command.fromDto(it) }

        requireUnique(newCommands, { c -> c.name.uppercase() }, "Все имена команд должны быть уникальными")
        if (newCommands.any { isDirective(it.name) || Operands.isRegister(it.name) })
            throw AssemblerException("Имена команд не должны совпадать с именами директив и регистров")
        requireUnique(newCommands, { c -> c.code }, "Все коды команд должны быть уникальными")

        commands = newCommands
    }

    fun resetFromTable(rows: List<List<String>>): List<Int> {
        val table = TableInput.readSource(rows)
        reset(table.lines)
        tableLines = table.fields
        return table.rowIndices
    }
    private fun parseTableLine(line: CodeLine, text: String): CodeLine {
        if (line.label != null && !isLabel(line.label))
            throw error(labelProblem(line.label) ?: "Некорректная метка: " + line.label, text)
        if (!isCommandOrDirective(line.command)) throw unknownCommandError(line.command, text)
        return line
    }

    fun reset(source: List<List<String>>) {
        this.source = source.map { it.toList() }
        tableLines = null
        symbolTable.clear()
        objectCode.clear()
        relocationTable.clear()
        nextLine = 0
        started = false
        finished = false
        failed = false
        currentSection = ""
        bodyStarted = false
        sections.clear()
        completedCode.clear()
        declaredExternalNames.clear()
        declaredExternalReferences.clear()
        exportedNames.clear()
        externalReferences.clear()
        externalReferenceSections.clear()
        sectionRelocationsFrom = 0
        startAddress = 0
        entryAddress = 0
        locationCounter = 0
    }

    fun step(): Boolean {
        if (failed)
            throw AssemblerException("Ассемблирование остановлено из-за ошибки: исправьте её и нажмите «Сброс»")
        if (finished)
            return true

        try {
            processNextLine()
        } catch (ex: AssemblerException) {
            failed = true
            throw ex
        }
        return finished
    }

    fun run(): List<String> {
        while (!step()) {
        }
        return getObjectCode()
    }

    private fun processNextLine() {
        if (source.isEmpty())
            throw AssemblerException("Исходный текст пуст: программа должна начинаться с директивы START")
        if (nextLine >= source.size)
            throw AssemblerException("Не найдена директива END (точка входа в программу).")

        val words = source[nextLine]
        val text = words.joinToString(" ")
        val line = tableLines?.let { parseTableLine(it[nextLine], text) } ?: parseSourceLine(words)

        if (!started && !line.command.equals("START"))
            throw error("Программа должна начинаться с директивы START", text)
        if (line.command.equals("END") && line.label != null)
            throw error("Перед директивой END не должно быть метки: она указывала бы за пределы программы", text)

        val declaration = isExternalDirective(line.command)
        val boundary = line.command.equals("START") || line.command.equals("CSECT") || line.command.equals("END")
        if (declaration && bodyStarted)
            throw error("Директива " + line.command + " должна стоять сразу после START или CSECT,"
                    + " до первой команды или директивы данных секции", text)
        val definesLabel = started && line.label != null && !declaration && !boundary
        val labelAddress = locationCounter
        if (definesLabel)
            validateSymbolDefinition(line.label!!, text)
        if (!declaration && !boundary)
            bodyStarted = true

        when (line.command) {
            "START" -> processStart(line, text)
            "END" -> processEnd(line, text)
            "CSECT" -> {
                validateSectionName(line.label, text)
                finishSection(line, text)
                startSection(line.label!!)
            }
            "EXTDEF", "EXTREF" -> processExternalDeclaration(line, text)
            "WORD" -> processWord(line, text)
            "BYTE" -> processByte(line, text)
            "RESB", "RESW" -> processReserve(line, text)
            else -> processCommand(line, text)
        }

        if (definesLabel)
            defineSymbol(line.label!!, labelAddress)
        nextLine++
    }

    private fun processStart(line: CodeLine, text: String) {
        if (started)
            throw error("START должен быть единственным, в начале исходного кода", text)
        if (line.secondOperand != null)
            throw error("Ожидается один операнд, но найдено два", text)
        if (line.label == null)
            throw error("Перед директивой START должна быть метка (имя программы)", text)

        startAddress = parseStartAddress(line.firstOperand, text)
        validateSectionName(line.label, text)
        startSection(line.label!!)
        started = true
    }

    private fun parseStartAddress(operand: String?, text: String): Int {
        if (operand != null && !(Numbers.parseHex(operand) == 0))
            throw error("Программа в перемещаемом формате ассемблируется с адреса 0:"
                    + " операнд START должен отсутствовать или быть равен 0", text)
        return 0
    }

    private fun validateSectionName(name: String?, text: String) {
        if (name == null)
            throw error("Перед директивой CSECT должна быть метка (имя секции)", text)
        if (name.equals(currentSection) || sections.any { it.name == name })
            throw error("Имя секции " + name + " уже используется", text)
    }

    private fun startSection(name: String) {
        currentSection = name
        locationCounter = 0
        entryAddress = 0
        bodyStarted = false
        declaredExternalNames.clear()
        declaredExternalReferences.clear()
        sectionRelocationsFrom = relocationTable.size
        objectCode.add("H " + name + " 000000")
    }

    private fun processEnd(line: CodeLine, text: String) {
        if (nextLine + 1 < source.size)
            throw error("Текст после директивы END", source[nextLine + 1].joinToString(" "))
        finishSection(line, text)
        finished = true
    }

    private fun finishSection(line: CodeLine, text: String) {
        if (line.secondOperand != null)
            throw error("Ожидается максимум один операнд (точка входа), но найдено два", text)
        if (locationCounter == 0)
            throw error("Секция " + currentSection + " не содержит ни одной команды или данных", text)
        entryAddress = resolveEntryAddress(line.firstOperand, text)
        if (!isInsideProgram(entryAddress))
            throw error("Адрес входа в секцию " + currentSection + " должен лежать в её пределах (000000-"
                    + hex(locationCounter - 1, 6) + ")", text)
        for (name in declaredExternalNames)
            if (findSymbol(name)!!.address == null)
                throw error("Внешнее имя " + name + ", объявленное в EXTDEF, не определено в программе"
                        + " (секция " + currentSection + ")", text)
        requireAllSymbolsDefined(text)
        objectCode.set(0, objectCode.get(0) + " " + hex(locationCounter, 6))
        objectCode.add("E " + hex(entryAddress, 6))
        sections.add(Section(currentSection, locationCounter, entryAddress))
        completedCode.addAll(currentSectionRecords())
        objectCode.clear()
    }

    private fun isExternalDirective(word: String): Boolean {
        return word.equals("EXTDEF", ignoreCase = true) || word.equals("EXTREF", ignoreCase = true)
    }

    private fun processExternalDeclaration(line: CodeLine, text: String) {
        if (line.label != null)
            throw error("Перед директивой " + line.command + " не должно быть метки", text)
        if (line.firstOperand == null)
            throw error("Директива " + line.command + " должна содержать одно или два имени", text)
        val names = listOfNotNull(line.firstOperand, line.secondOperand).map { it.uppercase() }
        val seen = mutableSetOf<String>()
        // Validate the whole declaration before changing the tables.
        for (name in names) {
            if (!LABEL.matches(name))
                throw error("Операнд директивы " + line.command + " должен быть именем", text)
            val problem = labelProblem(name)
            if (problem != null) throw error(problem, text)
            if (declaredExternalNames.contains(name))
                throw error("Имя " + name + " уже объявлено в EXTDEF", text)
            if (declaredExternalReferences.contains(name))
                throw error("Имя " + name + " уже объявлено в EXTREF", text)
            if (!seen.add(name))
                throw error("Имя " + name + " уже объявлено в " + line.command, text)
            if (line.command.equals("EXTDEF") && exportedNames.contains(name))
                throw error("Внешнее имя " + name + " уже экспортируется другой секцией", text)
        }
        for (name in names) {
            if (line.command.equals("EXTDEF")) {
                declaredExternalNames.add(name)
                exportedNames.add(name)
                var symbol = Symbol(name, currentSection)
                symbol.external = true
                symbolTable.put(symbolKey(name), symbol)
            } else {
                declaredExternalReferences.add(name)
                externalReferences.add(name)
                externalReferenceSections.add(currentSection)
            }
        }
    }

    private fun resolveEntryAddress(operand: String?, text: String): Int {
        if (operand == null)
            return startAddress

        if (declaredExternalReferences.contains(operand.uppercase()))
            throw error("Точкой входа не может быть внешняя ссылка " + operand.uppercase(), text)
        var symbol = if (isLabel(operand)) findSymbol(operand) else null
        if (symbol != null && symbol.address != null)
            return symbol.address!!
        if (symbol != null)
            throw error("Метка точки входа " + symbol.name + " не определена в программе", text)

        val address = Numbers.parseHex(operand)
        if (address != null)
            return address

        if (isLabel(operand))
            throw error("Метка точки входа не найдена в ТСИ", text)
        throw error("Невозможно преобразовать операнд END в метку или 16-ричный адрес входа в программу", text)
    }

    private fun requireAllSymbolsDefined(text: String) {
        val undefined = symbolTable.values.filter { it.section == currentSection && it.address == null }
            .joinToString("; ") { s -> s.name + " (ссылки из команд по адресам " + s.pendingReferences.joinToString(", ") { hex(it.commandAddress, 6) } + ")" }
        if (undefined.isNotEmpty()) throw error("К концу секции " + currentSection + " остались неопределёнными метки, на которые есть ссылки: " + undefined, text)
    }



    private fun isInsideProgram(address: Int): Boolean {
        return address >= startAddress && address < locationCounter
    }

    private fun processWord(line: CodeLine, text: String) {
        requireOneOperand(line, text)
        val value = parseDecimal(line.firstOperand!!, 0, MAX_WORD, text)

        emit(WORD_SIZE, hex(value, 6), text)
    }

    private fun processByte(line: CodeLine, text: String) {
        requireOneOperand(line, text)
        val operand = line.firstOperand!!

        if (Operands.isCharacterString(operand)) {
            val symbols = Operands.content(operand)
            emitString(symbols.length, Operands.toAsciiHex(symbols), text)
            return
        }

        if (Operands.isHexString(operand)) {
            val digits = Operands.content(operand).uppercase()
            emitString(digits.length / 2, digits, text)
            return
        }

        if (Numbers.parseDecimal(operand) == null)
            throw error("Невозможно преобразовать первый операнд в число, символьную или шестнадцатеричную строку", text)

        val value = parseDecimal(operand, 0, MAX_BYTE, text)
        emit(1, hex(value, 2), text)
    }

    private fun processReserve(line: CodeLine, text: String) {
        requireOneOperand(line, text)
        val words = line.command.equals("RESW")
        val count = parseDecimal(line.firstOperand!!, 1, if (words) MAX_RECORD_LENGTH / WORD_SIZE else MAX_RECORD_LENGTH, text)

        emit(if (words) count * WORD_SIZE else count, null, text)
    }

    private fun emitString(size: Int, code: String, text: String) {
        if (size > MAX_RECORD_LENGTH)
            throw error("Длина строки не должна превышать " + MAX_RECORD_LENGTH + " байт (сейчас " + size + ")", text)
        emit(size, code, text)
    }

    private fun processCommand(line: CodeLine, text: String) {
        val command = findCommand(line.command)
        if (command == null)
            throw error("Неизвестная команда", text)

        when (command.length) {
            1 -> processCommandWithoutOperands(command, line, text)
            2 -> processShortCommand(command, line, text)
            else -> processLongCommand(command, line, text)
        }
    }

    private fun processCommandWithoutOperands(command: Command, line: CodeLine, text: String) {
        if (line.firstOperand != null)
            throw error("Ожидается ноль операндов", text)

        emit(command.length, opcode(command, ADDRESSING_VALUE), text)
    }

    private fun processShortCommand(command: Command, line: CodeLine, text: String) {
        val first = line.firstOperand
        val second = line.secondOperand

        if (first == null)
            throw error("Ожидается минимум один операнд, но было получено ноль", text)

        if (second != null) {
            if (!Operands.isRegister(first) || !Operands.isRegister(second))
                throw error("Неверный формат команды. Ожидалось два регистра", text)

            emit(command.length, opcode(command, ADDRESSING_VALUE)
                    + hex(Operands.registerNumber(first.uppercase()), 1)
                    + hex(Operands.registerNumber(second!!.uppercase()), 1), text)
            return
        }

        val value = parseDecimal(first, 0, MAX_BYTE, text)
        emit(command.length, opcode(command, ADDRESSING_VALUE) + hex(value, 2), text)
    }

    private fun processLongCommand(command: Command, line: CodeLine, text: String) {
        requireOneOperand(line, text)
        val operand = line.firstOperand!!

        if (Operands.isRelative(operand)) {
            val target = Operands.relativeTarget(operand)
            if (!looksLikeLabel(target))
                throw error("В квадратных скобках относительной адресации ожидается метка", text)
            processLabelOperand(command, target, ADDRESSING_RELATIVE, text)
            return
        }

        if (looksLikeLabel(operand)) {
            processLabelOperand(command, operand, ADDRESSING_DIRECT, text)
            return
        }

        val value = Numbers.parseDecimal(operand)
        if (value == null || value > MAX_WORD)
            throw error("Недопустимое значение операнда", text)

        emit(command.length, opcode(command, ADDRESSING_VALUE) + hex(value, 6), text)
    }

    private fun processLabelOperand(command: Command, operand: String, addressing: Int, text: String) {
        if (declaredExternalReferences.contains(operand.uppercase())) {
            if (addressing == ADDRESSING_RELATIVE)
                throw error("Внешнюю ссылку " + operand.uppercase() + " нельзя адресовать относительно:"
                        + " её адрес станет известен только при загрузке", text)
            if (!addressingMode.isDirectAllowed())
                throw error("Внешняя ссылка " + operand.uppercase() + " адресуется только прямо,"
                        + " а прямая адресация запрещена в режиме «" + addressingMode + "»", text)
            val address = locationCounter
            emit(command.length, opcode(command, ADDRESSING_DIRECT) + "000000", text)
            relocationTable.add(RelocationEntry(address, operand.uppercase(), currentSection))
            return
        }
        requireAddressingAllowed(addressing, text)
        val problem = labelProblem(operand)
        if (problem != null)
            throw error("Операнд не может быть меткой. " + problem, text)

        var symbol = findSymbol(operand)
        if (symbol != null && symbol.address != null) {
            val commandAddress = locationCounter
            emit(command.length, opcode(command, addressing)
                    + encodeTarget(symbol.address!!, locationCounter + command.length, addressing, text), text)
            if (addressing == ADDRESSING_DIRECT)
                relocationTable.add(RelocationEntry(commandAddress, null, currentSection))
            return
        }

        if (symbol == null) {
            symbol = Symbol(operand.uppercase(), currentSection)
            symbolTable.put(symbolKey(symbol.name), symbol)
        }

        val commandAddress = locationCounter
        emit(command.length, opcode(command, addressing) + UNRESOLVED_OPERAND, text)
        symbol.pendingReferences.add(PendingReference(commandAddress, objectCode.size - 1,
                locationCounter, addressing, text))
        if (addressing == ADDRESSING_DIRECT)
            relocationTable.add(RelocationEntry(commandAddress, null, currentSection))
    }

    private fun requireAddressingAllowed(addressing: Int, text: String) {
        if (addressing == ADDRESSING_DIRECT && !addressingMode.isDirectAllowed())
            throw error("Прямая адресация запрещена в режиме «" + addressingMode + "»:"
                    + " операнд-метку нужно записать в квадратных скобках [метка]", text)
        if (addressing == ADDRESSING_RELATIVE && !addressingMode.isRelativeAllowed())
            throw error("Относительная адресация [метка] запрещена в режиме «" + addressingMode + "»:"
                    + " операнд-метку нужно записать без квадратных скобок", text)
    }

    private fun encodeTarget(target: Int, nextAddress: Int, addressing: Int, text: String): String {
        if (addressing == ADDRESSING_DIRECT)
            return hex(target, 6)
        val offset = target - nextAddress
        if (offset < -0x800000 || offset > 0x7FFFFF)
            throw error("Смещение до метки не помещается в 3 байта", text)
        return hex(offset and MAX_WORD, 6)
    }

    private fun opcode(command: Command, addressing: Int): String {
        return hex((command.code shl 2) or addressing, 2)
    }

    private fun emit(size: Int, code: String?, text: String) {
        if (locationCounter.toLong() + size > MAX_ADDRESS)
            throw error("Длина секции не помещается в 3 байта (максимум FFFFFF)", text)

        objectCode.add("T " + hex(locationCounter, 6) + " " + hex(size, 2) + (if (code == null) "" else " " + code))
        locationCounter += size
    }

    private fun validateSymbolDefinition(label: String, text: String) {
        if (declaredExternalReferences.contains(label.uppercase()))
            throw error("Метка " + label + " объявлена в EXTREF как внешняя ссылка и не может определяться в этой секции", text)
        var symbol = findSymbol(label)
        if (symbol != null && symbol.address != null)
            throw error("Такая метка уже есть в ТСИ", text)
        if (symbol != null)
            for (reference in symbol.pendingReferences)
                encodeTarget(locationCounter, reference.nextCommandAddress, reference.addressing, reference.sourceText)
    }

    // Commit a definition only after the labelled instruction/data has been validated and emitted.
    private fun defineSymbol(label: String, address: Int) {
        var symbol = findSymbol(label)
        if (symbol == null) {
            symbol = Symbol(label, currentSection)
            symbolTable.put(symbolKey(label), symbol)
        }
        symbol.address = address
        resolvePendingReferences(symbol)
    }

    private fun resolvePendingReferences(symbol: Symbol) {
        for (reference in symbol.pendingReferences) {
            val address = encodeTarget(symbol.address!!, reference.nextCommandAddress,
                    reference.addressing, reference.sourceText)
            val record = objectCode.get(reference.recordIndex)
            objectCode.set(reference.recordIndex, record.substring(0, record.length - address.length) + address)
        }
        symbol.pendingReferences.clear()
    }

    private fun parseSourceLine(words: List<String>): CodeLine {
        val first = words.get(0)
        val second = words.getOrNull(1)
        val third = words.getOrNull(2)
        val fourth = words.getOrNull(3)

        when (words.size) {
            1 -> {
                if (isCommand(first) || first.equals("END", ignoreCase = true) || first.equals("CSECT", ignoreCase = true))
                    return CodeLine(null, first.uppercase(), null, null)
            }
            2 -> {
                if (isLabel(first) && (isCommand(second!!) || second!!.equals("START", ignoreCase = true)
                        || second!!.equals("END", ignoreCase = true) || second!!.equals("CSECT", ignoreCase = true)))
                    return CodeLine(first.uppercase(), second!!.uppercase(), null, null)
                if (isCommand(first) || isDirective(first))
                    return CodeLine(null, first.uppercase(), second, null)
            }
            3 -> {
                if (isLabel(first) && (isCommand(second!!) || isDirective(second!!)))
                    return CodeLine(first.uppercase(), second!!.uppercase(), third, null)
                if (isCommand(first) || isExternalDirective(first))
                    return CodeLine(null, first.uppercase(), second, third)
            }
            4 -> {
                if (isLabel(first) && (isCommand(second!!) || isExternalDirective(second)))
                    return CodeLine(first.uppercase(), second!!.uppercase(), third, fourth)
            }
            else -> {
            }
        }

        throw malformedLineError(words)
    }

    private fun malformedLineError(words: List<String>): AssemblerException {
        val text = words.joinToString(" ")
        val first = words.get(0)
        val second = words.getOrNull(1)

        if (words.size > 4)
            return error("Слишком много слов в строке: ожидается [метка] команда [операнд1] [операнд2]", text)

        if (second != null && (!isCommandOrDirective(first) || isCommandOrDirective(second))) {
            val reason = labelProblem(first)
            if (reason != null)
                return error(reason, text)
        }

        if (isCommandOrDirective(first))
            return error("Неверное количество операндов для " + first.uppercase(), text)

        if (second != null && isCommandOrDirective(second)) {
            if (isLabel(first))
                return error("Неверное количество операндов для " + second!!.uppercase(), text)
            return error("Некорректная метка \"" + first + "\": метка должна начинаться с латинской буквы"
                    + " и состоять из латинских букв, цифр и _", text)
        }

        if (second != null && isLabel(first)) {
            val command = words.drop(2).firstOrNull { isCommandOrDirective(it) }
            if (command != null)
                return error("Лишнее слово \"" + second + "\" между меткой и командой " + command.uppercase(), text)
            if (!looksLikeOperand(second))
                return unknownCommandError(second, text)
        }

        return unknownCommandError(first, text)
    }

    private fun unknownCommandError(word: String, text: String): AssemblerException {
        if (LABEL.matches(word))
            return error("Неизвестная команда: \"" + word + "\"", text)

        var message = "Неизвестная команда: \"" + word + "\" — имя команды должно начинаться с латинской буквы" +
                " и состоять из латинских букв и цифр"

        val upper = word.uppercase()
        val known = (commands.map { it.name } + DIRECTIVES).map { it.uppercase() }
            .filter { upper.length > it.length && upper.endsWith(it) }.maxByOrNull { it.length }

        if (known != null)
            message += ". Лишние символы \"" + word.substring(0, word.length - known.length) + "\" перед " + known

        return error(message, text)
    }

    private fun isCommandOrDirective(word: String): Boolean {
        return isCommand(word) || isDirective(word)
    }

    private fun looksLikeOperand(word: String): Boolean {
        return LABEL.matches(word)
                || Numbers.parseDecimal(word) != null
                || Operands.isCharacterString(word)
                || Operands.isHexString(word)
                || Operands.isRelative(word)
    }

    private fun labelProblem(word: String): String? {
        if (!LABEL.matches(word))
            return null
        if (word.length > MAX_LABEL_LENGTH)
            return "Длина метки не должна превышать " + MAX_LABEL_LENGTH + " символов: \"" + word + "\""
        if (Operands.isRegister(word))
            return "Имя метки не должно совпадать с именем регистра: \"" + word + "\""
        if (isCommand(word))
            return "Имя метки не должно совпадать с именем команды: \"" + word + "\""
        if (isDirective(word))
            return "Имя метки не должно совпадать с именем директивы: \"" + word + "\""
        return null
    }

    private fun symbolKey(name: String): String {
        return currentSection + ":" + name.uppercase()
    }

    private fun findSymbol(name: String): Symbol? {
        return symbolTable.get(symbolKey(name))
    }

    private fun findCommand(name: String): Command? {
        return commands.firstOrNull { it.name.equals(name, ignoreCase = true) }
    }

    private fun isCommand(word: String): Boolean {
        return findCommand(word) != null
    }

    private fun isDirective(word: String): Boolean {
        return DIRECTIVES.contains(word.uppercase())
    }

    private fun isLabel(word: String): Boolean {
        return word.length <= MAX_LABEL_LENGTH
                && LABEL.matches(word)
                && !Operands.isRegister(word)
                && !isCommand(word)
                && !isDirective(word)
    }

    private fun looksLikeLabel(word: String): Boolean {
        return LABEL.matches(word)
    }

    private fun requireOneOperand(line: CodeLine, text: String) {
        if (line.firstOperand == null)
            throw error("Ожидается один операнд, но было получено ноль", text)
        if (line.secondOperand != null)
            throw error("Ожидается один операнд, но найдено два", text)
    }

    private fun parseDecimal(operand: String, min: Int, max: Int, text: String): Int {
        val value = Numbers.parseDecimal(operand)
        if (value == null)
            throw error("Невозможно преобразовать первый операнд в число", text)
        if (value < min || value > max)
            throw error("Значение первого операнда выходит за границы допустимого диапазона (" + min + "-" + max + ")", text)
        return value
    }

    private fun <T> requireUnique(commands: List<Command>, key: (Command) -> T, message: String) {
        val seen = mutableSetOf<T>()
        for (command in commands)
            if (!seen.add(key(command)))
                throw AssemblerException(message)
    }

    private fun error(message: String, text: String): AssemblerException {
        return AssemblerException(message + ": " + text)
    }
}
