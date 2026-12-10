using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Sees Ctrl+Win+Left/Right before Windows does, so pinned windows are already in place when the
// desktop slides in. The arrow is held back for a moment and then sent again.
sealed class AtajoEscritorios : IDisposable {
    delegate IntPtr Gancho(int codigo, IntPtr mensaje, IntPtr datos);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int tipo, Gancho funcion, IntPtr modulo, uint hilo);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr gancho);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr gancho, int codigo, IntPtr mensaje, IntPtr datos);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int tecla);
    [DllImport("user32.dll")] static extern void keybd_event(byte tecla, byte scan, uint banderas, UIntPtr extra);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string nombre);

    const int Propia = 0x4C4E4445;       // marks the keys sent by this class
    readonly Gancho funcion;
    readonly Thread hilo;
    readonly ApplicationContext bucle = new ApplicationContext();
    IntPtr gancho;
    volatile bool cerrado;
    readonly Func<int, bool> interceptar;
    int retenida;

    // The hook runs on its own thread so that typing never waits for the rest of Linde.
    // interceptar(direction) is called there: it must return quickly and only schedule the work.
    public AtajoEscritorios(Func<int, bool> interceptar) {
        this.interceptar = interceptar;
        funcion = Tecla;
        hilo = new Thread(delegate() {
            gancho = SetWindowsHookEx(13, funcion, GetModuleHandle(null), 0);
            if (gancho == IntPtr.Zero) { Principal.Log("No se pudo observar Ctrl+Win+flechas; se sigue sin anticipar."); return; }
            using (var salida = new System.Windows.Forms.Timer { Interval = 200 }) {
                salida.Tick += delegate { if (cerrado) bucle.ExitThread(); };
                salida.Start();
                Application.Run(bucle);
            }
            UnhookWindowsHookEx(gancho);
        });
        hilo.IsBackground = true;
        hilo.Priority = ThreadPriority.AboveNormal;
        hilo.Start();
    }

    static bool Pulsada(int tecla) { return (GetAsyncKeyState(tecla) & 0x8000) != 0; }
    static bool Win() { return Pulsada(0x5B) || Pulsada(0x5C); }

    IntPtr Tecla(int codigo, IntPtr mensaje, IntPtr datos) {
        if (codigo >= 0 && Marshal.ReadIntPtr(datos, 16) != new IntPtr(Propia)) {
            int tecla = Marshal.ReadInt32(datos);
            bool abajo = mensaje.ToInt32() == 0x100 || mensaje.ToInt32() == 0x104;
            if (tecla == 0x25 || tecla == 0x27) {
                if (abajo && Pulsada(0x11) && Win() && !Pulsada(0x10) && !Pulsada(0x12) &&
                    interceptar(tecla == 0x25 ? -1 : 1)) {
                    retenida = tecla;
                    return new IntPtr(1);
                }
                if (!abajo && retenida == tecla) { retenida = 0; return new IntPtr(1); }
            }
        }
        return CallNextHookEx(gancho, codigo, mensaje, datos);
    }

    static void Enviar(byte tecla, uint banderas) { keybd_event(tecla, 0, banderas, new UIntPtr(Propia)); }

    public static void Reenviar(int direccion) {
        byte flecha = (byte)(direccion < 0 ? 0x25 : 0x27);
        bool control = Pulsada(0x11), win = Win();
        if (!control) Enviar(0x11, 0);
        if (!win) Enviar(0x5B, 1);
        Enviar(flecha, 1);
        Enviar(flecha, 3);
        if (!win) Enviar(0x5B, 3);
        if (!control) Enviar(0x11, 2);
    }

    public void Dispose() {
        cerrado = true;
        hilo.Join(1000);
    }
}
