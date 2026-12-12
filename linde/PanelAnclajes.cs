using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class TemaLinde {
    public static Color Fondo { get { return SystemInformation.HighContrast ? SystemColors.Control : Color.FromArgb(26, 29, 28); } }
    public static Color Superficie { get { return SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(35, 40, 38); } }
    public static Color Texto { get { return SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(239, 244, 241); } }
    public static Color Secundario { get { return SystemInformation.HighContrast ? SystemColors.ControlText : Color.FromArgb(171, 187, 179); } }
    public static Color Acento { get { return SystemInformation.HighContrast ? SystemColors.Highlight : Color.FromArgb(164, 228, 195); } }
    public static Color SobreAcento { get { return SystemInformation.HighContrast ? SystemColors.HighlightText : Color.FromArgb(21, 43, 32); } }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr ventana, int atributo, ref int valor, int longitud);

    public static void Ventana(Form form) {
        int oscuro = SystemInformation.HighContrast ? 0 : 1;
        DwmSetWindowAttribute(form.Handle, 20, ref oscuro, sizeof(int));
        // Border and title bar follow Linde instead of the Windows accent colour (-1 restores the default).
        int borde = oscuro == 1 ? ColorTranslator.ToWin32(Color.FromArgb(58, 70, 63)) : -1;
        int barra = oscuro == 1 ? ColorTranslator.ToWin32(Fondo) : -1;
        int rotulo = oscuro == 1 ? ColorTranslator.ToWin32(Texto) : -1;
        DwmSetWindowAttribute(form.Handle, 34, ref borde, sizeof(int));
        DwmSetWindowAttribute(form.Handle, 35, ref barra, sizeof(int));
        DwmSetWindowAttribute(form.Handle, 36, ref rotulo, sizeof(int));
    }

    public static void Pintar(Control control) {
        var etiqueta = control.Tag as string;
        control.BackColor = etiqueta == "linea" ? (SystemInformation.HighContrast ? SystemColors.ControlText : Color.FromArgb(58, 70, 63)) :
            control is ListBox || etiqueta == "superficie" ? Superficie : Fondo;
        control.ForeColor = control is Label && etiqueta == "secundario" ? Secundario : Texto;
        foreach (Control hijo in control.Controls) Pintar(hijo);
        var casilla = control as CheckBox;
        if (casilla != null) casilla.UseVisualStyleBackColor = SystemInformation.HighContrast;
        var boton = control as Button;
        if (boton != null) Boton(boton);
    }

    public static void Boton(Button boton) {
        bool contraste = SystemInformation.HighContrast;
        bool primario = boton.Enabled && (boton.Tag as string) == "primario";
        boton.FlatStyle = contraste ? FlatStyle.System : FlatStyle.Flat;
        boton.UseVisualStyleBackColor = contraste;
        boton.BackColor = contraste ? SystemColors.Control : primario ? Acento : Superficie;
        boton.ForeColor = contraste ? SystemColors.ControlText : primario ? SobreAcento : Texto;
        if (contraste) return;
        boton.FlatAppearance.BorderColor = primario ? Acento : boton.Enabled ? Color.FromArgb(90, 106, 98) : Color.FromArgb(58, 70, 63);
        boton.FlatAppearance.MouseOverBackColor = primario ? Color.FromArgb(192, 242, 217) : Color.FromArgb(49, 59, 54);
        boton.FlatAppearance.MouseDownBackColor = primario ? Color.FromArgb(143, 206, 173) : Color.FromArgb(61, 73, 67);
    }

    sealed class ColoresMenu : ProfessionalColorTable {
        public override Color ToolStripDropDownBackground { get { return Superficie; } }
        public override Color MenuBorder { get { return Secundario; } }
        public override Color MenuItemSelected { get { return Color.FromArgb(49, 67, 57); } }
        public override Color MenuItemBorder { get { return Acento; } }
    }

    public static void Menu(ContextMenuStrip menu) {
        bool contraste = SystemInformation.HighContrast;
        menu.Renderer = contraste ? (ToolStripRenderer)new ToolStripSystemRenderer() :
            new ToolStripProfessionalRenderer(new ColoresMenu());
        menu.BackColor = Superficie;
        foreach (ToolStripItem item in menu.Items) item.ForeColor = Texto;
    }
}

