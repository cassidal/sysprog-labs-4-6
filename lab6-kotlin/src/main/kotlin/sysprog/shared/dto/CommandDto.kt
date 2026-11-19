package sysprog.shared.dto
import sysprog.shared.structure.Command
import sysprog.shared.helpers.Numbers
@JvmRecord data class CommandDto(val name: String, val code: String, val length: String) {
    companion object { @JvmStatic fun from(command: Command) = CommandDto(command.name, Numbers.hex(command.code, 2), Numbers.hex(command.length, 1)) }
}
