using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A form whose title bar is painted by Linde. Windows still handles dragging, resizing, snapping and
// the snap layouts, because every part of the bar is reported through WM_NCHITTEST.
// In high contrast the native title bar is left alone.
class VentanaLinde : Form {
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int indice, uint dpi);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref Seguimiento datos);
    [StructLayout(LayoutKind.Sequential)] struct Seguimiento { public int Tamano, Banderas; public IntPtr Ventana; public int Espera; }

    const int Minimizar = 8, Maximizar = 9, Cerrar = 20;       // HTMINBUTTON, HTMAXBUTTON, HTCLOSE
    int encima, apretado;

    protected bool BarraPropia { get { return !SystemInformation.HighContrast; } }

    int Escalar(int valor) {
        uint dpi = IsHandleCreated ? GetDpiForWindow(Handle) : 96;
        return (int)Math.Round(valor * (dpi == 0 ? 96 : dpi) / 96.0);
    }

    protected int AltoBarra { get { return BarraPropia ? Escalar(34) : 0; } }

    void Ajustar() {
        Padding = new Padding(0, AltoBarra, 0, 0);
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        TemaLinde.Ventana(this);
        Ajustar();
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020);   // recalculate the frame
    }

    protected override void OnSystemColorsChanged(EventArgs e) {
        base.OnSystemColorsChanged(e);
        TemaLinde.Pintar(this);
        if (IsHandleCreated) { TemaLinde.Ventana(this); Ajustar(); }
    }

    protected override void OnShown(EventArgs e) {
        // The client area gained the height of the native caption; keep the intended content height.
        base.OnShown(e);
    }

    protected override void OnResize(EventArgs e) {
        base.OnResize(e);
        Invalidate();
    }

    protected override void OnTextChanged(EventArgs e) {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnActivated(EventArgs e) { base.OnActivated(e); Invalidate(); }
    protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Invalidate(); }

    Rectangle Boton(int cual) {
        int ancho = Escalar(46), x = ClientSize.Width - ancho;
        if (cual == Cerrar) return new Rectangle(x, 0, ancho, AltoBarra);
        if (cual == Maximizar) return MaximizeBox ? new Rectangle(x - ancho, 0, ancho, AltoBarra) : Rectangle.Empty;
        return MinimizeBox ? new Rectangle(x - ancho * (MaximizeBox ? 2 : 1), 0, ancho, AltoBarra) : Rectangle.Empty;
    }

    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        if (!BarraPropia) return;
        var g = e.Graphics;
        using (var fondo = new SolidBrush(TemaLinde.Fondo)) g.FillRectangle(fondo, 0, 0, ClientSize.Width, AltoBarra);
        Color tinta = ActiveForm == this ? TemaLinde.Texto : TemaLinde.Secundario;
        int x = Escalar(12), lado = Escalar(16);
        if (Icon != null) { g.DrawIcon(Icon, new Rectangle(x, (AltoBarra - lado) / 2, lado, lado)); x += lado + Escalar(8); }
        using (var letra = new Font("Segoe UI", 9f))
            TextRenderer.DrawText(g, Text, letra, new Rectangle(x, 0, Math.Max(0, ClientSize.Width - x - Escalar(140)), AltoBarra), tinta,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        foreach (int cual in new[] { Minimizar, Maximizar, Cerrar }) {
            Rectangle r = Boton(cual);
            if (r.IsEmpty) continue;
            if (encima == cual) {
                // Neutral hover for every button, close included.
                using (var resalte = new SolidBrush(apretado == cual ? Color.FromArgb(70, 84, 76) : Color.FromArgb(52, 63, 57)))
                    g.FillRectangle(resalte, r);
            }
            int s = Escalar(10), cx = r.X + (r.Width - s) / 2, cy = r.Y + (r.Height - s) / 2;
            using (var trazo = new Pen(encima == cual ? TemaLinde.Texto : tinta, Math.Max(1f, Escalar(1)))) {
                if (cual == Minimizar) g.DrawLine(trazo, cx, cy + s / 2, cx + s, cy + s / 2);
                else if (cual == Maximizar && WindowState != FormWindowState.Maximized) g.DrawRectangle(trazo, cx, cy, s, s);
                else if (cual == Maximizar) {
                    int d = Escalar(2);
                    g.DrawRectangle(trazo, cx, cy + d, s - d, s - d);
                    g.DrawLines(trazo, new[] { new Point(cx + d, cy + d), new Point(cx + d, cy), new Point(cx + s, cy),
                        new Point(cx + s, cy + s - d), new Point(cx + s - d, cy + s - d) });
                } else {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.DrawLine(trazo, cx, cy, cx + s, cy + s);
                    g.DrawLine(trazo, cx + s, cy, cx, cy + s);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.Default;
                }
            }
        }
    }

    void Resaltar(int nuevo) {
        if (encima == nuevo) return;
        encima = nuevo;
        if (nuevo == 0) apretado = 0;
        Invalidate(new Rectangle(0, 0, ClientSize.Width, AltoBarra));
    }

    static bool EsBoton(int zona) { return zona == Minimizar || zona == Maximizar || zona == Cerrar; }

    protected override void WndProc(ref Message m) {
        if (!BarraPropia) { base.WndProc(ref m); return; }
        switch (m.Msg) {
            case 0x83:                                       // WM_NCCALCSIZE: drop the caption, keep the borders
                if (m.WParam == IntPtr.Zero) break;
                int arriba = Marshal.ReadInt32(m.LParam, 4);
                base.WndProc(ref m);
                if (WindowState == FormWindowState.Maximized || (GetStyle() & 0x01000000) != 0) {
                    uint dpi = GetDpiForWindow(m.HWnd);
                    arriba += GetSystemMetricsForDpi(33, dpi) + GetSystemMetricsForDpi(92, dpi);   // frame + padding
                }
                Marshal.WriteInt32(m.LParam, 4, arriba);
                return;
            case 0x84:                                       // WM_NCHITTEST
                base.WndProc(ref m);
                if ((int)m.Result != 1) return;              // HTCLIENT: only then is it ours
                long datos = m.LParam.ToInt64();
                var punto = PointToClient(new Point(unchecked((short)datos), unchecked((short)(datos >> 16))));
                bool redimensiona = FormBorderStyle == FormBorderStyle.Sizable && WindowState != FormWindowState.Maximized;
                if (redimensiona && punto.Y < Escalar(5)) {
                    m.Result = new IntPtr(punto.X < Escalar(12) ? 13 : punto.X > ClientSize.Width - Escalar(12) ? 14 : 12);
                    return;
                }
                if (punto.Y >= AltoBarra) return;
                foreach (int cual in new[] { Minimizar, Maximizar, Cerrar }) {
                    if (Boton(cual).Contains(punto)) { m.Result = new IntPtr(cual); return; }
                }
                m.Result = new IntPtr(2);                    // HTCAPTION
                return;
            case 0xA0:                                       // WM_NCMOUSEMOVE
                int zona = (int)m.WParam;
                Resaltar(EsBoton(zona) ? zona : 0);
                var seguir = new Seguimiento { Tamano = Marshal.SizeOf(typeof(Seguimiento)), Banderas = 0x12, Ventana = m.HWnd };
                TrackMouseEvent(ref seguir);                 // TME_LEAVE | TME_NONCLIENT
                break;
            case 0x2A2:                                      // WM_NCMOUSELEAVE
                Resaltar(0);
                break;
            case 0xA1:                                       // WM_NCLBUTTONDOWN
            case 0xA3:
                if (EsBoton((int)m.WParam)) { apretado = (int)m.WParam; Invalidate(); return; }
                break;
            case 0xA2:                                       // WM_NCLBUTTONUP
                int boton = (int)m.WParam;
                if (!EsBoton(boton)) break;
                bool mismo = apretado == boton;
                apretado = 0;
                Invalidate();
                if (!mismo) return;
                if (boton == Cerrar) Close();
                else if (boton == Minimizar) WindowState = FormWindowState.Minimized;
                else WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                Resaltar(0);
                return;
        }
        base.WndProc(ref m);
    }

    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    int GetStyle() { return GetWindowLong(Handle, -16); }
}