sealed class Bandeja : IDisposable {
    readonly NotifyIcon icono;
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly GestorReglas gestor;
    readonly Escritorios escritorios;
    readonly Icon marca;
    readonly Ajustes ajustes;
    readonly Action<Ajustes> guardarAjustes;
    PanelAnclajes panel;

    public Bandeja(GestorReglas gestor, Escritorios escritorios, Ajustes ajustes = null, Action<Ajustes> guardarAjustes = null) {
        this.ajustes = ajustes ?? new Ajustes();
        this.guardarAjustes = guardarAjustes ?? delegate { };
        this.gestor = gestor;
        this.escritorios = escritorios;
        marca = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        menu.ShowImageMargin = false;
        menu.Items.Add("Abrir Linde", null, delegate { Abrir(); });
        menu.Items.Add("Ajustes…", null, delegate { Abrir(); panel.AbrirAjustes(); });
        menu.Items.Add("Salir", null, delegate { Application.Exit(); });
        icono = new NotifyIcon {
            Icon = marca ?? SystemIcons.Application, Text = "Linde", ContextMenuStrip = menu, Visible = true
        };
        menu.Opening += delegate { TemaLinde.Menu(menu); };
        icono.MouseClick += delegate(object sender, MouseEventArgs e) {
            if (e.Button == MouseButtons.Left) Abrir();
        };
    }

    public void Disposicion(Func<string> guardar, Func<string> restaurar) {
        int sitio = menu.Items.Count - 1;      // before "Salir"
        menu.Items.Insert(sitio, new ToolStripMenuItem("Guardar disposición de ventanas", null, delegate { Avisar(guardar); }));
        menu.Items.Insert(sitio + 1, new ToolStripMenuItem("Restaurar disposición guardada", null, delegate { Avisar(restaurar); }));
    }

    public void Actualizaciones(Action buscar) {
        menu.Items.Insert(menu.Items.Count - 1, new ToolStripMenuItem("Buscar actualizaciones…", null, delegate { buscar(); }));
    }

    public void Aviso(string mensaje) { icono.ShowBalloonTip(3000, "Linde", mensaje, ToolTipIcon.None); }

    void Avisar(Func<string> accion) {
        string mensaje;
        try { mensaje = accion(); }
        catch (Exception ex) { mensaje = ex.Message; Principal.Log("Disposición: " + ex.Message); }
        icono.ShowBalloonTip(3000, "Linde", mensaje, ToolTipIcon.None);
    }

