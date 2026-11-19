package sysprog.shared.structure
@JvmRecord data class RelocationEntry(val address: Int, val externalReference: String?, val section: String)
