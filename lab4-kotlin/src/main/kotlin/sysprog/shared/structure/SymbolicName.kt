package sysprog.shared.structure
@JvmRecord data class SymbolicName(val name: String, val address: Int?, val pendingReferences: List<Int>) { fun isDefined() = address != null }
