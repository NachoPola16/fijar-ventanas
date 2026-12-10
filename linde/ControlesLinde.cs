using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Controles dibujados con los colores de Linde. En contraste alto manda Windows.
static class DibujoLinde {
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr ventana, string aplicacion, string lista);

    public static void BarrasOscuras(Control control) {
        if (!SystemInformation.HighContrast) SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
    }

    public static void Casilla(Graphics g, Rectangle r, bool marcada, bool habilitada) {
        Color relleno = !marcada ? TemaLinde.Fondo : habilitada ? TemaLinde.Acento : TemaLinde.Secundario;
        using (var pincel = new SolidBrush(relleno)) g.FillRectangle(pincel, r);
        using (var borde = new Pen(marcada ? relleno : TemaLinde.Secundario))
            g.DrawRectangle(borde, r.X, r.Y, r.Width - 1, r.Height - 1);
        if (!marcada) return;
        using (var trazo = new Pen(TemaLinde.SobreAcento, Math.Max(2f, r.Width / 8f))) {
            g.DrawLines(trazo, new[] {
                new PointF(r.X + r.Width * 0.20f, r.Y + r.Height * 0.52f),
                new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.73f),
                new PointF(r.X + r.Width * 0.80f, r.Y + r.Height * 0.28f)
            });
        }
    }
}

sealed class CasillaLinde : CheckBox {
    int Lado { get { return Font.Height - 2; } }

    public override Size GetPreferredSize(Size propuesto) {
        Size texto = TextRenderer.MeasureText(Text, Font);
        return new Size(Lado + 8 + texto.Width + 4, Math.Max(Lado, texto.Height) + 4);
    }

    protected override void OnPaint(PaintEventArgs e) {
        if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
        e.Graphics.Clear(BackColor);
        DibujoLinde.Casilla(e.Graphics, new Rectangle(0, (Height - Lado) / 2, Lado, Lado), Checked, Enabled);
        var texto = new Rectangle(Lado + 8, 0, Width - Lado - 8, Height);
        var formato = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        if (!ShowKeyboardCues) formato |= TextFormatFlags.HidePrefix;
        TextRenderer.DrawText(e.Graphics, Text, Font, texto, Enabled ? ForeColor : TemaLinde.Secundario, formato);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, texto, TemaLinde.Acento, BackColor);
    }
}

sealed class ListaEscritorios : CheckedListBox {
    public override int ItemHeight {
        get { return Font.Height + 10; }
        set { }
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        DibujoLinde.BarrasOscuras(this);
    }

    protected override void OnDrawItem(DrawItemEventArgs e) {
        if (SystemInformation.HighContrast) { base.OnDrawItem(e); return; }
        if (e.Index < 0 || e.Index >= Items.Count) return;
        bool elegida = (e.State & DrawItemState.Selected) != 0;
        Color fondo = elegida && Enabled ? Color.FromArgb(49, 59, 54) : BackColor;
        using (var relleno = new SolidBrush(fondo)) e.Graphics.FillRectangle(relleno, e.Bounds);
        int lado = Font.Height - 2;
        var casilla = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + (e.Bounds.Height - lado) / 2, lado, lado);
        DibujoLinde.Casilla(e.Graphics, casilla, GetItemChecked(e.Index), Enabled);
        var texto = new Rectangle(casilla.Right + 8, e.Bounds.Y, e.Bounds.Right - casilla.Right - 8, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, texto,
            Enabled ? ForeColor : TemaLinde.Secundario,
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if ((e.State & DrawItemState.Focus) != 0 && Focused)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(e.Bounds, -2, -2), TemaLinde.Acento, fondo);
    }
}

sealed class ListaVentanas : ListBox {
    public ListaVentanas() {
        DrawMode = DrawMode.OwnerDrawFixed;
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        DibujoLinde.BarrasOscuras(this);
    }

    protected override void OnFontChanged(EventArgs e) {
        base.OnFontChanged(e);
        ItemHeight = Font.Height + 15;
    }

    protected override void OnDrawItem(DrawItemEventArgs e) {
        if (e.Index < 0 || e.Index >= Items.Count) return;
        bool seleccionada = (e.State & DrawItemState.Selected) != 0;
        using (var relleno = new SolidBrush(seleccionada ? TemaLinde.Acento : BackColor)) {
            e.Graphics.FillRectangle(relleno, e.Bounds);
        }
        Rectangle texto = Rectangle.Inflate(e.Bounds, -10, 0);
        TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, texto,
            seleccionada ? TemaLinde.SobreAcento : ForeColor,
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        if ((e.State & DrawItemState.Focus) != 0)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(e.Bounds, -2, -2),
                seleccionada ? TemaLinde.SobreAcento : TemaLinde.Acento,
                seleccionada ? TemaLinde.Acento : BackColor);
    }
}

sealed class BotonTema : Button {
    protected override void OnPaint(PaintEventArgs e) {
        if (Enabled || SystemInformation.HighContrast) {
            base.OnPaint(e);
            return;
        }
        e.Graphics.Clear(BackColor);
        ControlPaint.DrawBorder(e.Graphics, ClientRectangle, FlatAppearance.BorderColor, ButtonBorderStyle.Solid);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, TemaLinde.Secundario,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.HidePrefix);
    }
}
