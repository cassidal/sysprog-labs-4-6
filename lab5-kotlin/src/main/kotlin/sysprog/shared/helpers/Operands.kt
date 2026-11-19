package sysprog.shared.helpers

import java.nio.charset.StandardCharsets

object Operands {
    private val REGISTER = Regex("R(?:[1-9]|1[0-6])")
    private val HEX_DIGITS = Regex("[0-9A-Fa-f]+")
    private val ASCII = Regex("[\\x00-\\x7F]+")

    @JvmStatic
    fun isRegister(operand: String?): Boolean =
        operand != null && REGISTER.matches(operand.uppercase())

    @JvmStatic
    fun registerNumber(register: String): Int = register.substring(1).toInt() - 1

    @JvmStatic
    fun isCharacterString(operand: String?): Boolean =
        isQuoted(operand, 'C') && ASCII.matches(content(operand!!))

    @JvmStatic
    fun isHexString(operand: String?): Boolean {
        if (!isQuoted(operand, 'X')) return false
        val digits = content(operand!!)
        return digits.length % 2 == 0 && HEX_DIGITS.matches(digits)
    }

    @JvmStatic
    fun isRelative(operand: String?): Boolean =
        operand != null && operand.length > 2 && operand.startsWith("[") && operand.endsWith("]")

    @JvmStatic
    fun relativeTarget(operand: String): String = operand.substring(1, operand.length - 1)

    @JvmStatic
    fun content(quoted: String): String = quoted.substring(2, quoted.length - 1)

    @JvmStatic
    fun toAsciiHex(text: String): String {
        val result = StringBuilder()
        for (b in text.toByteArray(StandardCharsets.US_ASCII))
            result.append(Numbers.hex(b.toInt() and 0xFF, 2))
        return result.toString()
    }

    private fun isQuoted(operand: String?, prefix: Char): Boolean =
        operand != null
                && operand.length >= 4
                && operand[0].uppercaseChar() == prefix
                && operand[1] == '"'
                && operand.endsWith("\"")

}
