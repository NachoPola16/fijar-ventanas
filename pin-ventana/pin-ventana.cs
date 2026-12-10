// Alterna anclar/desanclar a todos los escritorios la ventana activa (o la que contenga el título dado).
// Uso: pin-ventana.exe                    -> alterna la ventana en primer plano
//      pin-ventana.exe "titulo"           -> alterna la primera ventana visible cuyo título contenga el texto
//      pin-ventana.exe --estado ["titulo"] -> solo consulta: código 10 = anclada, 11 = no anclada
// Compilar: csc /target:winexe /out:pin-ventana.exe pin-ventana.cs
using System; using System.Runtime.InteropServices; using System.Text;

static class P {
  delegate bool EP(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
  [DllImport("user32.dll")] static extern bool EnumWindows(EP f, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);

  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr window, IntPtr thread);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  [StructLayout(LayoutKind.Sequential)] struct Mensaje {
    public IntPtr hwnd;
    public uint mensaje;
    public IntPtr wParam, lParam;
    public uint tiempo;
    public int x, y;
    public uint privado;
  }
  [DllImport("user32.dll")] static extern bool PeekMessage(out Mensaje msg, IntPtr hwnd, uint min, uint max, uint flags);

  static IntPtr Residente() {
    const string title = "FijarVentanasOculta";
    var resident = FindWindow(null, title);
    if (resident != IntPtr.Zero) return resident;
    var exe = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\fijar-ventanas\fijar-ventanas.exe");
    if (!System.IO.File.Exists(exe)) return IntPtr.Zero;
    using (System.Diagnostics.Process.Start(exe, "--bandeja")) {
      for (int i = 0; i < 50; i++) {
        System.Threading.Thread.Sleep(100);
        resident = FindWindow(null, title);
        if (resident != IntPtr.Zero) break;
      }
    }
    return resident;
  }

  static bool Valid(IntPtr h) {
    if (h == IntPtr.Zero || !IsWindowVisible(h) || GetWindow(h, 4) != IntPtr.Zero) return false;
    if ((GetWindowLong(h, -20) & 0x80) != 0) return false;               // ventanas de herramientas
    var c = new StringBuilder(64); GetClassName(h, c, 64); string cn = c.ToString();
    if (cn == "Shell_TrayWnd" || cn == "Shell_SecondaryTrayWnd" || cn == "Progman" || cn == "WorkerW") return false;
    return true;
  }
  static int Main(string[] a) {
    IntPtr h = IntPtr.Zero; bool soloEstado = a.Length > 0 && a[0] == "--estado";
    if (soloEstado) a = a.Length > 1 ? new[] { a[1] } : new string[0];
    bool atajo = !soloEstado && a.Length == 0;
    if (a.Length == 0) h = GetAncestor(GetForegroundWindow(), 2);
    else { string t = a[0]; EnumWindows((x, l) => { if (!Valid(x)) return true; var sb = new StringBuilder(300); GetWindowText(x, sb, 300); if (sb.Length > 0 && sb.ToString().Contains(t)) { h = x; return false; } return true; }, IntPtr.Zero); }
    if (!Valid(h)) return 2;
    try {
      var resident = Residente();
      if (resident == IntPtr.Zero) return 3;
      uint msg = RegisterWindowMessage(soloEstado ? "FijarVentanas.Consultar.v1" :
                                       atajo ? "FijarVentanas.Atajo.v1" : "FijarVentanas.Alternar.v2");
      uint respuesta = RegisterWindowMessage("FijarVentanas.Respuesta.v1");
      Mensaje recibido;
      // Crear la cola antes de enviar: el residente responde desde su bucle normal de COM/WinForms.
      PeekMessage(out recibido, IntPtr.Zero, respuesta, respuesta, 0);
      if (msg == 0 || respuesta == 0 || !PostMessage(resident, msg, h, new IntPtr(GetCurrentThreadId()))) return 3;
      var reloj = System.Diagnostics.Stopwatch.StartNew();
      while (reloj.ElapsedMilliseconds < 5000) {
        if (PeekMessage(out recibido, new IntPtr(-1), respuesta, respuesta, 1)) return recibido.wParam.ToInt32();
        System.Threading.Thread.Sleep(10);
      }
      return 6;
    } catch (Exception) { return 9; }
  }
}
