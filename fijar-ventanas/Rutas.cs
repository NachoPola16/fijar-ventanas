using System;
using System.IO;

static class Rutas {
    static readonly string directorio = AppDomain.CurrentDomain.BaseDirectory;
    static readonly bool portable = File.Exists(Path.Combine(directorio, "portable.flag"));
    static readonly string datos = portable ? Path.Combine(directorio, "data") :
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "fijar-ventanas");

    public static string Reglas { get { return Path.Combine(datos, "anclajes.xml"); } }
    public static string Ajustes { get { return Path.Combine(datos, "ajustes.xml"); } }
    public static string Log { get { return Path.Combine(portable ? datos : Path.GetTempPath(), "fijar-ventanas.log"); } }

    public static void Preparar() {
        Directory.CreateDirectory(datos);
        if (!portable) return;
        // Test writes here before importing existing pins or accepting shortcut commands.
        using (new FileStream(Path.Combine(datos, Path.GetRandomFileName()), FileMode.CreateNew,
            FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
    }
}
