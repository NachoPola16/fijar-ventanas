using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

// Updates Linde from its GitHub releases: the latest tag leads to update.json, and the
// setup it names is only downloaded and run when its size and SHA-256 match.
static class Actualizaciones {
    public const string Repo = "NachoPola16/linde";
    public const string Instalador = "Linde-Setup-x64.exe";
    const string ClaveDesinstalar =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{AA6623C3-22F9-4AB8-A57E-60835F1F7DCE}_is1";
    const long TamanoMinimo = 1L << 20, TamanoMaximo = 150L << 20;
    const int Espera = 8000, EsperaLectura = 60000;

    public sealed class Manifiesto {
        public string Etiqueta, Version, Archivo, Sha256;
        public long Tamano;
        public override string ToString() { return Version; }
    }

    // What a check found: a newer version, nothing new, or why it could not tell.
    public sealed class Resultado {
        public Manifiesto Nueva;
        public string VersionActual;
        public string Fallo;
    }

    // Everything that reaches the outside world, so the tests can answer instead.
    public static Func<string, Stream> Abrir = AbrirUrl;

    static Actualizaciones() {
        // .NET 4.0 still defaults to TLS 1.0, and GitHub only answers 1.2 or better.
        try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch (Exception) { }
    }

    public static Func<string, string> LeerRegistro = LeerClave;
    public static Action<string> Lanzar = LanzarInstalador;
    public static Action<string> Navegador = delegate(string url) { Process.Start(url); };

    public static string VersionActual() {
        var ensamblado = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        var v = ensamblado.GetName().Version;
        return v.Major + "." + v.Minor + "." + v.Build;
    }

    // True only when the candidate is strictly newer: 1.10.0 beats 1.9.9, 1.4.0 does not beat 1.4.0.
    public static bool MasNueva(string candidata, string actual) {
        int[] a = Partes(candidata), b = Partes(actual);
        if (a == null || b == null) return false;
        for (int i = 0; i < Math.Max(a.Length, b.Length); i++) {
            int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
            if (x != y) return x > y;
        }
        return false;
    }

    static int[] Partes(string version) {
        if (string.IsNullOrEmpty(version)) return null;
        string[] trozos = version.Trim().TrimStart('v', 'V').Split('.');
        if (trozos.Length < 2 || trozos.Length > 4) return null;
        var partes = new int[trozos.Length];
        for (int i = 0; i < trozos.Length; i++)
            if (!int.TryParse(trozos[i], NumberStyles.None, CultureInfo.InvariantCulture, out partes[i])) return null;
        return partes;
    }

    // Reads the manifest published with a tag and refuses anything that does not look exactly right.
    public static Manifiesto Validar(string json, string etiqueta, string actual) {
        if (json == null || json.Length > 8192)
            throw new InvalidDataException("El manifiesto de la actualización no es válido.");
        var m = new Manifiesto {
            Etiqueta = etiqueta, Version = Texto(json, "version"),
            Archivo = Texto(json, "file"), Sha256 = Texto(json, "sha256")
        };
        long tamano;
        if (!long.TryParse(Texto(json, "size"), NumberStyles.None, CultureInfo.InvariantCulture, out tamano)) tamano = 0;
        m.Tamano = tamano;
        if (Partes(m.Version) == null)
            throw new InvalidDataException("El manifiesto de la actualización no trae una versión válida.");
        if (!MasNueva(m.Version, actual))
            throw new InvalidDataException("La actualización anunciada (" + m.Version + ") no es más nueva que la instalada (" + actual + ").");
        if (etiqueta != null && etiqueta.TrimStart('v', 'V') != m.Version)
            throw new InvalidDataException("La versión del manifiesto no coincide con la publicada.");
        if (m.Archivo != Instalador)
            throw new InvalidDataException("El manifiesto nombra un archivo que no es el instalador de Linde.");
        if (m.Sha256 == null || m.Sha256.Length != 64 || !SoloHex(m.Sha256))
            throw new InvalidDataException("El manifiesto no trae una huella SHA-256 válida.");
        if (m.Tamano < TamanoMinimo || m.Tamano > TamanoMaximo)
            throw new InvalidDataException("El manifiesto anuncia un tamaño que no puede ser el instalador.");
        return m;
    }

    // Asks GitHub for the latest tag, then for the manifest of that tag.
    public static Resultado Comprobar(string actual) {
        var resultado = new Resultado { VersionActual = actual };
        try {
            string etiqueta = Texto(Leer(UrlApi(), 65536), "tag_name");
            if (string.IsNullOrEmpty(etiqueta))
                throw new InvalidDataException("GitHub no ha devuelto una versión publicada.");
            etiqueta = etiqueta.Trim();
            if (!MasNueva(etiqueta, actual)) return resultado;   // up to date
            resultado.Nueva = Validar(Leer(UrlManifiesto(etiqueta), 8192), etiqueta, actual);
        } catch (Exception ex) { resultado.Fallo = Mensaje(ex); }
        return resultado;
    }

    // Downloads the setup to a random temporary file, verified, or throws with the reason.
    public static string Descargar(Manifiesto m) {
        string destino = Path.Combine(Path.GetTempPath(), "linde-" + Guid.NewGuid().ToString("N") + ".exe");
        try {
            using (var entrada = Abrir(UrlArchivo(m.Etiqueta, m.Archivo)))
            using (var salida = File.Create(destino)) {
                var trozo = new byte[81920];
                int leidos;
                while ((leidos = entrada.Read(trozo, 0, trozo.Length)) > 0) {
                    salida.Write(trozo, 0, leidos);
                    if (salida.Length > TamanoMaximo)
                        throw new InvalidDataException("El instalador descargado es demasiado grande.");
                }
            }
            Verificar(destino, m);
            return destino;
        } catch {
            try { File.Delete(destino); } catch (Exception) { }
            throw;
        }
    }