    public void Abrir() {
        if (panel == null || panel.IsDisposed) {
            panel = new PanelAnclajes(gestor, escritorios, ajustes, guardarAjustes);
            panel.Icon = marca ?? SystemIcons.Application;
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
        if (marca != null) marca.Dispose();
    }
}

sealed class PanelAnclajes : VentanaLinde {
    readonly GestorReglas gestor;
    readonly Escritorios escritorios;
    readonly ListBox reglas = new ListaVentanas {
        Dock = DockStyle.Fill, BackColor = TemaLinde.Superficie, BorderStyle = BorderStyle.None,
        IntegralHeight = false, AccessibleName = "Ventanas ancladas"
    };
    readonly ToolTip rotulo = new ToolTip();
    int filaRotulo = -1;
    readonly Label estado = new Label {
        AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false, Tag = "secundario", Margin = new Padding(3, 0, 3, 10)
    };
    readonly Label vacio = new Label {
        Dock = DockStyle.Fill, Tag = "superficie", TextAlign = ContentAlignment.MiddleCenter,
        Text = "Aquí aparecerán tus ventanas ancladas."
    };
    readonly CheckBox todos = new CasillaLinde { Text = "&Todos los escritorios", AutoSize = true, Margin = new Padding(3, 2, 3, 10) };
    readonly CheckedListBox lista = new ListaEscritorios {
        Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false, HorizontalScrollbar = true,
        AccessibleName = "Escritorios seleccionados", BorderStyle = BorderStyle.None
    };
    readonly Button anclar = Boton("&Anclar ventana…", true);
    readonly Button aplicar = Boton("&Guardar cambios", true);
    readonly Button quitar = Boton("&Quitar anclaje");
    readonly Button renombrar = Boton("&Renombrar…");
    readonly Button vincular = Boton("&Elegir ventana…");
    readonly Timer refresco = new Timer { Interval = 2000 };
    readonly Button configurar = Boton("A&justes…");
    readonly Label ayuda = new Label { Tag = "secundario", AutoSize = true, Margin = new Padding(3, 13, 3, 3) };
    readonly Ajustes ajustes;
    readonly Action<Ajustes> guardarAjustes;
    bool ajustando;
    Regla seleccion;
    bool actualizando;
    bool listaDisponible;
    string avisoSelector;
    Dictionary<Guid, string> disponibles = new Dictionary<Guid, string>();
    readonly Font titulo = new Font("Segoe UI", 18, FontStyle.Bold);
    readonly Font cuerpoTexto = new Font("Segoe UI", 10);
    readonly Font subtitulo = new Font("Segoe UI", 11, FontStyle.Bold);

    sealed class Opcion<T> {
        public readonly T Valor;
        readonly string etiqueta;
        public Opcion(T valor, string etiqueta) { Valor = valor; this.etiqueta = etiqueta; }
        public override string ToString() { return etiqueta; }
    }

    public PanelAnclajes(GestorReglas gestor, Escritorios escritorios, Ajustes ajustes, Action<Ajustes> guardarAjustes) {
        this.ajustes = ajustes;
        this.guardarAjustes = guardarAjustes;
        this.gestor = gestor;
        this.escritorios = escritorios;
        Text = "Linde";
        Font = cuerpoTexto;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(790, 445);
        MinimumSize = new Size(660, 430);

        var cuerpo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Padding = new Padding(22, 18, 22, 14) };
        cuerpo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
        cuerpo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        cuerpo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        cuerpo.Controls.Add(new Label { Text = "Ventanas ancladas", Font = titulo, AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        var cabeceraAcciones = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, WrapContents = false };
        cabeceraAcciones.Controls.Add(configurar);
        cabeceraAcciones.Controls.Add(anclar);
        cuerpo.Controls.Add(cabeceraAcciones, 1, 0);
        var separador = new Label { Height = 1, Dock = DockStyle.Fill, Margin = new Padding(3, 10, 3, 12), Tag = "linea" };
        cuerpo.Controls.Add(separador, 0, 1);
        cuerpo.SetColumnSpan(separador, 2);
        cuerpo.Controls.Add(Cabecera("Ventanas"), 0, 2);
        var cabeceraDetalle = Cabecera("Escritorios donde aparece");
        cabeceraDetalle.Margin = new Padding(15, 2, 3, 9);
        cuerpo.Controls.Add(cabeceraDetalle, 1, 2);
        var lateral = new Panel { Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 0), Tag = "superficie" };
        lateral.Controls.Add(reglas);
        lateral.Controls.Add(vacio);
        cuerpo.Controls.Add(lateral, 0, 3);
        cuerpo.Controls.Add(DisposicionDetalle(), 1, 3);
        MostrarAyuda();
        cuerpo.Controls.Add(ayuda, 0, 4);
        cuerpo.SetColumnSpan(ayuda, 2);
        Controls.Add(cuerpo);
        estado.Parent.Resize += delegate {
            estado.MaximumSize = new Size(Math.Max(1, estado.Parent.ClientSize.Width - estado.Margin.Horizontal - 2), 0);
        };
        TemaLinde.Pintar(this);

