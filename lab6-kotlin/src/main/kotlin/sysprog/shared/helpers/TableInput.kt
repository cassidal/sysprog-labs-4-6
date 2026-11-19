package sysprog.shared.helpers

import sysprog.shared.dto.CommandDto
import sysprog.shared.exceptions.AssemblerException
import sysprog.shared.structure.CodeLine

object TableInput {
    data class Source(val lines: List<List<String>>, val rowIndices: List<Int>, val fields: List<CodeLine>)
    fun readSource(rows: List<List<String>>): Source {
        val lines = mutableListOf<List<String>>()
        val indices = mutableListOf<Int>()
        val fields = mutableListOf<CodeLine>()
        rows.forEachIndexed { index, row ->
            val cells = readCells(row, 4, index)
            if (cells.all { it.isEmpty() }) return@forEachIndexed
            if (cells[1].isEmpty()) throw error(index, "Заполните колонку «Команда»")
            if (cells[2].isEmpty() && cells[3].isNotEmpty()) throw error(index, "Второй операнд не может быть задан без первого")
            lines.add(cells.filter { it.isNotEmpty() })
            indices.add(index)
            fields.add(CodeLine(cells[0].takeIf { it.isNotEmpty() }?.uppercase(), cells[1].uppercase(),
                cells[2].takeIf { it.isNotEmpty() }, cells[3].takeIf { it.isNotEmpty() }))
        }
        return Source(lines, indices, fields)
    }
    fun readCommands(rows: List<List<String>>): List<CommandDto> = rows.mapIndexedNotNull { index, row ->
        val cells = readCells(row, 3, index)
        if (cells.all { it.isEmpty() }) return@mapIndexedNotNull null
        if (cells.any { it.isEmpty() }) throw error(index, "Заполните имя, код и длину команды")
        CommandDto(cells[0], cells[1], cells[2])
    }
    fun layoutSample(source: String, commandNames: List<String>): List<Array<String>> {
        val operations = (commandNames + listOf("START", "END", "WORD", "BYTE", "RESB", "RESW", "CSECT", "EXTDEF", "EXTREF")).map { it.uppercase() }.toSet()
        return source.split('\n').mapNotNull { line ->
            val words = Parser.parseCode(line).firstOrNull() ?: return@mapNotNull null
            val hasLabel = words[0].uppercase() !in operations &&
                ((words.size > 1 && words[1].uppercase() in operations) || !line[0].isWhitespace())
            val offset = if (hasLabel) 0 else 1
            if (words.size + offset > 4) throw AssemblerException("В строке примера больше полей, чем колонок таблицы: $line")
            Array(4) { column -> words.getOrNull(column - offset) ?: "" }
        }
    }
    private fun readCells(row: List<String>, count: Int, index: Int): List<String> {
        if (row.size != count) throw error(index, "Неверное количество колонок")
        return row.map { value ->
            val cell = value.trim(' ', '\t')
            if (cell.isEmpty()) return@map ""
            if (cell.contains('\n') || cell.contains('\r')) throw error(index, "В одной ячейке нельзя вводить несколько строк")
            val parsed = Parser.parseCode(cell)
            if (parsed.size != 1 || parsed[0].size != 1 || parsed[0][0] != cell)
                throw error(index, "В каждой ячейке должно быть одно значение; операнды вводятся в отдельные колонки")
            cell
        }
    }
    private fun error(index: Int, message: String) = AssemblerException("Строка таблицы ${index + 1}: $message")
}
