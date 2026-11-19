package sysprog.shared.helpers
import sysprog.shared.dto.CommandDto
import sysprog.shared.exceptions.AssemblerException

object Parser {
    private val word = Regex("[CXcx]\"[^\"]*(?:\"[^\"]*)*\"|\\S+")
    @JvmStatic fun parseCode(text: String): List<List<String>> = text.split(Regex("\\r?\\n"))
        .map { line -> word.findAll(line).map { it.value }.toList() }.filter { it.isNotEmpty() }
    @JvmStatic fun parseCommandTable(text: String): List<CommandDto> = parseCode(text).map {
        if (it.size != 3) throw AssemblerException("Неправильный формат строки: " + it.joinToString(" "))
        CommandDto(it[0], it[1], it[2])
    }
}
