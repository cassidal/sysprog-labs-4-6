package sysprog.shared.structure
@JvmRecord data class SymbolicName(val name: String, val address: Int?, val pendingReferences: List<Int>, val external: Boolean, val section: String) { fun isDefined() = address != null }
