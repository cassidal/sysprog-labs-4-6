using System.Text;
using Sysprog.Shared.Exceptions;
namespace Sysprog.Shared.Helpers;

public static class ObjectModuleFile
{
    public const string Extension = "txt";
    public static string WithExtension(string path) => Path.GetFileName(path).Contains('.') ? path : path + "." + Extension;
    public static void Save(string path, IReadOnlyList<string> objectCode)
    {
        if (objectCode.Count == 0)
            throw new AssemblerException("Нечего сохранять: сначала выполните полный проход без ошибок");
        try { File.WriteAllLines(path, objectCode, new UTF8Encoding(false)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { throw new AssemblerException("Не удалось сохранить объектный модуль в файл " + path + ": " + ex.Message); }
    }
}
