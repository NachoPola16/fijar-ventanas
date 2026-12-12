using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml;

// Positions of application windows, remembered per monitor arrangement, and saved layouts.
sealed class Disposicion {
    internal sealed class Sitio {
        public int L, T, W, H;
        public bool Maximizada;
        public bool Minimizada;          // it was minimized the last time it was seen (the user's choice, not ours to undo)
        public WINDOWPLACEMENT Wp;
        public string Exe, Clase, Titulo;
        public uint Pid;
        public string Mon;               // identity of the monitor the window was on (null in layouts saved by earlier versions)
        public int Ox, Oy;               // where that monitor's top-left corner was then
        public Guid Escritorio;          // virtual desktop it was on (empty in layouts saved by earlier versions)

        // The same place after its monitor moved by (dx, dy) in the virtual screen.
        public Sitio Desplazado(int dx, int dy) {
            var c = (Sitio)MemberwiseClone();
            c.L += dx; c.T += dy;
            c.Wp.rcNormalPosition.Left += dx; c.Wp.rcNormalPosition.Right += dx;
            c.Wp.rcNormalPosition.Top += dy; c.Wp.rcNormalPosition.Bottom += dy;
            return c;
        }
    }

    readonly Dictionary<string, Dictionary<long, Sitio>> memoria = new Dictionary<string, Dictionary<long, Sitio>>();
    // Where the connected monitors are; tests replace it.
    public Func<List<Pantalla>> FuentePantallas = Pantallas.Leer;
    // The virtual desktop of a window, and the way back to it; tests replace them.
    public Func<IntPtr, Guid> EscritorioDe = delegate { return Guid.Empty; };
    public Func<IntPtr, Guid, bool> MoverAEscritorio = delegate { return false; };
    public Func<IntPtr, bool> MoverEscritorio = delegate { return true; };   // false for pinned windows, whose pins decide
    readonly Dictionary<string, long> duenios = new Dictionary<string, long>();   // saved place -> the window that took it
    readonly HashSet<long> desminimizadas = new HashSet<long>();   // already brought back during this recovery sequence
    readonly uint procesoPropio =(uint)System.Diagnostics.Process.GetCurrentProcess().Id;

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint acceso, bool heredar, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr h, int banderas, StringBuilder exe, ref int tamano);

    // Includes windows on other virtual desktops (cloaked by the shell), not those hidden by their own app.
    public static bool Elegible(IntPtr h) {
        if (!Nat.IsWindowVisible(h) || Nat.GetWindow(h, 4) != IntPtr.Zero) return false;
        if ((Nat.GetWindowLong(h, -20) & 0x80) != 0) return false;
        int oculta;
        if (Nat.DwmGetWindowAttribute(h, 14, out oculta, 4) == 0 && (oculta & 1) != 0) return false;
        string clase = Clase(h);
        if (clase == "Shell_TrayWnd" || clase == "Shell_SecondaryTrayWnd" || clase == "Progman" || clase == "WorkerW") return false;
        return Nat.GetWindowText(h, new StringBuilder(2), 2) > 0;
    }

    static string Clase(IntPtr h) {
        var texto = new StringBuilder(256);
        Nat.GetClassName(h, texto, texto.Capacity);
        return texto.ToString();
    }

    static string Titulo(IntPtr h) {
        var texto = new StringBuilder(512);
        Nat.GetWindowText(h, texto, texto.Capacity);
        return texto.ToString();
    }

    static string Exe(uint pid) {
        IntPtr proceso = OpenProcess(0x1000, false, pid);
        if (proceso == IntPtr.Zero) return "";
        try {
            var ruta = new StringBuilder(1024);
            int longitud = ruta.Capacity;
            return QueryFullProcessImageName(proceso, 0, ruta, ref longitud) ? ruta.ToString() : "";
        } finally { CloseHandle(proceso); }
    }

    List<IntPtr> Ventanas(Func<IntPtr, bool> incluir) {
        var lista = new List<IntPtr>();
        Nat.EnumWindows(delegate(IntPtr h, IntPtr l) {
            uint pid;
            Nat.GetWindowThreadProcessId(h, out pid);
            if (pid != procesoPropio && incluir(h) && Elegible(h)) lista.Add(h);
            return true;
        }, IntPtr.Zero);
        return lista;
    }

    static void Situar(Sitio s, IntPtr h, List<Pantalla> pantallas) {
        var p = Pantallas.De(h, pantallas);
        if (p == null) return;
        s.Mon = p.Id; s.Ox = p.R.Left; s.Oy = p.R.Top;
    }

    // The saved place translated to where its monitor is now: the same screens can come back in another arrangement.
    static Sitio Desplazar(Sitio s, List<Pantalla> pantallas) {
        if (s.Mon == null) return s;
        var p = pantallas.Find(x => x.Id == s.Mon);
        if (p == null || (p.R.Left == s.Ox && p.R.Top == s.Oy)) return s;
        return s.Desplazado(p.R.Left - s.Ox, p.R.Top - s.Oy);
    }

    // Saved entries for this arrangement. Layouts saved by earlier versions are keyed by coordinates:
    // they are used when nothing matches the monitors' identities.
    List<Sitio> LeerGuardadas(string ruta, string firma, List<Pantalla> pantallas) {
        var guardadas = new List<Sitio>();
        if (!File.Exists(ruta)) return guardadas;
        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(ruta);
        string antigua = Pantallas.FirmaGeometrica(pantallas);
        bool conIdentidad = false;
        foreach (XmlElement grupo in doc.DocumentElement.SelectNodes("monitores"))
            if (grupo.GetAttribute("firma") == firma) conIdentidad = true;
        foreach (XmlElement grupo in doc.DocumentElement.SelectNodes("monitores")) {
            if (grupo.GetAttribute("firma") != (conIdentidad ? firma : antigua)) continue;
            foreach (XmlElement nodo in grupo.SelectNodes("ventana")) {
                var s = new Sitio {
                    Exe = nodo.GetAttribute("exe"), Clase = nodo.GetAttribute("clase"), Titulo = nodo.GetAttribute("titulo")
                };
                if (nodo.HasAttribute("escritorio")) {
                    Guid id;
                    if (Guid.TryParse(nodo.GetAttribute("escritorio"), out id)) s.Escritorio = id;
                }
                var n = Array.ConvertAll(nodo.GetAttribute("sitio").Split(','), v => int.Parse(v, CultureInfo.InvariantCulture));
                s.L = n[0]; s.T = n[1]; s.W = n[2]; s.H = n[3]; s.Maximizada = n[4] == 1;
                s.Wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
                s.Wp.showCmd = 1;
                s.Wp.rcNormalPosition = new RECT { Left = n[5], Top = n[6], Right = n[7], Bottom = n[8] };
                if (nodo.HasAttribute("monitor") && nodo.HasAttribute("origen")) {
                    var o = Array.ConvertAll(nodo.GetAttribute("origen").Split(','), v => int.Parse(v, CultureInfo.InvariantCulture));
                    s.Mon = nodo.GetAttribute("monitor"); s.Ox = o[0]; s.Oy = o[1];
                }
                guardadas.Add(s);
            }
        }
        return guardadas;
    }

    // One saved place, told apart from the others by everything the layout stores about it.
    static string Clave(Sitio s) {
        return s.Exe + "|" + s.Clase + "|" + s.Titulo + "|" + s.L + "," + s.T + "," + s.W + "x" + s.H;
    }

    static Sitio Leer(IntPtr h) {
        if (Nat.IsIconic(h)) return null;
        RECT r;
        if (!Nat.GetWindowRect(h, out r) || r.Right <= r.Left || r.Bottom <= r.Top) return null;
        var sitio = new Sitio { L = r.Left, T = r.Top, W = r.Right - r.Left, H = r.Bottom - r.Top, Maximizada = Nat.IsZoomed(h) };
        sitio.Wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
        Nat.GetWindowPlacement(h, ref sitio.Wp);
        return sitio;
    }

    public void Apuntar(string firma, Func<IntPtr, bool> incluir) {
        Dictionary<long, Sitio> sitios;
        if (!memoria.TryGetValue(firma, out sitios)) memoria[firma] = sitios = new Dictionary<long, Sitio>();
        var pantallas = FuentePantallas();
        foreach (IntPtr h in Ventanas(incluir)) {
            var nuevo = Leer(h);
            if (nuevo == null) {              // minimized: keep the last good place, but remember it was minimized
                Sitio previo;
                if (Nat.IsIconic(h) && sitios.TryGetValue(h.ToInt64(), out previo)) previo.Minimizada = true;
                continue;
            }
            Nat.GetWindowThreadProcessId(h, out nuevo.Pid);
            Situar(nuevo, h, pantallas);
            Sitio anterior;
            bool conocida = sitios.TryGetValue(h.ToInt64(), out anterior) && anterior.Pid == nuevo.Pid;
            nuevo.Exe = conocida ? anterior.Exe : Exe(nuevo.Pid);
            nuevo.Clase = conocida ? anterior.Clase : Clase(h);
            nuevo.Titulo = Titulo(h);
            if (!conocida) Principal.Log("Se apunta: '" + nuevo.Titulo + "' en " + nuevo.L + "," + nuevo.T + " " + nuevo.W + "x" + nuevo.H);
            sitios[h.ToInt64()] = nuevo;
        }
        foreach (var guardados in memoria.Values) {
            foreach (long clave in new List<long>(guardados.Keys))
                if (!Nat.IsWindow(new IntPtr(clave))) guardados.Remove(clave);
        }
    }

    // desminimizar: bring back a window that something minimized behind the user's back (once per recovery sequence).
    static bool Colocar(IntPtr h, Sitio s, bool desminimizar = false) {
        if (Nat.IsIconic(h) && desminimizar && !s.Minimizada) {
            IntPtr foco = Nat.GetForegroundWindow();
            var wp = s.Wp;
            wp.showCmd = s.Maximizada ? 3 : 4;               // SW_MAXIMIZE or SW_SHOWNOACTIVATE
            bool hecho = Nat.SetWindowPlacement(h, ref wp);
            if (foco != IntPtr.Zero && foco != h) Nat.SetForegroundWindow(foco);
            return hecho;
        }
        if (Nat.IsIconic(h)) {
            // Stays minimized; only the place it will come back to changes.
            var wp = s.Wp;
            wp.showCmd = 7;                                  // SW_SHOWMINNOACTIVE
            if (s.Maximizada) wp.flags |= 2;                 // WPF_RESTORETOMAXIMIZED
            WINDOWPLACEMENT actual = new WINDOWPLACEMENT { length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)) };
            Nat.GetWindowPlacement(h, ref actual);
            if (actual.rcNormalPosition.Equals(wp.rcNormalPosition)) return false;
            return Nat.SetWindowPlacement(h, ref wp);
        }
        var ahora = Leer(h);
        if (ahora == null) return false;
        int desvio = Math.Abs(ahora.L - s.L) + Math.Abs(ahora.T - s.T) + Math.Abs(ahora.W - s.W) + Math.Abs(ahora.H - s.H);
        if (ahora.Maximizada == s.Maximizada && desvio <= 4) return false;
        if (s.Maximizada) {
            IntPtr foco = Nat.GetForegroundWindow();
            if (ahora.Maximizada) Nat.ShowWindow(h, 4);      // SW_SHOWNOACTIVATE
            var wp = s.Wp;
            wp.showCmd = 3;
            Nat.SetWindowPlacement(h, ref wp);
            if (foco != IntPtr.Zero && foco != h) Nat.SetForegroundWindow(foco);
        } else {
            if (ahora.Maximizada) Nat.ShowWindow(h, 4);
            // no z-order change, no activation, never waiting for a hung application
            Nat.SetWindowPos(h, IntPtr.Zero, s.L, s.T, s.W, s.H, 0x0004 | 0x0010 | 0x4000);
        }
        return true;
    }

    // Returns the number of windows moved, or -1 when nothing is known for these monitors.
    public int Restaurar(string firma, Func<IntPtr, bool> incluir, string porque) {
        Dictionary<long, Sitio> sitios;
        if (!memoria.TryGetValue(firma, out sitios) || sitios.Count == 0) return -1;
        int movidas = 0;
        if (porque.EndsWith("pasada 1", StringComparison.Ordinal)) desminimizadas.Clear();
        var pantallas = FuentePantallas();
        foreach (IntPtr h in Ventanas(incluir)) {
            Sitio sitio;
            uint pid;
            Nat.GetWindowThreadProcessId(h, out pid);
            if (!sitios.TryGetValue(h.ToInt64(), out sitio) || sitio.Pid != pid) continue;
            sitio = Desplazar(sitio, pantallas);
            bool minimizada = Nat.IsIconic(h);
            bool volver = minimizada && !sitio.Minimizada && !desminimizadas.Contains(h.ToInt64());
            if (!Colocar(h, sitio, volver)) continue;
            if (volver) {
                desminimizadas.Add(h.ToInt64());
                Principal.Log("[" + porque + "] desminimiza '" + sitio.Titulo + "'");
            }
            movidas++;
            Principal.Log("[" + porque + "] recoloca '" + sitio.Titulo + "' -> " + sitio.L + "," + sitio.T + " " + sitio.W + "x" + sitio.H);
        }
        return movidas;
    }

    // Writes where every window is right now, replacing the saved layout of these monitors only.
    public int Guardar(string ruta, string firma) {
        var doc = new XmlDocument { XmlResolver = null };
        if (File.Exists(ruta)) doc.Load(ruta);
        if (doc.DocumentElement == null) doc.AppendChild(doc.CreateElement("disposiciones"));
        foreach (XmlNode vieja in doc.DocumentElement.SelectNodes("monitores")) {
            if (((XmlElement)vieja).GetAttribute("firma") == firma) doc.DocumentElement.RemoveChild(vieja);
        }
        var grupo = doc.CreateElement("monitores");
        grupo.SetAttribute("firma", firma);
        var pantallas = FuentePantallas();
        int total = 0;
        foreach (IntPtr h in Ventanas(delegate { return true; })) {
            var s = Leer(h);
            if (s == null) continue;
            uint pid;
            Nat.GetWindowThreadProcessId(h, out pid);
            var nodo = doc.CreateElement("ventana");
            nodo.SetAttribute("exe", Exe(pid));
            nodo.SetAttribute("clase", Clase(h));
            nodo.SetAttribute("titulo", Titulo(h));
            Situar(s, h, pantallas);
            if (s.Mon != null) {
                nodo.SetAttribute("monitor", s.Mon);
                nodo.SetAttribute("origen", Numeros(s.Ox, s.Oy));
            }
            var escritorio = EscritorioDe(h);
            if (escritorio != Guid.Empty) nodo.SetAttribute("escritorio", escritorio.ToString("D"));
            var r = s.Wp.rcNormalPosition;
            nodo.SetAttribute("sitio", Numeros(s.L, s.T, s.W, s.H, s.Maximizada ? 1 : 0, r.Left, r.Top, r.Right, r.Bottom));
            grupo.AppendChild(nodo);
            total++;
        }
        doc.DocumentElement.AppendChild(grupo);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta));
        string temporal = ruta + ".tmp";
        doc.Save(temporal);
        if (File.Exists(ruta)) File.Replace(temporal, ruta, null);
        else File.Move(temporal, ruta);
        return total;
    }

    static string Numeros(params int[] valores) {
        return string.Join(",", Array.ConvertAll(valores, v => v.ToString(CultureInfo.InvariantCulture)));
    }

    // Matches saved entries to open windows by program, window class and title. Ambiguous ones stay put.
    public int RestaurarGuardada(string ruta, string firma) {
        var pantallas = FuentePantallas();
        var guardadas = LeerGuardadas(ruta, firma, pantallas);
        if (guardadas.Count == 0) return -1;
        var abiertas = new Dictionary<IntPtr, Sitio>();
        foreach (IntPtr h in Ventanas(delegate { return true; })) {
            uint pid;
            Nat.GetWindowThreadProcessId(h, out pid);
            abiertas.Add(h, new Sitio { Exe = Exe(pid), Clase = Clase(h), Titulo = Titulo(h) });
        }
        int movidas = 0;
        foreach (bool conTitulo in new[] { true, false }) {
            foreach (IntPtr h in new List<IntPtr>(abiertas.Keys)) {
                var viva = abiertas[h];
                Predicate<Sitio> igual = s => s.Exe.Equals(viva.Exe, StringComparison.OrdinalIgnoreCase) &&
                    s.Clase == viva.Clase && (!conTitulo || s.Titulo == viva.Titulo);
                var posibles = guardadas.FindAll(igual);
                if (posibles.Count != 1) continue;
                int rivales = 0;
                foreach (var otra in abiertas.Values)
                    if (otra.Exe.Equals(viva.Exe, StringComparison.OrdinalIgnoreCase) && otra.Clase == viva.Clase &&
                        (!conTitulo || otra.Titulo == viva.Titulo)) rivales++;
                if (rivales != 1) continue;
                if (Colocar(h, Desplazar(posibles[0], pantallas))) movidas++;
                if (MoverEscritorio(h) && posibles[0].Escritorio != Guid.Empty)
                    MoverAEscritorio(h, posibles[0].Escritorio);
                duenios[Clave(posibles[0])] = h.ToInt64();
                guardadas.Remove(posibles[0]);
                abiertas.Remove(h);
            }
        }
        return movidas;
    }

    // Saved places a window opening now could take, leaving out the ones another live window already took.
    public List<Sitio> Candidatas(string ruta, string firma, IntPtr h) {
        var candidatas = new List<Sitio>();
        if (!Nat.IsWindow(h) || !Elegible(h)) return candidatas;
        var guardadas = LeerGuardadas(ruta, firma, FuentePantallas());
        if (guardadas.Count == 0) return candidatas;
        uint pid;
        Nat.GetWindowThreadProcessId(h, out pid);
        string exe = Exe(pid), clase = Clase(h), titulo = Titulo(h);
        var iguales = guardadas.FindAll(s => s.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase) && s.Clase == clase);
        var mismoTitulo = iguales.FindAll(s => s.Titulo == titulo);   // the title only tells identical programs apart
        if (mismoTitulo.Count > 0) iguales = mismoTitulo;
        foreach (string clave in new List<string>(duenios.Keys))
            if (!Nat.IsWindow(new IntPtr(duenios[clave]))) duenios.Remove(clave);
        foreach (var s in iguales) {
            long dueno;
            if (duenios.TryGetValue(Clave(s), out dueno) && dueno != h.ToInt64()) continue;
            candidatas.Add(s);
        }
        return candidatas;
    }

    // Puts a window that just opened where it was, and back on its virtual desktop when its pins allow it.
    public bool ColocarAlAbrir(IntPtr h, Sitio guardada, bool moverEscritorio) {
        var sitio = Desplazar(guardada, FuentePantallas());
        bool movida = Colocar(h, sitio);
        bool volvio = true;
        if (moverEscritorio && guardada.Escritorio != Guid.Empty)
            volvio = MoverAEscritorio(h, guardada.Escritorio);
        duenios[Clave(guardada)] = h.ToInt64();
        Principal.Log("Se coloca al abrir: '" + guardada.Titulo + "' -> " + sitio.L + "," + sitio.T + " " + sitio.W + "x" + sitio.H +
            (moverEscritorio && guardada.Escritorio != Guid.Empty && !volvio ? " (no se pudo devolver a su escritorio)" : ""));
        return movida || (moverEscritorio && guardada.Escritorio != Guid.Empty && volvio);
    }
}

