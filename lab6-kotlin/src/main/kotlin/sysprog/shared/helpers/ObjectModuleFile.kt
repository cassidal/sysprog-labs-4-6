package sysprog.shared.helpers
import java.nio.file.Files
import java.nio.file.Path
import java.nio.charset.StandardCharsets
import java.io.IOException
import sysprog.shared.exceptions.AssemblerException
object ObjectModuleFile {
    const val EXTENSION = "txt"
    @JvmStatic fun withExtension(path: Path): Path = if (path.fileName.toString().contains('.')) path else path.resolveSibling(path.fileName.toString() + "." + EXTENSION)
    @JvmStatic fun save(path: Path, objectCode: List<String>) {
        if (objectCode.isEmpty()) throw AssemblerException("Нечего сохранять: сначала выполните полный проход без ошибок")
        try { Files.write(path, objectCode, StandardCharsets.UTF_8) }
        catch (ex: IOException) { throw AssemblerException("Не удалось сохранить объектный модуль в файл " + path + ": " + ex.message) }
    }
}
