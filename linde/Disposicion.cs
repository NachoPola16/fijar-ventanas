using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml;

// Positions of application windows, remembered per monitor arrangement, and saved layouts.
sealed class Disposicion {
    sealed class Sitio {
        public int L, T, W, H;
        public bool Maximizada;
        public bool Minimizada;          // it was minimized the last time it was seen (the user's choice, not ours to undo)
        public WINDOWPLACEMENT Wp;
        public string Exe, Clase, Titulo;
        public uint Pid;
    }

    readonly Dictionary<string, Dictionary<long, Sitio>> memoria = new Dictionary<string, Dictionary<long, Sitio>>();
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
        foreach (IntPtr h in Ventanas(incluir)) {
            var nuevo = Leer(h);
            if (nuevo == null) {              // minimized: keep the last good place, but remember it was minimized
                Sitio previo;
                if (Nat.IsIconic(h) && sitios.TryGetValue(h.ToInt64(), out previo)) previo.Minimizada = true;
                continue;
            }
            Nat.GetWindowThreadProcessId(h, out nuevo.Pid);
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
        foreach (IntPtr h in Ventanas(incluir)) {
            Sitio sitio;
            uint pid;
            Nat.GetWindowThreadProcessId(h, out pid);
            if (!sitios.TryGetValue(h.ToInt64(), out sitio) || sitio.Pid != pid) continue;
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
        if (!File.Exists(ruta)) return -1;
        var doc = new XmlDocument { XmlResolver = null };
        doc.Load(ruta);
        var guardadas = new List<Sitio>();
        foreach (XmlElement grupo in doc.DocumentElement.SelectNodes("monitores")) {
            if (grupo.GetAttribute("firma") != firma) continue;
            foreach (XmlElement nodo in grupo.SelectNodes("ventana")) {
                var n = Array.ConvertAll(nodo.GetAttribute("sitio").Split(','), v => int.Parse(v, CultureInfo.InvariantCulture));
                var s = new Sitio {
                    Exe = nodo.GetAttribute("exe"), Clase = nodo.GetAttribute("clase"), Titulo = nodo.GetAttribute("titulo"),
                    L = n[0], T = n[1], W = n[2], H = n[3], Maximizada = n[4] == 1
                };
                s.Wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
                s.Wp.showCmd = 1;
                s.Wp.rcNormalPosition = new RECT { Left = n[5], Top = n[6], Right = n[7], Bottom = n[8] };
                guardadas.Add(s);
            }
        }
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
                if (Colocar(h, posibles[0])) movidas++;
                guardadas.Remove(posibles[0]);
                abiertas.Remove(h);
            }
        }
        return movidas;
    }
}