    public static void Instalar(Manifiesto m, string ruta) {
        Verificar(ruta, m);   // what is on disk must still be what GitHub announced
        Lanzar(ruta);
    }

    static void Verificar(string ruta, Manifiesto m) {
        var fichero = new FileInfo(ruta);
        if (!fichero.Exists || fichero.Length != m.Tamano)
            throw new InvalidDataException("El instalador descargado no tiene el tamaño anunciado.");
        if (!string.Equals(Huella(ruta), m.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("El instalador descargado no coincide con su huella SHA-256.");
    }

    public static string Huella(string ruta) {
        using (var sha = new SHA256Managed())
        using (var fichero = File.OpenRead(ruta)) {
            byte[] huella = sha.ComputeHash(fichero);
            var texto = new StringBuilder(huella.Length * 2);
            foreach (byte b in huella) texto.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return texto.ToString();
        }
    }

    // Only a copy placed by the setup knows where to update: a portable folder opens the page instead.
    public static bool Instalada(string carpeta) {
        if (string.IsNullOrEmpty(carpeta)) return false;
        string ubicacion;
        try { ubicacion = LeerRegistro(ClaveDesinstalar); }
        catch (Exception) { return false; }
        if (string.IsNullOrEmpty(ubicacion)) return false;
        // The setup keeps the executable in a "linde" folder inside the install location.
        return Iguales(ubicacion, carpeta) || Iguales(Path.Combine(ubicacion, "linde"), carpeta);
    }

    static bool Iguales(string a, string b) {
        try { return string.Equals(Path.GetFullPath(a.Trim()).TrimEnd('\\'), Path.GetFullPath(b.Trim()).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
        catch (Exception) { return false; }
    }

    public static string UrlApi() { return "https://api.github.com/repos/" + Repo + "/releases/latest"; }
    public static string UrlManifiesto(string etiqueta) { return UrlArchivo(etiqueta, "update.json"); }
    public static string UrlArchivo(string etiqueta, string archivo) {
        return "https://github.com/" + Repo + "/releases/download/" +
            Uri.EscapeDataString(etiqueta) + "/" + Uri.EscapeDataString(archivo);
    }

    static Stream AbrirUrl(string url) {
        var peticion = (HttpWebRequest)WebRequest.Create(url);
        peticion.UserAgent = "Linde/" + VersionActual();
        peticion.Accept = "application/vnd.github+json, application/json";
        peticion.Timeout = Espera;
        peticion.ReadWriteTimeout = EsperaLectura;
        peticion.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        return peticion.GetResponse().GetResponseStream();
    }

    static void LanzarInstalador(string ruta) {
        var inicio = new ProcessStartInfo(ruta, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCANCEL") { UseShellExecute = false };
        Process.Start(inicio);
    }

    static string LeerClave(string clave) {
        using (var rama = Registry.CurrentUser.OpenSubKey(clave)) {
            return rama == null ? null : rama.GetValue("InstallLocation") as string;
        }
    }

    static string Leer(string url, int maximo) {
        using (var entrada = Abrir(url)) {
            if (entrada == null) throw new InvalidDataException("No se pudo abrir " + url + ".");
            var memoria = new MemoryStream();
            var trozo = new byte[4096];
            int leidos;
            while ((leidos = entrada.Read(trozo, 0, trozo.Length)) > 0) {
                if (memoria.Length + leidos > maximo)
                    throw new InvalidDataException("La respuesta de GitHub es demasiado grande.");
                memoria.Write(trozo, 0, leidos);
            }
            return Encoding.UTF8.GetString(memoria.ToArray());
        }
    }

    // Small reader for the flat JSON we publish and for the "tag_name" of the GitHub API.
    static string Texto(string json, string clave) {
        int i = json.IndexOf("\"" + clave + "\"", StringComparison.Ordinal);
        if (i < 0) return null;
        i = json.IndexOf(':', i + clave.Length + 2);
        if (i < 0) return null;
        i++;
        while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
        if (i >= json.Length) return null;
        if (json[i] == '"') {
            var texto = new StringBuilder();
            for (i++; i < json.Length; i++) {
                char c = json[i];
                if (c == '\\' && i + 1 < json.Length) { i++; texto.Append(json[i] == 'n' ? '\n' : json[i]); continue; }
                if (c == '"') return texto.ToString();
                texto.Append(c);
            }
            return null;
        }
        int fin = i;
        while (fin < json.Length && json[fin] != ',' && json[fin] != '}' && json[fin] != '\r' && json[fin] != '\n') fin++;
        return json.Substring(i, fin - i).Trim();
    }

    static bool SoloHex(string texto) {
        foreach (char c in texto)
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return false;
        return true;
    }

    static string Mensaje(Exception ex) {
        var red = ex as WebException;
        if (red != null) {
            var respuesta = red.Response as HttpWebResponse;
            if (respuesta != null) {
                if ((int)respuesta.StatusCode == 404) return "Todavía no hay una versión publicada en GitHub.";
                return "GitHub respondió " + (int)respuesta.StatusCode + ".";
            }
            if (red.Status == WebExceptionStatus.Timeout) return "GitHub no respondió a tiempo.";
            return "No se pudo conectar con GitHub.";
        }
        return ex.Message;
    }
}
