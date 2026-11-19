package sysprog.shared

enum class AddressingMode(private val title: String, private val direct: Boolean, private val relative: Boolean) {
    MIXED("Смешанная адресация", true, true),
    DIRECT_ONLY("Только прямая адресация", true, false),
    RELATIVE_ONLY("Только относительная адресация", false, true);
    fun isDirectAllowed() = direct
    fun isRelativeAllowed() = relative
    override fun toString() = title
}
