using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

[ComImport, Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDesktopArray {
    void GetCount(out int count);
    void GetAt(int index, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object desktop);
}

// Vtables de Windows 11 24H2. Los miembros sin uso conservan sus posiciones.
[ComImport, Guid("3F07F4BE-B107-441A-AF0F-39D82529072C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDesktop {
    void IsViewVisible(IntPtr view, out int visible);
    Guid GetId();
    [return: MarshalAs(UnmanagedType.HString)] string GetName();
}

[ComImport, Guid("53F5CA0B-158F-4124-900C-057158060B27"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDesktopManagerInternal {
    int GetCount();
    void MoveViewToDesktop(IntPtr view, IDesktop desktop);
    void CanViewMoveDesktops(IntPtr view, out int canMove);
    IDesktop GetCurrentDesktop();
    void GetDesktops(out IDesktopArray desktops);
    void GetAdjacentDesktop(IDesktop desktop, int direction, out IDesktop adjacent);
    void SwitchDesktop(IDesktop desktop);
    void SwitchDesktopAndMoveForegroundView(IDesktop desktop);
    IDesktop CreateDesktop();
    void MoveDesktop(IDesktop desktop, int index);
    void RemoveDesktop(IDesktop desktop, IDesktop fallback);
    IDesktop FindDesktop(ref Guid id);
}

[ComImport, Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDesktopManager {
    [PreserveSig] int IsWindowOnCurrentVirtualDesktop(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] out bool current);
    [PreserveSig] int GetWindowDesktopId(IntPtr hwnd, out Guid desktop);
}

sealed class Escritorios : IDisposable {
    delegate void WinEvent(IntPtr hook, uint type, IntPtr hwnd, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEvent callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();

    static readonly Guid ClaseShell = new Guid("C2F03A33-21F5-47FA-B4BB-156362A2F239");
    static readonly Guid ServicioEscritorios = new Guid("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
    static readonly Guid ClasePublica = new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A");
    const uint SoloOrden = 0x0001 | 0x0002 | 0x0010 | 0x0200;
    const int Topmost = 0x8;

    IDesktopManagerInternal interno;
    IDesktopManager publico;
    IAppViewColl vistas;
    readonly uint proceso = GetCurrentProcessId();
    readonly WinEvent eventoFoco;
    readonly IntPtr hook;
    readonly Dictionary<Guid, List<IntPtr>> orden = new Dictionary<Guid, List<IntPtr>>();
    Guid enPantalla, actualCache;
    bool segundaPasada;
    DateTime leerActual, restaurarDesde, reintentarCom, proximaCaptura;
    bool congelado, pendiente, leyendoOrden, procesandoFoco;
    HashSet<IntPtr> gestionadas = new HashSet<IntPtr>();
    bool recordarOrden = true;

    public bool RecordarOrden {
        set {
            recordarOrden = value;
            if (!value) { orden.Clear(); pendiente = false; }
        }
    }

    public Escritorios() {
        eventoFoco = CambioFoco;
        hook = SetWinEventHook(3, 3, IntPtr.Zero, eventoFoco, 0, 0, 2);
    }

    bool Conectar() {
        if (interno != null) return true;
        if (DateTime.UtcNow < reintentarCom) return false;
        IServiceProv shell = null;
        try {
            shell = (IServiceProv)Activator.CreateInstance(Type.GetTypeFromCLSID(ClaseShell));
            Guid servicio = ServicioEscritorios, iid = typeof(IDesktopManagerInternal).GUID;
            object objeto;
            Marshal.ThrowExceptionForHR(shell.QueryService(ref servicio, ref iid, out objeto));
            interno = (IDesktopManagerInternal)objeto;
            servicio = iid = typeof(IAppViewColl).GUID;
            Marshal.ThrowExceptionForHR(shell.QueryService(ref servicio, ref iid, out objeto));
            vistas = (IAppViewColl)objeto;
            publico = (IDesktopManager)Activator.CreateInstance(Type.GetTypeFromCLSID(ClasePublica));
            return true;
        } catch (Exception ex) { Fallo(ex); return false; }
        finally { Liberar(shell); }
    }

    static void Liberar(object objeto) {
        if (objeto != null) Marshal.ReleaseComObject(objeto);
    }

    void Fallo(Exception ex) {
        Reiniciar();
        reintentarCom = DateTime.UtcNow.AddSeconds(3);
        Principal.Log("Escritorios virtuales: " + ex.Message);
    }

    public void Reiniciar() {
        Liberar(interno);
        Liberar(publico);
        Liberar(vistas);
        interno = null;
        publico = null;
        vistas = null;
        reintentarCom = leerActual = DateTime.MinValue;
        actualCache = Guid.Empty;
    }

    public Guid Actual() {
        if (DateTime.UtcNow < leerActual) return actualCache;
        leerActual = DateTime.UtcNow.AddMilliseconds(20);
        IDesktop desktop = null;
        try {
            if (!Conectar()) return Guid.Empty;
            desktop = interno.GetCurrentDesktop();
            actualCache = desktop.GetId();
            return actualCache;
        } catch (Exception ex) { Fallo(ex); return Guid.Empty; }
        finally { Liberar(desktop); }
    }

    public Dictionary<Guid, string> Lista() {
        var lista = new Dictionary<Guid, string>();
        if (!Conectar()) return lista;
        IDesktopArray array = null;
        try {
            interno.GetDesktops(out array);
            int total;
            array.GetCount(out total);
            var iid = typeof(IDesktop).GUID;
            for (int i = 0; i < total; i++) {
                object objeto;
                array.GetAt(i, ref iid, out objeto);
                try {
                    var desktop = (IDesktop)objeto;
                    var nombre = desktop.GetName();
                    lista.Add(desktop.GetId(), string.IsNullOrWhiteSpace(nombre) ? "Escritorio " + (i + 1) : nombre);
                } finally { Liberar(objeto); }
            }
            foreach (var id in new List<Guid>(orden.Keys)) {
                if (!lista.ContainsKey(id)) orden.Remove(id);
            }
        } catch (Exception ex) { lista.Clear(); Fallo(ex); }
        finally { Liberar(array); }
        return lista;
    }

    public bool EnActual(IntPtr hwnd) {
        if (!Conectar()) return false;
        try {
            bool actual;
            int hr = publico.IsWindowOnCurrentVirtualDesktop(hwnd, out actual);
            if (ConexionPerdida(hr)) Marshal.ThrowExceptionForHR(hr);
            return hr == 0 && actual;
        } catch (COMException ex) { Fallo(ex); return false; }
    }

    // The desktop the window is on, wherever it is (the current one or not).
    public Guid De(IntPtr hwnd) {
        if (!Conectar()) return Guid.Empty;
        try {
            Guid desktop;
            int hr = publico.GetWindowDesktopId(hwnd, out desktop);
            if (ConexionPerdida(hr)) Marshal.ThrowExceptionForHR(hr);
            return hr == 0 ? desktop : Guid.Empty;
        } catch (COMException ex) { Fallo(ex); return Guid.Empty; }
    }

    static bool ConexionPerdida(int hr) {
        uint codigo = (uint)hr;
        return codigo == 0x80010108 || codigo == 0x800706BA || codigo == 0x800706BE || codigo == 0x80010012;
    }

    // The desktop next to the current one (-1 left, 1 right), in Task View order.
    public Guid Vecino(int direccion) {
        leerActual = DateTime.MinValue;
        var ids = new List<Guid>(Lista().Keys);
        int indice = ids.IndexOf(Actual()) + direccion;
        return indice >= 0 && indice < ids.Count && indice - direccion >= 0 ? ids[indice] : Guid.Empty;
    }

    public bool Mover(IntPtr hwnd, Guid destino) {
        if (destino == Guid.Empty || !Conectar()) return false;
        Guid origen;
        if (publico.GetWindowDesktopId(hwnd, out origen) == 0 && origen == destino) return true;
        IDesktop desktop = null;
        IntPtr vista = IntPtr.Zero;
        try {
            desktop = interno.FindDesktop(ref destino);
            if (vistas.GetViewForHwnd(hwnd, out vista) != 0 || vista == IntPtr.Zero) return false;
            interno.MoveViewToDesktop(vista, desktop);
            return true;
        } catch (COMException ex) {
            if (ConexionPerdida(ex.ErrorCode)) Fallo(ex);
            return false;
        } finally {
            if (vista != IntPtr.Zero) Marshal.Release(vista);
            Liberar(desktop);
        }
    }

    // Keeps the window on an allowed desktop. "preferido" is where it goes when the current one is not allowed.
    public bool Situar(IntPtr hwnd, List<Guid> permitidos, Guid preferido = default(Guid)) {
        var actual = Actual();
        if (actual == Guid.Empty || !Conectar()) return false;
        IDesktop desktop = null;
        IntPtr vista = IntPtr.Zero;
        try {
            Guid origen;
            int hr = publico.GetWindowDesktopId(hwnd, out origen);
            if (ConexionPerdida(hr)) Marshal.ThrowExceptionForHR(hr);
            if (hr != 0) return false;
            var destino = permitidos.Contains(actual) ? actual : origen;
            if (destino == origen && permitidos.Contains(origen) &&
                (permitidos.Contains(actual) || preferido == Guid.Empty || origen == preferido)) return true;
            if (!permitidos.Contains(actual) && permitidos.Contains(preferido) && Lista().ContainsKey(preferido))
                return Mover(hwnd, preferido);
            if (destino == actual && permitidos.Contains(actual)) desktop = interno.FindDesktop(ref destino);
            else {
                var disponibles = Lista();
                foreach (var permitido in permitidos) {
                    if (!disponibles.ContainsKey(permitido)) continue;
                    var id = permitido;
                    desktop = interno.FindDesktop(ref id);
                    break;
                }
            }
            if (desktop == null || vistas.GetViewForHwnd(hwnd, out vista) != 0 || vista == IntPtr.Zero) return false;
            interno.MoveViewToDesktop(vista, desktop);
            return true;
        } catch (COMException ex) {
            // Una ventana puede cerrarse durante el movimiento. La siguiente pasada reintenta.
            if (ConexionPerdida(ex.ErrorCode)) Fallo(ex);
            return false;
        } finally {
            if (vista != IntPtr.Zero) Marshal.Release(vista);
            Liberar(desktop);
        }
    }

    void CambioFoco(IntPtr h, uint tipo, IntPtr ventana, int objeto, int hijo, uint hilo, uint momento) {
        if (!recordarOrden || congelado || leyendoOrden || procesandoFoco || gestionadas.Count == 0) return;
        procesandoFoco = true;
        try {
            // Consultar sin caché para no guardar en el escritorio de salida el orden del destino.
            leerActual = DateTime.MinValue;
            AlLlegar(true);
        } catch (Exception ex) { Principal.Log("Orden al cambiar el foco: " + ex.Message); }
        finally { procesandoFoco = false; }
    }

    // On arriving at another desktop the order is put back at once; the two later checks in Ciclo remain as a safety net.
    void AlLlegar(bool capturar) {
        var antes = enPantalla;
        if (!SeguirEscritorio()) return;
        if (enPantalla != antes) RestaurarOrden(gestionadas);
        else if (capturar && !pendiente) Capturar();
    }

    // Called often (every 30 ms) so a desktop change is noticed even without a focus event.
    public void Seguir(HashSet<IntPtr> managed) {
        gestionadas = managed;
        if (!recordarOrden || congelado || leyendoOrden || procesandoFoco || managed.Count == 0) return;
        procesandoFoco = true;
        try { AlLlegar(false); }
        catch (Exception ex) { Principal.Log("Orden al seguir el escritorio: " + ex.Message); }
        finally { procesandoFoco = false; }
    }

    List<IntPtr> VentanasVisibles() {
        var ventanas = new List<IntPtr>();
        Nat.EnumWindows(delegate (IntPtr hwnd, IntPtr l) {
            if (!Nat.IsWindowVisible(hwnd) || Nat.IsIconic(hwnd) || Nat.GetWindow(hwnd, 4) != IntPtr.Zero) return true;
            if ((Nat.GetWindowLong(hwnd, -20) & 0x80) != 0) return true;
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            if (pid == proceso) return true;
            int oculta;
            if (Nat.DwmGetWindowAttribute(hwnd, 14, out oculta, 4) == 0 && oculta != 0) return true;
            if (!EnActual(hwnd)) return true;
            ventanas.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        return ventanas;
    }

    void Capturar() {
        proximaCaptura = DateTime.UtcNow.AddMilliseconds(750);
        leyendoOrden = true;
        try {
            var conexion = publico;
            var visibles = VentanasVisibles();
            if (conexion == publico && visibles.Exists(gestionadas.Contains)) orden[enPantalla] = visibles;
        } finally { leyendoOrden = false; }
    }

    public void Ciclo(HashSet<IntPtr> managed, bool frozen) {
        gestionadas = managed;
        congelado = frozen;
        if (!recordarOrden || managed.Count == 0 || !SeguirEscritorio() || frozen) return;
        if (pendiente) {
            if (DateTime.UtcNow < restaurarDesde) return;
            RestaurarOrden(managed);
            // Windows can still reorder just after the animation: check once more.
            segundaPasada = !segundaPasada;
            if (segundaPasada) { restaurarDesde = DateTime.UtcNow.AddMilliseconds(300); return; }
            pendiente = false;
            proximaCaptura = DateTime.MinValue;
        }
        if (DateTime.UtcNow >= proximaCaptura) Capturar();
    }

    bool SeguirEscritorio() {
        var ahora = Actual();
        if (ahora == Guid.Empty) return false;
        if (ahora != enPantalla) {
            enPantalla = ahora;
            pendiente = true;
            segundaPasada = false;
            restaurarDesde = DateTime.UtcNow.AddMilliseconds(150);
        }
        return true;
    }

    static bool EsTopmost(IntPtr hwnd) { return (Nat.GetWindowLong(hwnd, -20) & Topmost) != 0; }

    public void RestaurarOrden(HashSet<IntPtr> managed) {
        List<IntPtr> anterior;
        var actual = Actual();
        if (!recordarOrden || actual == Guid.Empty || !orden.TryGetValue(actual, out anterior)) return;
        var visibles = VentanasVisibles();
        var presentes = new HashSet<IntPtr>(visibles);
        var deseadas = anterior.FindAll(presentes.Contains);
        for (int i = 0; i < deseadas.Count; i++) {
            var ventana = deseadas[i];
            if (!managed.Contains(ventana)) continue;

            var topmost = EsTopmost(ventana);
            var grupo = deseadas.FindAll(delegate (IntPtr h) { return EsTopmost(h) == topmost; });
            int pos = grupo.IndexOf(ventana);
            int posActual = visibles.IndexOf(ventana);
            var delante = pos > 0 ? grupo[pos - 1] : IntPtr.Zero;
            var detras = pos + 1 < grupo.Count ? grupo[pos + 1] : IntPtr.Zero;
            if ((delante == IntPtr.Zero || visibles.IndexOf(delante) < posActual) &&
                (detras == IntPtr.Zero || visibles.IndexOf(detras) > posActual)) continue;

            var insertar = delante;
            if (insertar == IntPtr.Zero ||
                (detras != IntPtr.Zero && visibles.IndexOf(insertar) > visibles.IndexOf(detras))) {
                // If Windows reverses the neighbours, keep the pin ahead of its next neighbour
                // without rearranging the ordinary windows.
                if (detras != IntPtr.Zero && posActual < visibles.IndexOf(detras)) continue;
                // Use the native predecessor, including invisible windows. Windows can ignore
                // HWND_TOP for a background window when the next neighbour owns the foreground.
                insertar = Nat.GetWindow(detras, 3);  // GW_HWNDPREV
                if (insertar == IntPtr.Zero || EsTopmost(insertar) != topmost)
                    insertar = new IntPtr(topmost ? -1 : -2);  // HWND_TOPMOST or HWND_NOTOPMOST
            }
            if (Nat.SetWindowPos(ventana, insertar, 0, 0, 0, 0, SoloOrden)) visibles = VentanasVisibles();
        }
    }

    public void Dispose() {
        if (hook != IntPtr.Zero) UnhookWinEvent(hook);
        Reiniciar();
    }
}
