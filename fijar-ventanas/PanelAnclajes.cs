using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

sealed class Bandeja : IDisposable {
    readonly NotifyIcon icono;
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly GestorReglas gestor;
    readonly Escritorios escritorios;
    PanelAnclajes panel;

    public Bandeja(GestorReglas gestor, Escritorios escritorios) {
        this.gestor = gestor;
        this.escritorios = escritorios;
        menu.Items.Add("Ventanas ancladas…", null, delegate { Abrir(); });
        menu.Items.Add("Salir", null, delegate { Application.Exit(); });
        icono = new NotifyIcon {
            Icon = SystemIcons.Application, Text = "Fijar ventanas", ContextMenuStrip = menu, Visible = true
        };
        icono.MouseClick += delegate(object sender, MouseEventArgs e) {
            if (e.Button == MouseButtons.Left) Abrir();
        };
    }

    public void Abrir() {
        if (panel == null || panel.IsDisposed) {
            panel = new PanelAnclajes(gestor, escritorios);
            panel.Show();
        } else {
            Guid actual = escritorios.Actual();
            if (actual != Guid.Empty) escritorios.Situar(panel.Handle, new List<Guid> { actual });
        }
        if (panel.WindowState == FormWindowState.Minimized) panel.WindowState = FormWindowState.Normal;
        // A hidden startup launch can suppress the first native ShowWindow request.
        // WinForms may already report Visible while the native window is still hidden.
        if (!panel.Visible) panel.Show();
        if (!Nat.IsWindowVisible(panel.Handle)) Nat.ShowWindow(panel.Handle, 5);
        panel.Activate();
    }

    public void Dispose() {
        if (panel != null) panel.Dispose();
        icono.Visible = false;
        icono.Dispose();
        menu.Dispose();
    }
}

sealed class PanelAnclajes : Form {
    readonly GestorReglas gestor;
    readonly Escritorios escritorios;
    readonly ListBox reglas = new ListBox {
        Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true, AccessibleName = "Ventanas ancladas"
    };
    readonly Label estado = new Label { AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false };
    readonly CheckBox todos = new CheckBox { Text = "&Todos los escritorios", AutoSize = true };
    readonly CheckedListBox lista = new CheckedListBox {
        Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false, HorizontalScrollbar = true,
        AccessibleName = "Escritorios seleccionados"
    };
    readonly Button aplicar = Boton("&Aplicar");
    readonly Button quitar = Boton("&Quitar anclaje");
    readonly Button vincular = Boton("&Elegir ventana…");
    readonly Timer refresco = new Timer { Interval = 2000 };
    Regla seleccion;
    bool actualizando;
    bool listaDisponible;
    Dictionary<Guid, string> disponibles = new Dictionary<Guid, string>();

    sealed class Opcion<T> {
        public readonly T Valor;
        readonly string etiqueta;
        public Opcion(T valor, string etiqueta) { Valor = valor; this.etiqueta = etiqueta; }
        public override string ToString() { return etiqueta; }
    }

    public PanelAnclajes(GestorReglas gestor, Escritorios escritorios) {
        this.gestor = gestor;
        this.escritorios = escritorios;
        Text = "Ventanas ancladas";
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(620, 340);
        MinimumSize = new Size(540, 320);

        var cuerpo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(12) };
        cuerpo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        cuerpo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cuerpo.Controls.Add(new Label { Text = "Ventanas", AutoSize = true }, 0, 0);
        cuerpo.Controls.Add(new Label { Text = "Escritorios donde aparece", AutoSize = true }, 1, 0);
        cuerpo.Controls.Add(reglas, 0, 1);
        cuerpo.Controls.Add(DisposicionDetalle(), 1, 1);
        var ayuda = new Label { Text = "Win + Alt + A ancla o suelta la ventana activa.", AutoSize = true, Margin = new Padding(3, 10, 3, 3) };
        cuerpo.Controls.Add(ayuda, 0, 2);
        cuerpo.SetColumnSpan(ayuda, 2);
        Controls.Add(cuerpo);