        reglas.SelectedIndexChanged += delegate {
            if (actualizando) return;
            avisoSelector = null;
            var opcion = reglas.SelectedItem as Opcion<Regla>;
            seleccion = opcion == null ? null : opcion.Valor;
            CargarEscritorios();
        };
        todos.CheckedChanged += delegate {
            if (actualizando) return;
            avisoSelector = null;
            ActualizarControles();
        };
        lista.ItemCheck += delegate(object sender, ItemCheckEventArgs e) {
            if (actualizando) return;
            avisoSelector = null;
            BeginInvoke(new Action(ActualizarControles));
        };
        aplicar.Click += delegate { Aplicar(); };
        configurar.Click += delegate { AbrirAjustes(); };
        anclar.Click += delegate { ElegirVentana(true); };
        quitar.Click += delegate {
            if (seleccion != null) Ejecutar(delegate { gestor.Quitar(seleccion); });
        };
        vincular.Click += delegate { ElegirVentana(false); };
        renombrar.Click += delegate { Renombrar(); };
        reglas.DoubleClick += delegate { Renombrar(); };
        reglas.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.F2) Renombrar(); };
        reglas.MouseMove += delegate(object sender, MouseEventArgs e) {
            int fila = reglas.IndexFromPoint(e.Location);
            if (fila == filaRotulo) return;
            filaRotulo = fila;
            var opcion = fila < 0 || fila >= reglas.Items.Count ? null : (Opcion<Regla>)reglas.Items[fila];
            rotulo.SetToolTip(reglas, opcion == null ? "" : opcion.Valor.Nombre);
        };
        refresco.Tick += delegate { Refrescar(); };
        Refrescar();
        refresco.Start();
    }

    void MostrarAyuda() {
        ayuda.Text = ajustes.Atajo ? "Win + Alt + A  ·  Anclar o soltar la ventana activa" :
            "El atajo Win + Alt + A está desactivado";
    }

    public void AbrirAjustes() {
        if (ajustando) return;
        ajustando = true;
        rotulo.Hide(reglas);
        try {
            using (var dialogo = new FormAjustes(ajustes, guardarAjustes)) {
                dialogo.Icon = Icon;
                dialogo.ShowDialog(this);
            }
            MostrarAyuda();
        } finally { ajustando = false; }
    }

    Label Cabecera(string texto) {
        return new Label { Text = texto, AutoSize = true, Font = subtitulo, Margin = new Padding(3, 2, 3, 9) };
    }

    TableLayoutPanel DisposicionDetalle() {
        var detalle = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = new Padding(12, 0, 0, 0) };
        detalle.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detalle.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detalle.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detalle.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        detalle.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detalle.Controls.Add(estado, 0, 0);
        detalle.Controls.Add(vincular, 0, 1);
        detalle.Controls.Add(todos, 0, 2);
        detalle.Controls.Add(lista, 0, 3);
        var acciones = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
        acciones.Controls.Add(aplicar);
        acciones.Controls.Add(renombrar);
        acciones.Controls.Add(quitar);
        detalle.Controls.Add(acciones, 0, 4);
        return detalle;
    }

    static Button Boton(string texto, bool primario = false) {
        var boton = new BotonTema { AutoSize = true, Text = texto, Padding = new Padding(9, 3, 9, 3), Tag = primario ? "primario" : null };
        boton.EnabledChanged += delegate { TemaLinde.Boton(boton); };
        return boton;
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
                filaRotulo = -1;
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
        string nombre = string.IsNullOrEmpty(regla.Alias) ? regla.Nombre : regla.Alias;
        return regla.Ventana == IntPtr.Zero ? nombre + " (pendiente)" : nombre;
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
            lista.HorizontalExtent = ancho + lista.ItemHeight + 12;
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
        renombrar.Enabled = hayRegla;
        vincular.Visible = pendiente;
        vacio.Visible = !hayRegla;
        reglas.Visible = hayRegla;
        if (!hayRegla) {
            estado.Text = avisoSelector ?? "Elige «Anclar ventana…» para añadir la primera.";
            aplicar.Enabled = false;
            return;
        }

        var ids = todos.Checked ? new List<Guid>() : Marcados();
        bool cambios = !new HashSet<Guid>(seleccion.Escritorios).SetEquals(ids);
        aplicar.Enabled = cambios && (todos.Checked || listaDisponible && ids.Count > 0);
        int existentes = seleccion.Escritorios.FindAll(disponibles.ContainsKey).Count;
        if (avisoSelector != null) estado.Text = avisoSelector;
        else if (!listaDisponible) estado.Text = "Windows no ofrece la lista de escritorios ahora mismo.";
        else if (seleccion.Escritorios.Count > 0 && existentes == 0) estado.Text = "Elige un escritorio para sustituir los que se eliminaron.";
        else if (existentes < seleccion.Escritorios.Count) estado.Text = "Hay escritorios eliminados en la selección guardada.";
        else if (cambios && (todos.Checked || ids.Count > 0)) estado.Text = "Cambios sin guardar";
        else if (!todos.Checked && ids.Count == 0) estado.Text = "Selecciona al menos un escritorio.";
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

    void ElegirVentana(bool nueva) {
        var regla = seleccion;
        if (!nueva && regla == null) return;
        avisoSelector = null;
        try {
            var candidatas = nueva ? gestor.DisponiblesParaAnclar() : gestor.Candidatas(regla);
            if (candidatas.Count == 0) {
                avisoSelector = nueva ? "Abre una ventana en este escritorio e inténtalo de nuevo." :
                    "Abre la aplicación para poder vincular su ventana.";
                ActualizarControles();
                return;
            }
            using (var dialogo = new VentanaLinde { Text = nueva ? "Anclar ventana" : "Elegir ventana", StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(520, 325), MinimumSize = new Size(400, 240), ShowInTaskbar = false,
                AutoScaleMode = AutoScaleMode.Dpi, Font = cuerpoTexto, Icon = Icon }) {
                var opciones = new ListaVentanas {
                    Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true, BorderStyle = BorderStyle.None,
                    AccessibleName = nueva ? "Ventanas disponibles" : "Ventanas de " + regla.Nombre
                };
                int ancho = 0;
                foreach (var par in candidatas) opciones.Items.Add(new Opcion<IntPtr>(par.Key, par.Value));
                foreach (string etiqueta in candidatas.Values)
                    ancho = Math.Max(ancho, TextRenderer.MeasureText(etiqueta, cuerpoTexto).Width);
                opciones.HorizontalExtent = ancho + 22;
                opciones.SelectedIndex = 0;
                var aceptar = Boton(nueva ? "&Anclar" : "&Vincular", true);
                aceptar.DialogResult = DialogResult.OK;
                var cancelar = Boton("&Cancelar");
                cancelar.DialogResult = DialogResult.Cancel;
                var acciones = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 10, 0, 0) };
                acciones.Controls.Add(cancelar);
                acciones.Controls.Add(aceptar);
                dialogo.AcceptButton = aceptar;
                dialogo.CancelButton = cancelar;
                var contenido = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(16) };
                contenido.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                contenido.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                contenido.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                contenido.Controls.Add(Cabecera(nueva ? "Ventanas de este escritorio" : "Elige la ventana que quieres recuperar"), 0, 0);
                contenido.Controls.Add(opciones, 0, 1);
                contenido.Controls.Add(acciones, 0, 2);
                dialogo.Controls.Add(contenido);
                TemaLinde.Pintar(dialogo);
                dialogo.ActiveControl = opciones;
                opciones.DoubleClick += delegate { if (opciones.SelectedIndex >= 0) dialogo.DialogResult = DialogResult.OK; };
                if (dialogo.ShowDialog(this) != DialogResult.OK) return;
                var elegida = (Opcion<IntPtr>)opciones.SelectedItem;
                Ejecutar(delegate {
                    if (nueva) {
                        var creada = gestor.AnclarSeleccionada(elegida.Valor);
                        Refrescar();
                        reglas.SelectedIndex = gestor.Reglas.IndexOf(creada);
                    } else gestor.Vincular(regla, elegida.Valor);
                });
            }
        } catch (Exception ex) { MostrarError(ex.Message); }
        finally { if (nueva) gestor.CerrarSelectorAnclaje(); }
    }

    // A window that matches more than one saved place: which one is it? -1 leaves it where it opened.
    public static int PreguntarSitio(List<Disposicion.Sitio> sitios, Func<Guid, string> escritorio) {
        using (var fuente = new Font("Segoe UI", 10))
        using (var subtitulo = new Font("Segoe UI", 11, FontStyle.Bold))
        using (var dialogo = new VentanaLinde {
            Text = "Colocar la ventana", StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(560, 330), MinimumSize = new Size(420, 250), ShowInTaskbar = true,
            AutoScaleMode = AutoScaleMode.Dpi, Font = fuente
        }) {
            var opciones = new ListaVentanas {
                Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true,
                BorderStyle = BorderStyle.None, AccessibleName = "Dónde estaba la ventana"
            };
            int ancho = 0;
            foreach (var s in sitios) {
                string etiqueta = "'" + s.Titulo + "' — " + s.L + ", " + s.T + "  " + s.W + "×" + s.H +
                    (s.Maximizada ? " (maximizada)" : "") +
                    (s.Escritorio == Guid.Empty ? "" : " · " + escritorio(s.Escritorio));
                opciones.Items.Add(new Opcion<Disposicion.Sitio>(s, etiqueta));
                ancho = Math.Max(ancho, TextRenderer.MeasureText(etiqueta, fuente).Width);
            }
            opciones.HorizontalExtent = ancho + 22;
            opciones.SelectedIndex = 0;
            var aceptar = new BotonTema { AutoSize = true, Text = "&Colocar", Padding = new Padding(9, 3, 9, 3), Tag = "primario" };
            aceptar.DialogResult = DialogResult.OK;
            var dejar = new BotonTema { AutoSize = true, Text = "&Dejar donde está", Padding = new Padding(9, 3, 9, 3) };
            dejar.DialogResult = DialogResult.Cancel;
            dialogo.AcceptButton = aceptar;
            dialogo.CancelButton = dejar;
            var acciones = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 10, 0, 0) };
            acciones.Controls.Add(dejar);
            acciones.Controls.Add(aceptar);
            var contenido = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(16) };
            contenido.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            contenido.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            contenido.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            contenido.Controls.Add(new Label {
                Text = "Esta ventana encaja con varias posiciones guardadas. ¿Dónde estaba?", AutoSize = true,
                Font = subtitulo, Margin = new Padding(3, 2, 3, 9)
            }, 0, 0);
            contenido.Controls.Add(opciones, 0, 1);
            contenido.Controls.Add(acciones, 0, 2);
            dialogo.Controls.Add(contenido);
            TemaLinde.Pintar(dialogo);
            dialogo.ActiveControl = opciones;
            opciones.DoubleClick += delegate { if (opciones.SelectedIndex >= 0) dialogo.DialogResult = DialogResult.OK; };
            if (dialogo.ShowDialog() != DialogResult.OK) return -1;
            return opciones.SelectedIndex;
        }
    }

    // A newer version was published: one question, and the update runs on its own.
    public static bool PreguntarActualizacion(string version, string actual) {
        using (var fuente = new Font("Segoe UI", 10))
        using (var subtitulo = new Font("Segoe UI", 11, FontStyle.Bold))
        using (var dialogo = new VentanaLinde {
            Text = "Actualizar Linde", StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(520, 240), MinimumSize = new Size(420, 210), ShowInTaskbar = true,
            AutoScaleMode = AutoScaleMode.Dpi, Font = fuente
        }) {
            var aceptar = new BotonTema { AutoSize = true, Text = "&Actualizar", Padding = new Padding(9, 3, 9, 3), Tag = "primario" };
            aceptar.DialogResult = DialogResult.OK;
            var luego = new BotonTema { AutoSize = true, Text = "Más &tarde", Padding = new Padding(9, 3, 9, 3) };
            luego.DialogResult = DialogResult.Cancel;
            dialogo.AcceptButton = aceptar;
            dialogo.CancelButton = luego;
            var acciones = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 10, 0, 0) };
            acciones.Controls.Add(luego);
            acciones.Controls.Add(aceptar);
            var contenido = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(16) };
            contenido.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            contenido.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            contenido.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            contenido.Controls.Add(new Label {
                Text = "Hay una versión nueva de Linde: la " + version + ".", AutoSize = true,
                Font = subtitulo, Margin = new Padding(3, 2, 3, 9)
            }, 0, 0);
            contenido.Controls.Add(new Label {
                Text = "Tienes la " + actual + ". Se descargará el instalador, se comprobará antes de ejecutarlo y se " +
                    "instalará. Linde se cerrará y volverá a abrirse al terminar.",
                AutoSize = true, Dock = DockStyle.Top, Tag = "secundario", Margin = new Padding(3, 0, 3, 3)
            }, 0, 1);
            contenido.Controls.Add(acciones, 0, 2);
            dialogo.Controls.Add(contenido);
            TemaLinde.Pintar(dialogo);
            dialogo.ActiveControl = aceptar;
            return dialogo.ShowDialog() == DialogResult.OK;
        }
    }

    void Renombrar() {
        var regla = seleccion;
        if (regla == null) return;
        rotulo.Hide(reglas);
        using (var dialogo = new VentanaLinde { Text = "Renombrar", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(460, 170), ShowInTaskbar = false, MaximizeBox = false, MinimizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog, AutoScaleMode = AutoScaleMode.Dpi, Font = cuerpoTexto, Icon = Icon }) {
            var nombre = new TextBox { Dock = DockStyle.Fill, Text = regla.Alias ?? "", MaxLength = 80,
                BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Nombre en Linde" };
            var aceptar = Boton("&Guardar", true);
            aceptar.DialogResult = DialogResult.OK;
            var cancelar = Boton("&Cancelar");
            cancelar.DialogResult = DialogResult.Cancel;
            var acciones = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 10, 0, 0) };
            acciones.Controls.Add(cancelar);
            acciones.Controls.Add(aceptar);
            var contenido = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(16, 12, 16, 12) };
            contenido.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            contenido.Controls.Add(new Label { Text = "Nombre (vacío: el título de la ventana)", AutoSize = true, Tag = "secundario" }, 0, 0);
            contenido.Controls.Add(nombre, 0, 1);
            contenido.Controls.Add(acciones, 0, 2);
            dialogo.Controls.Add(contenido);
            dialogo.AcceptButton = aceptar;
            dialogo.CancelButton = cancelar;
            TemaLinde.Pintar(dialogo);
            nombre.BackColor = TemaLinde.Superficie;
            dialogo.ActiveControl = nombre;
            if (dialogo.ShowDialog(this) != DialogResult.OK) return;
            Ejecutar(delegate { gestor.Renombrar(regla, nombre.Text); });
        }
    }

    void Ejecutar(Action accion) {
        try {
            avisoSelector = null;
            accion();
            Refrescar();
            CargarEscritorios();
        } catch (Exception ex) { MostrarError(ex.Message); }
    }

    void MostrarError(string mensaje) {
        MessageBox.Show(this, mensaje, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    protected override void Dispose(bool disposing) {
        if (disposing) { refresco.Dispose(); rotulo.Dispose(); }
        base.Dispose(disposing);
        if (disposing) {
            titulo.Dispose();
            subtitulo.Dispose();
            cuerpoTexto.Dispose();
        }
    }
}
