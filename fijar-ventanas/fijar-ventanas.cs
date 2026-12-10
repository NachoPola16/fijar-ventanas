// Residente de bandeja: gestiona anclajes, escritorios y posiciones por monitor.
// Compilación, atajos y comandos de diagnóstico en README.md.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyProduct("Linde")]
[assembly: System.Reflection.AssemblyTitle("Linde")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.0.0")]

[ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IServiceProv { [PreserveSig] int QueryService(ref Guid s, ref Guid r, [MarshalAs(UnmanagedType.Interface)] out object o); }
[ComImport, Guid("1841C6D7-4F9D-42C0-AF41-8747538F10E5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAppViewColl { [PreserveSig] int GetViews(out IntPtr a); [PreserveSig] int GetViewsByZOrder(out IntPtr a); [PreserveSig] int GetViewsByAppUserModelId([MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr a); [PreserveSig] int GetViewForHwnd(IntPtr hwnd, out IntPtr view); }
[ComImport, Guid("4CE81583-1E4C-4632-A621-07A53543148F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPinnedApps { [PreserveSig] int IsAppIdPinned([MarshalAs(UnmanagedType.LPWStr)] string id, out bool p); [PreserveSig] int PinAppID([MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int UnpinAppID([MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int IsViewPinned(IntPtr view, out bool p); [PreserveSig] int PinView(IntPtr view); [PreserveSig] int UnpinView(IntPtr view); }

[StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
[StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
[StructLayout(LayoutKind.Sequential)] struct WINDOWPLACEMENT { public int length, flags, showCmd; public POINT ptMinPosition, ptMaxPosition; public RECT rcNormalPosition; }

static class Nat {
    internal delegate bool EnumWinProc(IntPtr h, IntPtr l);
    internal delegate bool EnumMonProc(IntPtr hm, IntPtr hdc, ref RECT r, IntPtr d);
    [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumWinProc f, IntPtr l);
    [DllImport("user32.dll")] internal static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, EnumMonProc f, IntPtr d);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] internal static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
    [DllImport("user32.dll")] internal static extern bool SetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] internal static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("user32.dll", SetLastError = true)] internal static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] internal static extern bool PostThreadMessage(uint hilo, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] internal static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid g, int flags);
    [DllImport("wtsapi32.dll")] internal static extern bool WTSRegisterSessionNotification(IntPtr h, int flags);
    [DllImport("dwmapi.dll")] internal static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);
}

class Snap { public int L, T, W, H; public bool Zoomed; public WINDOWPLACEMENT Wp; public string Title; }

class Principal : Form {
    const string TituloOculta = "FijarVentanasOculta";
    const uint WM_HOTKEY = 0x312, WM_DISPLAYCHANGE = 0x7E, WM_POWERBROADCAST = 0x218, WM_WTSSESSION_CHANGE = 0x2B1, WM_APP = 0x8000;
    const int IdAtajo = 1;
    const uint ModAlt = 1, ModWin = 8, ModSinRepetir = 0x4000;
    static readonly uint MsgAbrirPanel = Nat.RegisterWindowMessage("FijarVentanas.AbrirPanel.v1");
    static readonly Guid GUID_DISPLAY_STATE = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
    static readonly int[] Pasadas = { 2000, 5000, 10000, 20000 };   // ms tras el evento en los que se recoloca

    IAppViewColl views; IPinnedApps pins;
    bool comFallo = false;   // un ciclo con el COM roto (p. ej. el Explorador se reinicio): no se olvida nada
    readonly uint msgTaskbarCreated = Nat.RegisterWindowMessage("TaskbarCreated");
    readonly Dictionary<string, Dictionary<long, Snap>> snaps = new Dictionary<string, Dictionary<long, Snap>>();
    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer();
    string firmaVista = ""; DateTime firmaDesde = DateTime.Now;
    bool congelado = false;
    bool apagadas = false;                       // las pantallas estan apagadas (hasta el aviso de encendido o el desbloqueo)
    Escritorios escritorios;
    GestorReglas gestor;
    Bandeja bandeja;
    bool atajoRegistrado;
    Ajustes ajustes;
    IntPtr ventanaUltimoAtajo;
    int instanteUltimoAtajo;
    bool ultimoAtajoWin32;
    readonly uint msgAtajo = Nat.RegisterWindowMessage("FijarVentanas.Atajo.v1");
    readonly uint msgAnterior = Nat.RegisterWindowMessage("FijarVentanas.Alternar.v1");
    readonly uint msgAnclar = Nat.RegisterWindowMessage("FijarVentanas.Alternar.v2");
    readonly uint msgConsultar = Nat.RegisterWindowMessage("FijarVentanas.Consultar.v1");
    readonly uint msgRespuesta = Nat.RegisterWindowMessage("FijarVentanas.Respuesta.v1");
    readonly DateTime inicio = DateTime.Now;
    int pasadaSiguiente = -1; DateTime eventoEn = DateTime.MinValue; string motivo = "";
    static readonly string LogPath = Rutas.Log;

    public static void Log(string m) {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + m + "\r\n", Encoding.UTF8);
        } catch (Exception) { }
    }

    public Principal() {
        Text = TituloOculta; ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.None; Opacity = 0;
        var h = Handle;   // fuerza la creacion de la ventana oculta que recibe los avisos
        Guid g = GUID_DISPLAY_STATE;
        Nat.RegisterPowerSettingNotification(h, ref g, 0);
        Nat.WTSRegisterSessionNotification(h, 0);
        InitCom();
        escritorios = new Escritorios();
        gestor = new GestorReglas(escritorios, ConsultarAnclaje, CambiarAnclaje);
        ajustes = Ajustes.Cargar(Rutas.Ajustes);
        bandeja = new Bandeja(gestor, escritorios, ajustes, GuardarAjustes);
        AplicarAjustes();
        tick.Interval = 250; tick.Tick += delegate { Ciclo(); }; tick.Start();
        Log("Arrancado. Monitores: " + Firma() + ". COM " + (pins != null ? "ok" : "NO disponible"));
    }
    void GuardarAjustes(Ajustes nuevos) {
        nuevos.Guardar(Rutas.Ajustes);   // if this throws, nothing changes
        ajustes.Atajo = nuevos.Atajo;
        ajustes.Orden = nuevos.Orden;
        ajustes.Monitores = nuevos.Monitores;
        AplicarAjustes();
    }

    void AplicarAjustes() {
        escritorios.RecordarOrden = ajustes.Orden;
        if (!ajustes.Monitores) { pasadaSiguiente = -1; congelado = apagadas; }
        if (ajustes.Atajo && !atajoRegistrado) {
            atajoRegistrado = Nat.RegisterHotKey(Handle, IdAtajo, ModWin | ModAlt | ModSinRepetir, (uint)Keys.A);
            if (!atajoRegistrado)
                Log("Win+Alt+A no disponible para el registro global (Win32 " + Marshal.GetLastWin32Error() +
                    "). El cliente pin-ventana sigue disponible para asignarlo externamente.");
        } else if (!ajustes.Atajo && atajoRegistrado) {
            Nat.UnregisterHotKey(Handle, IdAtajo);
            atajoRegistrado = false;
        }
    }
    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }

    void InitCom() {
        try {
            var sp = (IServiceProv)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2F03A33-21F5-47FA-B4BB-156362A2F239")));
            object o1, o2; Guid sv = new Guid("1841C6D7-4F9D-42C0-AF41-8747538F10E5"), iv = sv, sp2 = new Guid("B5A399E7-1C87-46B8-88E9-FC5747B171BD"), ip = new Guid("4CE81583-1E4C-4632-A621-07A53543148F");
            if (sp.QueryService(ref sv, ref iv, out o1) != 0 || sp.QueryService(ref sp2, ref ip, out o2) != 0) { views = null; pins = null; return; }
            views = (IAppViewColl)o1; pins = (IPinnedApps)o2;
        } catch (Exception) { views = null; pins = null; }
    }
    // HRESULT de "el servidor COM ya no esta" (Explorador reiniciado): hay que volver a pedir los objetos
    static bool ComMuerto(int hr) { uint u = (uint)hr; return u == 0x80010108 || u == 0x800706BA || u == 0x800706BE || u == 0x80010012 || u == 0x800706B5 || u == 0x80040201; }
    bool? AnclajeNativo(IntPtr h, bool? nuevo) {
        IntPtr view = IntPtr.Zero;
        try {
            if (pins == null) InitCom();
            if (pins == null) return null;
            int hr = views.GetViewForHwnd(h, out view);
            if (hr >= 0 && view != IntPtr.Zero) {
                bool actual;
                hr = pins.IsViewPinned(view, out actual);
                if (hr >= 0) {
                    if (!nuevo.HasValue || actual == nuevo.Value) return actual;
                    hr = nuevo.Value ? pins.PinView(view) : pins.UnpinView(view);
                    if (hr >= 0) return nuevo;
                }
            }
            if (ComMuerto(hr)) { pins = null; comFallo = true; }
        } catch (COMException) { pins = null; comFallo = true; }
        finally { if (view != IntPtr.Zero) Marshal.Release(view); }
        return null;
    }
    bool? ConsultarAnclaje(IntPtr h) { return AnclajeNativo(h, null); }
    bool CambiarAnclaje(IntPtr h, bool valor) { return AnclajeNativo(h, valor) == valor; }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            if (atajoRegistrado && IsHandleCreated) Nat.UnregisterHotKey(Handle, IdAtajo);
            tick.Dispose();
            if (bandeja != null) bandeja.Dispose();
            if (escritorios != null) escritorios.Dispose();
        }
        base.Dispose(disposing);
    }

    // Firma de los monitores conectados: se apunta y se restaura por configuracion
    static string Firma() {
        var l = new List<string>();
        Nat.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate (IntPtr hm, IntPtr hdc, ref RECT r, IntPtr d) {
            l.Add(r.Left + "," + r.Top + "," + (r.Right - r.Left) + "x" + (r.Bottom - r.Top)); return true; }, IntPtr.Zero);
        l.Sort(StringComparer.Ordinal);
        return string.Join(";", l.ToArray());
    }

    static bool Candidata(IntPtr h) {
        if (!Nat.IsWindowVisible(h) || Nat.GetWindow(h, 4) != IntPtr.Zero) return false;
        if ((Nat.GetWindowLong(h, -20) & 0x80) != 0) return false;
        int cloaked; Nat.DwmGetWindowAttribute(h, 14, out cloaked, 4); if (cloaked != 0) return false;
        var c = new StringBuilder(64); Nat.GetClassName(h, c, 64); string cn = c.ToString();
        if (cn == "Shell_TrayWnd" || cn == "Shell_SecondaryTrayWnd" || cn == "Progman" || cn == "WorkerW") return false;
        var t = new StringBuilder(8); if (Nat.GetWindowText(h, t, 8) == 0) return false;
        return true;
    }
    static string Titulo(IntPtr h) { var t = new StringBuilder(80); Nat.GetWindowText(h, t, 80); return t.ToString(); }

    void Ciclo() {
        try {
            if (!apagadas) gestor.Ciclo();
            var activas = gestor.Activas;
            escritorios.Ciclo(activas, congelado);
            // 1) secuencia de recolocacion tras un evento
            if (pasadaSiguiente >= 0) {
                if ((DateTime.Now - eventoEn).TotalMilliseconds >= Pasadas[pasadaSiguiente]) {
                    Restaurar(motivo + " pasada " + (pasadaSiguiente + 1));
                    pasadaSiguiente++;
                    // si las pantallas siguen apagadas (los cambios de monitor al apagar tambien arrancan la secuencia) NO se descongela:
                    // apuntar ahora guardaria las posiciones ya desordenadas por Windows como "buenas"
                    if (pasadaSiguiente >= Pasadas.Length) { pasadaSiguiente = -1; congelado = apagadas; firmaDesde = DateTime.Now; Log(apagadas ? "Fin de la recolocacion; pantallas apagadas: sigue congelado." : "Fin de la recolocacion; se vuelve a apuntar."); }
                }
                return;
            }
            // 2) apuntar posiciones (cada 2 s aprox: este timer va a 0,25 s)
            if (++cuenta % 8 != 0) return;
            if (congelado) return;
            if (pins == null) { InitCom(); if (pins == null) return; }
            string firma = Firma();
            if (firma != firmaVista) { firmaVista = firma; firmaDesde = DateTime.Now; Log("Monitores: " + firma); }
            if ((DateTime.Now - firmaDesde).TotalSeconds < 5) return;   // la configuracion acaba de cambiar: esperar
            Dictionary<long, Snap> d;
            if (!snaps.TryGetValue(firma, out d)) { d = new Dictionary<long, Snap>(); snaps[firma] = d; }
            var vivas = new HashSet<long>(); comFallo = false;
            Nat.EnumWindows(delegate (IntPtr h, IntPtr l) {
                if (!Candidata(h) || Nat.IsIconic(h) || !activas.Contains(h)) return true;
                RECT r; if (!Nat.GetWindowRect(h, out r)) return true;
                int w = r.Right - r.Left, hh = r.Bottom - r.Top; if (w <= 0 || hh <= 0) return true;
                long k = h.ToInt64(); vivas.Add(k);
                Snap s; bool nueva = !d.TryGetValue(k, out s); if (nueva) { s = new Snap(); d[k] = s; }
                bool zoomed = Nat.IsZoomed(h);
                if (nueva || s.L != r.Left || s.T != r.Top || s.W != w || s.H != hh || s.Zoomed != zoomed) {
                    s.L = r.Left; s.T = r.Top; s.W = w; s.H = hh; s.Zoomed = zoomed; s.Title = Titulo(h);
                    s.Wp = new WINDOWPLACEMENT(); s.Wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)); Nat.GetWindowPlacement(h, ref s.Wp);
                    if (nueva) Log("Anclada, se apunta: '" + s.Title + "' en " + r.Left + "," + r.Top + " " + w + "x" + hh);
                }
                return true;
            }, IntPtr.Zero);
            if (comFallo) { Log("COM sin respuesta (Explorador reiniciado?): no se olvida nada, se reintenta"); return; }
            // las que ya no estan ancladas (o cerradas) se olvidan en todas las configuraciones.
            // Una ventana anclada que solo esta oculta, minimizada o sin titulo un momento NO se olvida (perderia su sitio bueno)
            foreach (var par in snaps) {
                var olvidar = new List<long>();
                foreach (var k in par.Value.Keys) {
                    if (vivas.Contains(k)) continue;
                    var hk = new IntPtr(k);
                    if (!Nat.IsWindow(hk)) olvidar.Add(k);
                    else if (par.Key == firma && !activas.Contains(hk) && ConsultarAnclaje(hk) == false && !comFallo) olvidar.Add(k);
                }
                foreach (var k in olvidar) { Log("Ya no anclada o cerrada, se olvida: '" + par.Value[k].Title + "'"); par.Value.Remove(k); }
            }
        } catch (Exception ex) { Log("Error en el ciclo: " + ex.Message); }
    }
    int cuenta = 0;

    void Restaurar(string porque) {
        string firma = Firma();
        Dictionary<long, Snap> d;
        if (!snaps.TryGetValue(firma, out d) || d.Count == 0) { Log("[" + porque + "] sin posiciones guardadas para estos monitores: " + firma); return; }
        if (pins == null) InitCom();
        var activas = gestor.Activas;
        int movidas = 0;
        foreach (var k in new List<long>(d.Keys)) {
            var h = new IntPtr(k); var s = d[k];
            if (!Nat.IsWindow(h)) { d.Remove(k); continue; }
            if (!activas.Contains(h) || !escritorios.EnActual(h)) continue;
            if (Nat.IsIconic(h)) continue;
            RECT r; if (!Nat.GetWindowRect(h, out r)) continue;
            int w = r.Right - r.Left, hh = r.Bottom - r.Top;
            bool zoomed = Nat.IsZoomed(h);
            if (s.Zoomed) {
                if (zoomed && Math.Abs(r.Left - s.L) + Math.Abs(r.Top - s.T) <= 4) continue;
                var wp = s.Wp; Nat.SetWindowPlacement(h, ref wp);
            } else {
                if (!zoomed && Math.Abs(r.Left - s.L) + Math.Abs(r.Top - s.T) + Math.Abs(w - s.W) + Math.Abs(hh - s.H) <= 4) continue;
                if (zoomed) Nat.ShowWindow(h, 4);   // SW_SHOWNOACTIVATE
                Nat.SetWindowPos(h, IntPtr.Zero, s.L, s.T, s.W, s.H, 0x0004 | 0x0010);   // sin cambiar el orden ni activar
            }
            movidas++;
            Log("[" + porque + "] recoloca '" + s.Title + "': " + r.Left + "," + r.Top + " " + w + "x" + hh + " -> " + s.L + "," + s.T + " " + s.W + "x" + s.H);
        }
        if (movidas == 0) Log("[" + porque + "] todo en su sitio (" + d.Count + " ancladas)");
        escritorios.RestaurarOrden(activas);
    }

    void Evento(string porque, bool encender) {
        if (!encender) { apagadas = true; congelado = true; pasadaSiguiente = -1; Log("Evento: " + porque + " -> se congela el apuntado"); return; }
        // los cambios de monitor con las pantallas apagadas no recolocan nada: se espera al aviso de encendido
        if (apagadas && porque == "cambio de monitores") { congelado = true; return; }
        apagadas = false;
        if (!ajustes.Monitores) { congelado = false; pasadaSiguiente = -1; firmaDesde = DateTime.Now; return; }
        congelado = true; motivo = porque; eventoEn = DateTime.Now; pasadaSiguiente = 0;
        Log("Evento: " + porque + " -> recolocacion en " + string.Join("/", Array.ConvertAll(Pasadas, delegate (int x) { return (x / 1000).ToString(); })) + " s");
    }

    int AlternarConAtajo(IntPtr h, bool win32) {
        // Also covers the pin-ventana client when Win+Alt+A is mapped externally.
        if (!ajustes.Atajo) return 0;
        int ahora = Environment.TickCount;
        int transcurrido = unchecked(ahora - instanteUltimoAtajo);
        // PowerToys and RegisterHotKey can react to the same press.
        if (h != IntPtr.Zero && h == ventanaUltimoAtajo && win32 != ultimoAtajoWin32 &&
            transcurrido >= 0 && transcurrido < 350) return 0;
        int resultado = gestor.Alternar(h, false);
        if (resultado == 0) {
            ventanaUltimoAtajo = h;
            instanteUltimoAtajo = ahora;
            ultimoAtajoWin32 = win32;
        }
        return resultado;
    }

    protected override void WndProc(ref Message m) {
        try {
            if (m.Msg != 0 && m.Msg == MsgAbrirPanel && bandeja != null) {
                bandeja.Abrir();
                return;
            }
            if (m.Msg == WM_HOTKEY && m.WParam == new IntPtr(IdAtajo) && gestor != null) {
                var ventana = Nat.GetAncestor(Nat.GetForegroundWindow(), 2);
                int resultado = AlternarConAtajo(ventana, true);
                if (resultado != 0) Log("Win+Alt+A: no se pudo alternar la ventana (código " + resultado + ").");
                return;
            }
            if (m.Msg != 0 && (m.Msg == msgAnclar || m.Msg == msgConsultar || m.Msg == msgAtajo || m.Msg == msgAnterior) && gestor != null) {
                int resultado = 9;
                try {
                    resultado = m.Msg == msgAtajo || m.Msg == msgAnterior ? AlternarConAtajo(m.WParam, false)
                                                 : gestor.Alternar(m.WParam, m.Msg == msgConsultar);
                }
                catch (Exception ex) { Log("Error al cambiar el anclaje: " + ex.Message); }
                Nat.PostThreadMessage(unchecked((uint)m.LParam.ToInt64()), msgRespuesta, new IntPtr(resultado), IntPtr.Zero);
                return;
            }
            if (m.Msg == msgTaskbarCreated && msgTaskbarCreated != 0) { pins = null; views = null; if (escritorios != null) escritorios.Reiniciar(); Log("El Explorador se ha reiniciado (TaskbarCreated): se vuelve a pedir el COM"); }
            else if (m.Msg == WM_DISPLAYCHANGE) Evento("cambio de monitores", true);
            else if (m.Msg == WM_WTSSESSION_CHANGE && m.WParam.ToInt32() == 8) Evento("sesion desbloqueada", true);
            else if (m.Msg == WM_POWERBROADCAST && m.WParam.ToInt64() == 0x8013) {
                var g = (Guid)Marshal.PtrToStructure(m.LParam, typeof(Guid));
                if (g == GUID_DISPLAY_STATE) {
                    int estado = Marshal.ReadByte(m.LParam, 20);   // 0 apagada, 1 encendida, 2 atenuada
                    if (estado == 0) Evento("pantallas apagadas", false);
                    // Windows manda un aviso inicial al registrarse: no cuenta como despertar
                    else if (estado == 1 && (DateTime.Now - inicio).TotalSeconds > 5) Evento("pantallas encendidas", true);
                }
            }
            else if (m.Msg == WM_APP + 1) Evento("simulacion: apagar", false);
            else if (m.Msg == WM_APP + 2) Evento("simulacion: encender", true);
            else if (m.Msg == WM_APP + 3) Application.Exit();
        } catch (Exception ex) { Log("Error en WndProc: " + ex.Message); }
        base.WndProc(ref m);
    }

    public static IntPtr Oculta() { return Nat.FindWindow(null, TituloOculta); }

    static bool AbrirEnInstanciaExistente() {
        var espera = Stopwatch.StartNew();
        var ventana = Oculta();
        while (ventana == IntPtr.Zero && espera.ElapsedMilliseconds < 3000) {
            Thread.Sleep(50);
            ventana = Oculta();
        }
        if (ventana == IntPtr.Zero) {
            MessageBox.Show("Linde ya está iniciándose. Inténtalo de nuevo en unos segundos.",
                "Linde", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
        uint pid;
        Nat.GetWindowThreadProcessId(ventana, out pid);
        string ruta;
        try {
            using (var proceso = Process.GetProcessById((int)pid))
                ruta = proceso.MainModule.FileName;
        } catch (Exception ex) {
            Log("No se pudo identificar la instancia activa: " + ex.Message);
            MessageBox.Show("Linde ya está en marcha. Usa su icono junto al reloj de Windows.",
                "Linde", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        if (!string.Equals(ruta, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) {
            MessageBox.Show("Ya se está ejecutando otra copia de Linde. Para abrir esta copia, usa «Salir» en el icono de la bandeja de Windows.",
                "Linde", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        Nat.AllowSetForegroundWindow(pid);
        if (Nat.PostMessage(ventana, MsgAbrirPanel, IntPtr.Zero, IntPtr.Zero)) return true;
        MessageBox.Show("No se pudo abrir el panel. Usa el icono de Linde junto al reloj de Windows.",
            "Linde", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return false;
    }

    [STAThread]
    static int Main(string[] a) {
        try { Nat.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (Exception) { }
        string opcion = a.Length == 0 ? "--panel" : a[0];
        if (opcion == "--simular" || opcion == "--salir") {
            IntPtr h = Oculta();
            if (h == IntPtr.Zero) return 2;
            if (opcion == "--salir") return Nat.PostMessage(h, WM_APP + 3, IntPtr.Zero, IntPtr.Zero) ? 0 : 2;
            string evento = a.Length > 1 ? a[1] : "";
            if (evento == "apagar") return Nat.PostMessage(h, WM_APP + 1, IntPtr.Zero, IntPtr.Zero) ? 0 : 2;
            if (evento == "encender") return Nat.PostMessage(h, WM_APP + 2, IntPtr.Zero, IntPtr.Zero) ? 0 : 2;
            return 3;
        }
        if (opcion != "--panel" && opcion != "--bandeja") return 3;

        bool nuevo;
        using (var mutex = new Mutex(true, "Local\\FijarVentanas", out nuevo)) {
            if (!nuevo) return opcion == "--bandeja" || AbrirEnInstanciaExistente() ? 0 : 1;
            try { if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 300000) File.Delete(LogPath); } catch (Exception) { }
            Application.EnableVisualStyles();
            try {
                Rutas.Preparar();
                using (var principal = new Principal()) {
                    if (opcion == "--panel") principal.BeginInvoke(new Action(principal.bandeja.Abrir));
                    Application.Run(principal);
                }
            } catch (Exception ex) {
                Log("No se pudo abrir Linde: " + ex);
                if (opcion == "--panel") {
                    MessageBox.Show("No se pudo abrir Linde. Si usas la edición portable, extrae el ZIP en una carpeta donde puedas guardar archivos. Registro: " + LogPath + ".",
                        "Linde", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 9;
            }
        }
        return 0;
    }
}