// A connected monitor: its hardware identity (the EDID manufacturer and product, such as DELA0B2) and where it is now.
sealed class Pantalla {
    public string Id;      // a second monitor of the same model is told apart by its order from the left, e.g. "MTT1337#2"
    public IntPtr H;
    public RECT R;
}

static class Pantallas {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAY_DEVICE {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MONITORINFOEX {
        public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr hm, ref MONITORINFOEX mi);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string dispositivo, uint indice, ref DISPLAY_DEVICE dd, uint banderas);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint banderas);

    public static List<Pantalla> Leer() {
        var lista = new List<Pantalla>();
        Nat.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate (IntPtr hm, IntPtr hdc, ref RECT r, IntPtr d) {
            lista.Add(new Pantalla { H = hm, R = r, Id = Identidad(hm) });
            return true;
        }, IntPtr.Zero);
        lista.Sort(delegate (Pantalla a, Pantalla b) {
            int c = string.CompareOrdinal(a.Id, b.Id);
            if (c == 0) c = a.R.Left.CompareTo(b.R.Left);
            return c != 0 ? c : a.R.Top.CompareTo(b.R.Top);
        });
        for (int i = 0; i < lista.Count; ) {
            int fin = i;
            while (fin < lista.Count && lista[fin].Id == lista[i].Id) fin++;
            if (fin - i > 1)
                for (int k = i; k < fin; k++) lista[k].Id += "#" + (k - i + 1);
            i = fin;
        }
        return lista;
    }

    static string Identidad(IntPtr hm) {
        var info = new MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)) };
        if (!GetMonitorInfo(hm, ref info)) return "?";
        var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE)) };
        // The device ID reads MONITOR\DELA0B2\{class guid}\0007: the model is the part that survives other cables and ports.
        if (!EnumDisplayDevices(info.szDevice, 0, ref dd, 0) || string.IsNullOrEmpty(dd.DeviceID)) return "?";
        string[] partes = dd.DeviceID.Split('\\');
        return partes.Length > 1 && partes[1].Length > 0 ? partes[1] : "?";
    }

    public static Pantalla De(IntPtr ventana, List<Pantalla> pantallas) {
        IntPtr hm = MonitorFromWindow(ventana, 2);   // MONITOR_DEFAULTTONEAREST
        return pantallas.Find(p => p.H == hm);
    }

    // Which monitors are connected and at what resolution, wherever Windows puts them.
    public static string Firma(List<Pantalla> pantallas) {
        var l = pantallas.ConvertAll(p => p.Id + "@" + (p.R.Right - p.R.Left) + "x" + (p.R.Bottom - p.R.Top));
        l.Sort(StringComparer.Ordinal);
        return string.Join(";", l.ToArray());
    }

    // The signature earlier versions used: coordinates and sizes only.
    public static string FirmaGeometrica(List<Pantalla> pantallas) {
        var l = pantallas.ConvertAll(p => p.R.Left + "," + p.R.Top + "," + (p.R.Right - p.R.Left) + "x" + (p.R.Bottom - p.R.Top));
        l.Sort(StringComparer.Ordinal);
        return string.Join(";", l.ToArray());
    }
}
