package sysprog.shared.helpers

object Numbers {
    @JvmStatic
    fun parseDecimal(text: String?): Int? = parse(text, 10)
    @JvmStatic
    fun parseHex(text: String?): Int? = parse(text, 16)
    @JvmStatic
    fun hex(value: Int, digits: Int): String = String.format("%0${digits}X", value)

    private fun parse(text: String?, radix: Int): Int? {
        if (text.isNullOrEmpty()) return null
        var value = 0
        for (c in text) {
            val digit = when (c) {
                in '0'..'9' -> c - '0'
                in 'A'..'F' -> c - 'A' + 10
                in 'a'..'f' -> c - 'a' + 10
                else -> return null
            }
            if (digit >= radix) return null
            value = if (value > (Int.MAX_VALUE - digit) / radix) Int.MAX_VALUE else value * radix + digit
        }
        return value
    }
}