        reglas.SelectedIndexChanged += delegate {
            if (actualizando) return;
            var opcion = reglas.SelectedItem as Opcion<Regla>;
            seleccion = opcion == null ? null : opcion.Valor;
            CargarEscritorios();
        };
        todos.CheckedChanged += delegate { if (!actualizando) ActualizarControles(); };
        lista.ItemCheck += delegate(object sender, ItemCheckEventArgs e) {
            if (!actualizando) BeginInvoke(new Action(ActualizarControles));
        };
        aplicar.Click += delegate { Aplicar(); };
        quitar.Click += delegate {
            if (seleccion != null) Ejecutar(delegate { gestor.Quitar(seleccion); });
        };
        vincular.Click += delegate { ElegirVentana(); };
        refresco.Tick += delegate { Refrescar(); };
        Refrescar();
        refresco.Start();
    }

    TableLayoutPanel DisposicionDetalle() {
        var detalle = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = new Padding(4, 0, 0, 0) };
        detalle.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detalle.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detalle.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detalle.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        detalle.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detalle.Controls.Add(estado, 0, 0);
        detalle.Controls.Add(vincular, 0, 1);
        detalle.Controls.Add(todos, 0, 2);
        detalle.Controls.Add(lista, 0, 3);
        var acciones = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        acciones.Controls.Add(aplicar);
        acciones.Controls.Add(quitar);
        detalle.Controls.Add(acciones, 0, 4);
        return detalle;
    }

    static Button Boton(string texto) {
        return new Button { AutoSize = true, Text = texto, Padding = new Padding(4, 0, 4, 0) };
    }

    void Refrescar() {
        var anterior = seleccion;
        var filas = gestor.Reglas;
        bool cambiaron = filas.Count != reglas.Items.Count;
        for (int i = 0; !cambiaron && i < filas.Count; i++) {
            var actual = (Opcion<Regla>)reglas.Items[i];
            cambiaron = filas[i] != actual.Valor || Etiqueta(filas[i]) != actual.ToString();
        }
        if (cambiaron) {
            actualizando = true;
            reglas.BeginUpdate();
            try {
                reglas.Items.Clear();
                foreach (var regla in filas) reglas.Items.Add(new Opcion<Regla>(regla, Etiqueta(regla)));
                if (!filas.Contains(seleccion)) seleccion = filas.Count == 0 ? null : filas[0];
                reglas.SelectedIndex = seleccion == null ? -1 : filas.IndexOf(seleccion);
            } finally {
                reglas.EndUpdate();
                actualizando = false;
            }
        }
        var nuevos = escritorios.Lista();
        if (anterior != seleccion) CargarEscritorios(nuevos);
        else if (nuevos.Count > 0 && !MismosEscritorios(nuevos))
            MostrarEscritorios(nuevos, todos.Checked, Marcados());
        else {
            listaDisponible = nuevos.Count > 0;
            ActualizarControles();
        }
    }

    static string Etiqueta(Regla regla) {
        return regla.Ventana == IntPtr.Zero ? regla.Nombre + " (pendiente)" : regla.Nombre;
    }

    bool MismosEscritorios(Dictionary<Guid, string> nuevos) {
        if (disponibles.Count != nuevos.Count) return false;
        foreach (var par in nuevos) {
            string nombre;
            if (!disponibles.TryGetValue(par.Key, out nombre) || nombre != par.Value) return false;
        }
        return true;
    }

    void CargarEscritorios(Dictionary<Guid, string> nuevos = null) {
        var ids = seleccion == null ? new List<Guid>() : seleccion.Escritorios;
        MostrarEscritorios(nuevos ?? escritorios.Lista(), seleccion != null && ids.Count == 0, ids);
    }

    void MostrarEscritorios(Dictionary<Guid, string> nuevos, bool todosMarcado, List<Guid> ids) {
        listaDisponible = nuevos.Count > 0;
        disponibles = nuevos;
        actualizando = true;
        lista.BeginUpdate();
        try {
            todos.Checked = todosMarcado;
            lista.Items.Clear();
            int ancho = 0;
            foreach (var par in nuevos) {
                lista.Items.Add(new Opcion<Guid>(par.Key, par.Value), ids.Contains(par.Key));
                ancho = Math.Max(ancho, TextRenderer.MeasureText(par.Value, lista.Font).Width);
            }
            lista.HorizontalExtent = ancho + SystemInformation.MenuCheckSize.Width + 6;
        } finally {
            lista.EndUpdate();
            actualizando = false;
        }
        ActualizarControles();
    }

    List<Guid> Marcados() {
        var ids = new List<Guid>();
        foreach (Opcion<Guid> opcion in lista.CheckedItems) ids.Add(opcion.Valor);
        return ids;
    }

    void ActualizarControles() {
        bool hayRegla = seleccion != null;
        bool pendiente = hayRegla && seleccion.Ventana == IntPtr.Zero;
        todos.Enabled = hayRegla;
        lista.Enabled = hayRegla && !todos.Checked && listaDisponible;
        quitar.Enabled = hayRegla;
        vincular.Visible = pendiente;
        if (!hayRegla) {
            estado.Text = "Todavía no hay ventanas ancladas.";
            aplicar.Enabled = false;
            return;
        }

        var ids = todos.Checked ? new List<Guid>() : Marcados();
        aplicar.Enabled = (todos.Checked || listaDisponible && ids.Count > 0) && !new HashSet<Guid>(seleccion.Escritorios).SetEquals(ids);
        int existentes = seleccion.Escritorios.FindAll(disponibles.ContainsKey).Count;
        if (!listaDisponible) estado.Text = "Windows no ofrece la lista de escritorios ahora mismo.";
        else if (seleccion.Escritorios.Count > 0 && existentes == 0) estado.Text = "Elige un escritorio para sustituir los que se eliminaron.";
        else if (existentes < seleccion.Escritorios.Count) estado.Text = "Hay escritorios eliminados en la selección guardada.";
        else estado.Text = seleccion.Estado;
    }

    void Aplicar() {
        if (seleccion == null) return;
        var ids = todos.Checked ? new List<Guid>() : Marcados();
        if (!todos.Checked) {
            var actuales = escritorios.Lista();
            if (ids.Count == 0 || ids.Exists(id => !actuales.ContainsKey(id))) {
                Refrescar();
                MostrarError("Los escritorios han cambiado. Revisa la selección.");
                return;
            }
        }
        Ejecutar(delegate { gestor.Configurar(seleccion, ids); });
    }

    void ElegirVentana() {
        if (seleccion == null) return;
        var regla = seleccion;
        try {
            var candidatas = gestor.Candidatas(regla);
            if (candidatas.Count == 0) {
                MessageBox.Show(this, "Abre la aplicación para que aparezca aquí su ventana.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var dialogo = new Form { Text = "Elegir ventana", StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(440, 220), MinimumSize = new Size(360, 180), ShowInTaskbar = false, AutoScaleMode = AutoScaleMode.Dpi }) {
                var opciones = new ListBox {
                    Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true, AccessibleName = "Ventanas de " + regla.Nombre
                };
                foreach (var par in candidatas) opciones.Items.Add(new Opcion<IntPtr>(par.Key, par.Value));
                opciones.SelectedIndex = 0;
                var aceptar = Boton("&Vincular");
                aceptar.DialogResult = DialogResult.OK;
                var cancelar = Boton("&Cancelar");
                cancelar.DialogResult = DialogResult.Cancel;
                var acciones = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft };
                acciones.Controls.Add(cancelar);
                acciones.Controls.Add(aceptar);
                dialogo.AcceptButton = aceptar;
                dialogo.CancelButton = cancelar;
                dialogo.Controls.Add(opciones);
                dialogo.Controls.Add(acciones);
                if (dialogo.ShowDialog(this) != DialogResult.OK) return;
                var elegida = (Opcion<IntPtr>)opciones.SelectedItem;
                Ejecutar(delegate { gestor.Vincular(regla, elegida.Valor); });
            }
        } catch (Exception ex) { MostrarError(ex.Message); }
    }

    void Ejecutar(Action accion) {
        try {
            accion();
            Refrescar();
            CargarEscritorios();
        } catch (Exception ex) { MostrarError(ex.Message); }
    }

    void MostrarError(string mensaje) {
        MessageBox.Show(this, mensaje, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    protected override void Dispose(bool disposing) {
        if (disposing) refresco.Dispose();
        base.Dispose(disposing);
    }
}
