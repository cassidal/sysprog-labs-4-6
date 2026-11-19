package sysprog.shared.structure

import sysprog.shared.dto.CommandDto
import sysprog.shared.exceptions.AssemblerException
import sysprog.shared.helpers.Numbers

@JvmRecord data class Command(val name: String, val code: Int, val length: Int) {
    companion object {
        const val MAX_CODE = 0x3F

        private val NAME = Regex("[A-Za-z][A-Za-z0-9]*")
        private val LENGTHS = setOf(1, 2, 4)

        @JvmStatic fun fromDto(dto: CommandDto): Command {
            val text = "${dto.name} ${dto.code} ${dto.length}"

            if (!NAME.matches(dto.name))
                throw AssemblerException("Название команды должно начинаться с латинской буквы и состоять из латинских букв и цифр: $text")

            val code = Numbers.parseHex(dto.code)
                ?: throw AssemblerException("Код команды должен быть целым числом в 16-ричном формате: $text")
            if (code > MAX_CODE)
                throw AssemblerException("Код команды должен быть значением от 00 до 3F (6 бит): $text")

            val length = Numbers.parseHex(dto.length)
                ?: throw AssemblerException("Длина команды должна быть целым числом в 16-ричном формате: $text")
            if (length !in LENGTHS)
                throw AssemblerException("Длина команды должна быть 1, 2 или 4: $text")

            return Command(dto.name, code, length)
        }
    }
}
