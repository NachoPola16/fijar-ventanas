using System;
using System.Drawing;
using System.Windows.Forms;

sealed class FormAjustes : VentanaLinde {
    readonly Action<Ajustes> guardar;
    readonly CheckBox atajo = new CasillaLinde { Text = "Activar &Win + Alt + A", AutoSize = true };
    readonly CheckBox orden = new CasillaLinde { Text = "Recordar el &orden de las ventanas por escritorio", AutoSize = true };
    readonly CheckBox monitores = new CasillaLinde { Text = "Recuperar la &posición al reconectar pantallas", AutoSize = true };
    readonly CheckBox colocar = new CasillaLinde { Text = "Colocar las ventanas al &abrirse donde estaban", AutoSize = true };
    readonly CheckBox todas = new CasillaLinde { Text = "Recuperar también las ventanas &sin anclar", AutoSize = true };
    readonly CheckBox inicio = new CasillaLinde { Text = "Iniciar Linde al &entrar en Windows", AutoSize = true };
    readonly Button aplicar = Boton("&Guardar cambios", true);
    readonly Label aviso = new Label { Tag = "secundario", AutoSize = true, Visible = false, Margin = new Padding(3, 0, 3, 9) };
    readonly Font texto = new Font("Segoe UI", 10);
    readonly Font titulo = new Font("Segoe UI", 18, FontStyle.Bold);

    public FormAjustes(Ajustes ajustes, Action<Ajustes> guardar) {
        this.guardar = guardar;
        Text = "Ajustes de Linde";
        Font = texto;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        ClientSize = new Size(600, 645);
        MinimumSize = new Size(560, 680);
        MaximizeBox = false;
        MinimizeBox = false;

        var cuerpo = new TableLayoutPanel {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(22, 18, 22, 14)
        };
        cuerpo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cuerpo.Controls.Add(new Label {
            Text = "Comportamiento", AutoSize = true, Font = titulo, Margin = new Padding(3, 0, 3, 12)
        }, 0, 0);
        cuerpo.Controls.Add(new Panel { Height = 1, Dock = DockStyle.Fill, Tag = "linea",
            Margin = new Padding(3, 0, 3, 14) }, 0, 1);
        cuerpo.Controls.Add(Opciones(), 0, 2);
        cuerpo.Controls.Add(aviso, 0, 3);
        cuerpo.Controls.Add(new Panel { Height = 1, Dock = DockStyle.Fill, Tag = "linea",
            Margin = new Padding(3, 8, 3, 10) }, 0, 4);
        cuerpo.Controls.Add(Acciones(), 0, 5);
        Controls.Add(cuerpo);
        cuerpo.Resize += delegate {
            aviso.MaximumSize = new Size(Math.Max(1, cuerpo.ClientSize.Width - cuerpo.Padding.Horizontal - aviso.Margin.Horizontal), 0);
        };

        Mostrar(ajustes);
        EventHandler cambio = delegate {
            aviso.Visible = false;
            aplicar.Enabled = atajo.Checked != ajustes.Atajo || orden.Checked != ajustes.Orden ||
                monitores.Checked != ajustes.Monitores || colocar.Checked != ajustes.Colocar ||
                todas.Checked != ajustes.Todas || inicio.Checked != ajustes.Inicio;
            todas.Enabled = monitores.Checked;
        };
        atajo.CheckedChanged += cambio;
        orden.CheckedChanged += cambio;
        monitores.CheckedChanged += cambio;
        colocar.CheckedChanged += cambio;
        todas.CheckedChanged += cambio;
        inicio.CheckedChanged += cambio;
        cambio(this, EventArgs.Empty);
        aplicar.Click += delegate { Guardar(); };
        AcceptButton = aplicar;
        TemaLinde.Pintar(this);
    }

    TableLayoutPanel Opciones() {
        var opciones = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 12 };
        opciones.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AgregarOpcion(opciones, atajo, "Ancla o suelta la ventana activa con el atajo de Linde.", 0);
        AgregarOpcion(opciones, orden, "Recupera qué ventana quedaba delante al volver a un escritorio.", 2);
        AgregarOpcion(opciones, monitores, "Recoloca las ventanas ancladas cuando vuelven sus pantallas.", 4);
        AgregarOpcion(opciones, colocar, "Al reabrir un programa, devuelve sus ventanas a su sitio y a su escritorio virtual.", 6);
        AgregarOpcion(opciones, todas, "Incluye el resto de ventanas. Cierra antes PersistentWindows para que no actúen los dos.", 8);
        AgregarOpcion(opciones, inicio, "Abre Linde en segundo plano cada vez que inicias sesión.", 10);
        return opciones;
    }

    static void AgregarOpcion(TableLayoutPanel opciones, CheckBox casilla, string descripcion, int fila) {
        var ayuda = new Label {
            AutoSize = true, Text = descripcion, Tag = "secundario", Margin = new Padding(26, 0, 3, 12)
        };
        casilla.AccessibleDescription = descripcion;
        casilla.Margin = new Padding(3, 0, 3, 4);
        opciones.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        opciones.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        opciones.Controls.Add(casilla, 0, fila);
        opciones.Controls.Add(ayuda, 0, fila + 1);
    }

    TableLayoutPanel Acciones() {
        var volver = Boton("Restaurar &valores");
        volver.Click += delegate { Mostrar(new Ajustes { Inicio = inicio.Checked }); };   // starting with Windows is not a behaviour default
        var cancelar = Boton("Cancelar");
        cancelar.DialogResult = DialogResult.Cancel;
        CancelButton = cancelar;
        var principales = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
        principales.Controls.Add(aplicar);
        principales.Controls.Add(cancelar);
        var acciones = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1 };
        acciones.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        acciones.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        acciones.Controls.Add(volver, 0, 0);
        acciones.Controls.Add(principales, 1, 0);
        return acciones;
    }

    static Button Boton(string texto, bool primario = false) {
        return new BotonTema { AutoSize = true, Text = texto, Padding = new Padding(9, 3, 9, 3),
            Tag = primario ? "primario" : null };
    }

    void Mostrar(Ajustes ajustes) {
        atajo.Checked = ajustes.Atajo;
        orden.Checked = ajustes.Orden;
        monitores.Checked = ajustes.Monitores;
        colocar.Checked = ajustes.Colocar;
        todas.Checked = ajustes.Todas;
        inicio.Checked = ajustes.Inicio;
    }

    void Guardar() {
        try {
            guardar(new Ajustes { Atajo = atajo.Checked, Orden = orden.Checked, Monitores = monitores.Checked,
                Colocar = colocar.Checked, Todas = todas.Checked, Inicio = inicio.Checked });
            DialogResult = DialogResult.OK;
            Close();
        } catch (Exception ex) {
            aviso.Text = ex.Message;
            aviso.Visible = true;
        }
    }

    protected override void Dispose(bool disposing) {
        base.Dispose(disposing);
        if (disposing) {
            texto.Dispose();
            titulo.Dispose();
        }
    }
}
