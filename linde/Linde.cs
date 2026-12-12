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
[assembly: System.Reflection.AssemblyFileVersion("1.4.0.0")]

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
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("dwmapi.dll")] internal static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);
    internal delegate void WinEventProc(IntPtr hook, uint type, IntPtr hwnd, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] internal static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventProc callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] internal static extern bool UnhookWinEvent(IntPtr hook);
}

class Principal : Form {
    const string TituloOculta = "LindeOculta";
    const uint WM_HOTKEY = 0x312, WM_DISPLAYCHANGE = 0x7E, WM_POWERBROADCAST = 0x218, WM_WTSSESSION_CHANGE = 0x2B1, WM_APP = 0x8000;
    const int IdAtajo = 1;
    const uint ModAlt = 1, ModWin = 8, ModSinRepetir = 0x4000;
    static readonly uint MsgAbrirPanel = Nat.RegisterWindowMessage("Linde.AbrirPanel.v1");
    static readonly Guid GUID_DISPLAY_STATE = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
    static readonly int[] Pasadas = { 2000, 5000, 10000, 20000 };   // ms tras el evento en los que se recoloca

    IAppViewColl views; IPinnedApps pins;
    readonly uint msgTaskbarCreated = Nat.RegisterWindowMessage("TaskbarCreated");
    readonly Disposicion disposicion = new Disposicion();
    readonly System.Windows.Forms.Timer vigia = new System.Windows.Forms.Timer();
    AtajoEscritorios atajoEscritorios;
    Guid escritorioVisto;
    volatile bool hayLimitadas;     // read from the keyboard hook thread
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
    readonly uint msgAtajo = Nat.RegisterWindowMessage("Linde.Atajo.v1");
    readonly uint msgAnterior = Nat.RegisterWindowMessage("Linde.Alternar.v1");
    readonly uint msgAnclar = Nat.RegisterWindowMessage("Linde.Alternar.v2");
    readonly uint msgConsultar = Nat.RegisterWindowMessage("Linde.Consultar.v1");
    readonly uint msgRespuesta = Nat.RegisterWindowMessage("Linde.Respuesta.v1");
    readonly Nat.WinEventProc eventoMinimizar;
    IntPtr hookMinimizar;
    // Windows that just appeared, waiting for their title and their final place.
    sealed class Colocacion {
        public IntPtr H;
        public DateTime Cuando;
        public int Intento;                       // 0 first look, 1 confirmation once the app has finished
        public Disposicion.Sitio Elegida;
    }
    readonly List<Colocacion> cola = new List<Colocacion>();
    readonly HashSet<string> atendidas = new HashSet<string>();   // placed, asked or left alone this session
    bool colocando;                                          // a question dialog is open
    bool comprobando;                                        // a release check or download is running
    readonly Nat.WinEventProc eventoMostrar;
    IntPtr hookMostrar;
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
        disposicion.EscritorioDe = escritorios.De;
        disposicion.MoverAEscritorio = escritorios.Mover;
        disposicion.MoverEscritorio = delegate(IntPtr ventana) { return gestor == null || !gestor.Activas.Contains(ventana); };
        ajustes = Ajustes.Cargar(Rutas.Ajustes);
        InicioWindows.Actualizar();
        bandeja = new Bandeja(gestor, escritorios, ajustes, GuardarAjustes);
        bandeja.Disposicion(GuardarDisposicion, RestaurarDisposicion);
        bandeja.Actualizaciones(BuscarActualizaciones);
        AplicarAjustes();
        tick.Interval = 250; tick.Tick += delegate { Ciclo(); }; tick.Start();
        // Reacts to a desktop change made with the mouse, Task View or a gesture without waiting for the next pass.
        vigia.Interval = 30; vigia.Tick += delegate { Vigilar(); }; vigia.Start();
        atajoEscritorios = new AtajoEscritorios(InterceptarCambio);
        eventoMinimizar = AlMinimizar;
        hookMinimizar = Nat.SetWinEventHook(0x16, 0x16, IntPtr.Zero, eventoMinimizar, 0, 0, 2);   // EVENT_SYSTEM_MINIMIZESTART
        eventoMostrar = AlMostrar;
        hookMostrar = Nat.SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, eventoMostrar, 0, 0, 2);    // EVENT_OBJECT_SHOW
        Log("Arrancado. Monitores: " + Firma() + ". COM " + (pins != null ? "ok" : "NO disponible"));
        ComprobarActualizacionesAlArrancar();
    }
    void GuardarAjustes(Ajustes nuevos) {
        bool inicioAnterior = ajustes.Inicio;
        if (nuevos.Inicio != inicioAnterior && InicioWindows.Establecer(nuevos.Inicio) != nuevos.Inicio)
            throw new InvalidOperationException("Windows no ha permitido cambiar el inicio con Windows.");
        try { nuevos.Guardar(Rutas.Ajustes); }   // if this throws, nothing changes
        catch { if (nuevos.Inicio != inicioAnterior) InicioWindows.Establecer(inicioAnterior); throw; }
        ajustes.Inicio = nuevos.Inicio;
        ajustes.Atajo = nuevos.Atajo;
        ajustes.Orden = nuevos.Orden;
        ajustes.Monitores = nuevos.Monitores;
        ajustes.Colocar = nuevos.Colocar;
        ajustes.Todas = nuevos.Todas;
        AplicarAjustes();
    }

    void AplicarAjustes() {
        escritorios.RecordarOrden = ajustes.Orden;
        if (!ajustes.Monitores) { pasadaSiguiente = -1; congelado = apagadas; }
        if (ajustes.Atajo && !atajoRegistrado) {
            atajoRegistrado = Nat.RegisterHotKey(Handle, IdAtajo, ModWin | ModAlt | ModSinRepetir, (uint)Keys.A);
            if (!atajoRegistrado)
                Log("Win+Alt+A no disponible para el registro global (Win32 " + Marshal.GetLastWin32Error() +
                    "). El cliente linde-pin sigue disponible para asignarlo externamente.");
        } else if (!ajustes.Atajo && atajoRegistrado) {
            Nat.UnregisterHotKey(Handle, IdAtajo);
            atajoRegistrado = false;
        }
    }
    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }

    // Leaves a trace of who minimizes a followed window, to tell Windows from another layout manager.
    void AlMinimizar(IntPtr hook, uint tipo, IntPtr ventana, int objeto, int hijo, uint hilo, uint momento) {
        try {
            if (objeto != 0 || gestor == null || !gestor.Activas.Contains(ventana)) return;
            var texto = new StringBuilder(256);
            Nat.GetWindowText(ventana, texto, texto.Capacity);
            string primerPlano = "?";
            uint pid;
            Nat.GetWindowThreadProcessId(Nat.GetForegroundWindow(), out pid);
            try { primerPlano = Process.GetProcessById((int)pid).ProcessName; } catch (Exception) { }
            Log("Se minimiza '" + texto + "' (pantallas apagadas: " + (apagadas ? "si" : "no") +
                ", recolocando: " + (pasadaSiguiente >= 0 ? "si" : "no") + ", primer plano: " + primerPlano + ")");
        } catch (Exception) { }
    }

    // A window appeared: it may be an app reopening, and the saved layout says where it was.
    void AlMostrar(IntPtr hook, uint tipo, IntPtr ventana, int objeto, int hijo, uint hilo, uint momento) {
        try {
            if (objeto != 0 || hijo != 0 || ajustes == null || !ajustes.Colocar) return;
            if (ventana == IntPtr.Zero || ventana == Handle || atendidas.Contains(Clave(ventana))) return;
            if (cola.Exists(delegate(Colocacion c) { return c.H == ventana; })) return;
            cola.Add(new Colocacion { H = ventana, Cuando = DateTime.Now.AddMilliseconds(700) });
        } catch (Exception ex) { Log("Error al anotar una ventana mostrada: " + ex.Message); }
    }

    void ColocarPendientes() {
        if (congelado) { cola.Clear(); return; }
        if (colocando || cola.Count == 0) return;
        colocando = true;
        try {
            var ahora = DateTime.Now;
            for (int i = 0; i < cola.Count; ) {
                var c = cola[i];
                if (c.Cuando > ahora) { i++; continue; }
                cola.RemoveAt(i);
                IntentarColocar(c);
            }
        } catch (Exception ex) { Log("Error al colocar una ventana al abrirse: " + ex.Message); }
        finally { colocando = false; }
    }

    void IntentarColocar(Colocacion c) {
        IntPtr h = c.H;
        if (!Nat.IsWindow(h)) return;
        string atender = Clave(h);
        if (!Disposicion.Elegible(h)) {
            // Still being built (no title yet), or hidden by its own app: one more look shortly.
            if (c.Intento == 0 && !Nat.IsIconic(h)) {
                cola.Add(new Colocacion { H = h, Cuando = DateTime.Now.AddMilliseconds(2500), Intento = 1 });
                return;
            }
            atendidas.Add(atender);
            return;
        }
        bool anclada = gestor.Activas.Contains(h);
        if (c.Intento == 1) {
            // Only insist if the user is not working in that window.
            if (!PrimerPlano(h) && c.Elegida != null) disposicion.ColocarAlAbrir(h, c.Elegida, !anclada);
            atendidas.Add(atender);
            return;
        }
        var candidatas = disposicion.Candidatas(Rutas.Disposicion, Firma(), h);
        if (candidatas.Count == 0) { atendidas.Add(atender); return; }
        var elegida = candidatas[0];
        if (candidatas.Count > 1) {
            int indice = PanelAnclajes.PreguntarSitio(candidatas, NombreEscritorio);
            if (indice < 0) {
                atendidas.Add(atender);
                Log("Ventana ambigua: se deja donde se abrió ('" + elegida.Titulo + "')");
                return;
            }
            elegida = candidatas[indice];
        }
        disposicion.ColocarAlAbrir(h, elegida, !anclada);
        // Apps such as VS Code set their own geometry a moment after showing: check once more when nobody is using it.
        if (!PrimerPlano(h))
            cola.Add(new Colocacion { H = h, Cuando = DateTime.Now.AddMilliseconds(2500), Intento = 1, Elegida = elegida });
        else
            atendidas.Add(atender);
    }

    static string Clave(IntPtr h) {
        uint pid;
        Nat.GetWindowThreadProcessId(h, out pid);
        return pid + ":" + h.ToInt64();
    }

    static bool PrimerPlano(IntPtr h) {
        IntPtr foco = Nat.GetForegroundWindow();
        return foco == h || (foco != IntPtr.Zero && Nat.GetAncestor(foco, 2) == h);
    }

    string NombreEscritorio(Guid id) {
        try {
            string nombre;
            return escritorios.Lista().TryGetValue(id, out nombre) ? nombre : "un escritorio que ya no existe";
        } catch (Exception) { return "su escritorio"; }
    }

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
            if (ComMuerto(hr)) { pins = null; }
        } catch (COMException) { pins = null; }
        finally { if (view != IntPtr.Zero) Marshal.Release(view); }
        return null;
    }
    bool? ConsultarAnclaje(IntPtr h) { return AnclajeNativo(h, null); }
    bool CambiarAnclaje(IntPtr h, bool valor) { return AnclajeNativo(h, valor) == valor; }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            if (atajoRegistrado && IsHandleCreated) Nat.UnregisterHotKey(Handle, IdAtajo);
            tick.Dispose();
            vigia.Dispose();
            if (hookMinimizar != IntPtr.Zero) Nat.UnhookWinEvent(hookMinimizar);
            if (hookMostrar != IntPtr.Zero) Nat.UnhookWinEvent(hookMostrar);
            if (atajoEscritorios != null) atajoEscritorios.Dispose();
            if (gestor != null) gestor.Soltar();
            if (bandeja != null) bandeja.Dispose();
            if (escritorios != null) escritorios.Dispose();
        }
        base.Dispose(disposing);
    }

    // Firma de los monitores conectados (por identidad, no por coordenadas): se apunta y se restaura por configuracion
    static string Firma() { return Pantallas.Firma(Pantallas.Leer()); }

    bool InterceptarCambio(int direccion) {
        if (!hayLimitadas) return false;
        BeginInvoke(new Action(delegate {
            try { gestor.Anticipar(escritorios.Vecino(direccion)); }
            catch (Exception ex) { Log("Error al anticipar el cambio de escritorio: " + ex.Message); }
            finally { AtajoEscritorios.Reenviar(direccion); }
        }));
        return true;
    }

    void Vigilar() {
        try {
            if (gestor.HayLimitadas) {
                Guid actual = escritorios.Actual();
                if (actual != Guid.Empty && actual != escritorioVisto) {
                    escritorioVisto = actual;
                    gestor.Reaplicar();
                }
            }
            // Puts the remembered window order back as soon as the new desktop is on screen.
            escritorios.Seguir(gestor.Activas);
        } catch (Exception ex) { Log("Error al seguir el escritorio: " + ex.Message); }
    }

    // Which windows have their position recorded and recovered.
    Func<IntPtr, bool> Seguidas() {
        if (ajustes.Todas) return delegate { return true; };
        var activas = gestor.Activas;
        return activas.Contains;
    }

    void Ciclo() {
        try {
            gestor.Ciclo();
            hayLimitadas = gestor.HayLimitadas;
            escritorios.Ciclo(gestor.Activas, congelado);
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
            // 2) colocar las ventanas que acaban de abrirse, donde la disposicion guardada las recuerda
            ColocarPendientes();
            // 3) apuntar posiciones (cada 2 s aprox: este timer va a 0,25 s)
            if (++cuenta % 8 != 0) return;
            if (congelado) return;
            var pantallas = Pantallas.Leer();
            string firma = Pantallas.Firma(pantallas), geometria = Pantallas.FirmaGeometrica(pantallas);
            if (firma + "|" + geometria != firmaVista) {
                firmaVista = firma + "|" + geometria; firmaDesde = DateTime.Now;
                Log("Monitores: " + firma + " [" + geometria + "]");
            }
            if ((DateTime.Now - firmaDesde).TotalSeconds < 5) return;   // la configuracion acaba de cambiar: esperar
            disposicion.Apuntar(firma, Seguidas());
        } catch (Exception ex) { Log("Error en el ciclo: " + ex); }
    }
    int cuenta = 0;

    void Restaurar(string porque) {
        string firma = Firma();
        int movidas = disposicion.Restaurar(firma, Seguidas(), porque);
        if (movidas < 0) { Log("[" + porque + "] sin posiciones guardadas para estos monitores: " + firma); return; }
        if (movidas == 0) Log("[" + porque + "] todo en su sitio");
        escritorios.RestaurarOrden(gestor.Activas);
    }

    public string GuardarDisposicion() {
        int total = disposicion.Guardar(Rutas.Disposicion, Firma());
        Log("Disposicion guardada: " + total + " ventanas.");
        return "Disposición guardada: " + total + " ventanas.";
    }

    public string RestaurarDisposicion() {
        int movidas = disposicion.RestaurarGuardada(Rutas.Disposicion, Firma());
        Log("Disposicion restaurada: " + movidas + " ventanas movidas.");
        return movidas < 0 ? "No hay una disposición guardada para estos monitores." : "Ventanas recolocadas: " + movidas + ".";
    }

    // One check a day, off the UI thread and after the start has settled.
    void ComprobarActualizacionesAlArrancar() {
        try {
            string hoy = DateTime.Now.ToString("yyyy-MM-dd");
            if (File.Exists(Rutas.Comprobacion) && File.ReadAllText(Rutas.Comprobacion).Trim() == hoy) return;
            File.WriteAllText(Rutas.Comprobacion, hoy);
        } catch (Exception) { }
        var espera = new Thread(delegate() {
            Thread.Sleep(5000);   // the saved layout and the anchored windows come first
            try { BeginInvoke(new Action(delegate { BuscarActualizaciones(false); })); } catch (Exception) { }
        });
        espera.IsBackground = true;
        espera.Start();
    }

    public void BuscarActualizaciones() { BuscarActualizaciones(true); }

    // manual: the person asked from the tray, so an answer is due even when there is nothing to say.
    void BuscarActualizaciones(bool manual) {
        if (comprobando) return;
        comprobando = true;
        var hilo = new Thread(delegate() {
            var resultado = Actualizaciones.Comprobar(Actualizaciones.VersionActual());
            try { BeginInvoke(new Action(delegate { TerminadaLaBusqueda(resultado, manual); })); } catch (Exception) { }
        });
        hilo.IsBackground = true;
        hilo.Start();
    }

    void TerminadaLaBusqueda(Actualizaciones.Resultado resultado, bool manual) {
        comprobando = false;
        if (resultado.Fallo != null) {
            Log("Actualizaciones: " + resultado.Fallo);
            if (manual) bandeja.Aviso("No se pudo comprobar: " + resultado.Fallo);
            return;
        }
        if (resultado.Nueva == null) {
            Log("Actualizaciones: ya está la última versión (" + resultado.VersionActual + ").");
            if (manual) bandeja.Aviso("Ya tienes la última versión (" + resultado.VersionActual + ").");
            return;
        }
        Log("Actualizaciones: se ofrece la " + resultado.Nueva.Version + " (instalada " + resultado.VersionActual + ").");
        if (!PanelAnclajes.PreguntarActualizacion(resultado.Nueva.Version, resultado.VersionActual)) {
            Log("Actualizaciones: se pospone la " + resultado.Nueva.Version + ".");
            return;
        }
        DescargarActualizacion(resultado.Nueva);
    }

    void DescargarActualizacion(Actualizaciones.Manifiesto manifiesto) {
        if (!Actualizaciones.Instalada(Path.GetDirectoryName(Application.ExecutablePath))) {
            // A portable folder has nothing to update in place: the release page explains it.
            bandeja.Aviso("Esta copia de Linde no se instaló con el programa de instalación. Abriendo la página de la versión " + manifiesto.Version + "…");
            try { Actualizaciones.Navegador("https://github.com/" + Actualizaciones.Repo + "/releases/tag/" + Uri.EscapeDataString(manifiesto.Etiqueta)); }
            catch (Exception ex) { Log("Actualizaciones: no se pudo abrir la página: " + ex.Message); }
            return;
        }
        bandeja.Aviso("Descargando Linde " + manifiesto.Version + "…");
        comprobando = true;
        var hilo = new Thread(delegate() {
            string ruta = null, fallo = null;
            try { ruta = Actualizaciones.Descargar(manifiesto); }
            catch (Exception ex) { fallo = ex.Message; }
            string descargado = ruta;
            try { BeginInvoke(new Action(delegate { InstalarDescargada(manifiesto, descargado, fallo); })); } catch (Exception) { }
        });
        hilo.IsBackground = true;
        hilo.Start();
    }

    void InstalarDescargada(Actualizaciones.Manifiesto manifiesto, string ruta, string fallo) {
        comprobando = false;
        if (fallo != null) {
            Log("Actualizaciones: " + fallo);
            bandeja.Aviso("No se pudo descargar: " + fallo);
            return;
        }
        try {
            Actualizaciones.Instalar(manifiesto, ruta);
            Log("Actualizaciones: se lanza el instalador de la " + manifiesto.Version + " y se cierra Linde.");
            Application.Exit();
        } catch (Exception ex) {
            Log("Actualizaciones: " + ex.Message);
            bandeja.Aviso("No se pudo instalar: " + ex.Message);
        }
    }

    void Evento(string porque, bool encender) {
        cola.Clear();   // windows shown during a display change are restored by the sequence, not by the saved layout
        if (!encender) { apagadas = true; congelado = true; pasadaSiguiente = -1; Log("Evento: " + porque + " -> se congela el apuntado"); return; }
        // los cambios de monitor con las pantallas apagadas no recolocan nada: se espera al aviso de encendido
        if (apagadas && porque == "cambio de monitores") { congelado = true; return; }
        apagadas = false;
        if (!ajustes.Monitores) { congelado = false; pasadaSiguiente = -1; firmaDesde = DateTime.Now; return; }
        congelado = true; motivo = porque; eventoEn = DateTime.Now; pasadaSiguiente = 0;
        Log("Evento: " + porque + " -> recolocacion en " + string.Join("/", Array.ConvertAll(Pasadas, delegate (int x) { return (x / 1000).ToString(); })) + " s");
    }

    int AlternarConAtajo(IntPtr h, bool win32) {
        // Also covers the linde-pin client when Win+Alt+A is mapped externally.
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
                    // 2 (atenuada) tambien significa que hay imagen: sin esto la marca de apagadas podia quedarse puesta
                    else if ((estado == 1 || estado == 2 && apagadas) && (DateTime.Now - inicio).TotalSeconds > 5) Evento("pantallas encendidas", true);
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

    // The resident of the previous name must leave before this one registers the shortcut and the pins.
    static void CerrarVersionAnterior() {
        IntPtr anterior = Nat.FindWindow(null, "FijarVentanasOculta");
        if (anterior == IntPtr.Zero) return;
        Nat.PostMessage(anterior, WM_APP + 3, IntPtr.Zero, IntPtr.Zero);
        for (int i = 0; i < 60 && Nat.IsWindow(anterior); i++) Thread.Sleep(50);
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

        CerrarVersionAnterior();
        bool nuevo;
        using (var mutex = new Mutex(true, "Local\\Linde", out nuevo)) {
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
