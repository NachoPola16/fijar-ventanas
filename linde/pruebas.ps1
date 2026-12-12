# Compile the production rule manager and exercise it with disposable windows and settings.
param([switch]$Escritorios)
$ErrorActionPreference = 'Stop'
$pruebasDir = Join-Path ([IO.Path]::GetTempPath()) ('linde-pruebas-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $pruebasDir | Out-Null
try {
    $codigo = Join-Path $pruebasDir 'Pruebas.cs'
    $exe = Join-Path $pruebasDir 'Pruebas.exe'
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $fuentes = 'Linde.cs','Escritorios.cs','Reglas.cs','Rutas.cs','Disposicion.cs','AtajoEscritorios.cs','VentanaLinde.cs','Ajustes.cs','ControlesLinde.cs','FormAjustes.cs','PanelAnclajes.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
    $fuentes += $codigo
    $fuentePruebas = @"
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Pruebas {
    sealed class VentanaPrueba : Form {
        protected override bool ShowWithoutActivation { get { return true; } }
    }

    sealed class ProcesoVentana : IDisposable {
        readonly Process proceso;
        public readonly IntPtr Handle;

        public ProcesoVentana(string titulo) {
            var info = new ProcessStartInfo(typeof(Pruebas).Assembly.Location, "--ventana " + titulo) {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            };
            proceso = Process.Start(info);
            try {
                var saludo = proceso.StandardOutput.ReadLineAsync();
                Verificar(saludo.Wait(5000), "tiempo de espera al crear la ventana " + titulo);
                long handle;
                Verificar(long.TryParse(saludo.Result, out handle), "ventana iniciada " + titulo);
                Handle = new IntPtr(handle);
                Verificar(Nat.IsWindowVisible(Handle), "ventana visible " + titulo);
            } catch {
                Dispose();
                throw;
            }
        }

        public void Dispose() {
            if (!proceso.HasExited) {
                if (Handle != IntPtr.Zero) Nat.PostMessage(Handle, 0x0010, IntPtr.Zero, IntPtr.Zero);
                if (!proceso.WaitForExit(2000)) {
                    proceso.Kill();
                    proceso.WaitForExit();
                }
            }
            proceso.Dispose();
        }
    }

    sealed class AnclajesPrueba {
        public readonly Dictionary<IntPtr, bool> Estado = new Dictionary<IntPtr, bool>();

        public bool? Consultar(IntPtr hwnd) {
            bool valor;
            if (Estado.TryGetValue(hwnd, out valor)) return valor;
            return null;
        }

        public bool Cambiar(IntPtr hwnd, bool anclada) {
            if (!Estado.ContainsKey(hwnd)) return false;
            Estado[hwnd] = anclada;
            return true;
        }

    }

    static void Verificar(bool esperado, string detalle) {
        if (!esperado) throw new InvalidOperationException(detalle);
    }

    static void Hasta(Func<bool> condicion, string detalle) {
        var espera = Stopwatch.StartNew();
        do {
            if (condicion()) return;
            Thread.Sleep(100);
        } while (espera.ElapsedMilliseconds < 5000);
        Verificar(false, detalle);
    }

    static void CicloHasta(GestorReglas gestor, Func<bool> condicion, string detalle) {
        Hasta(delegate { gestor.Ciclo(); return condicion(); }, detalle);
    }

    static void PersistenciaYAmbiguedad(Escritorios escritorios, string ruta) {
        var nativas = new AnclajesPrueba();
        var gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
        using (var original = new ProcesoVentana("Original")) {
            nativas.Estado.Add(original.Handle, false);
            Verificar(gestor.Alternar(original.Handle, false) == 0, "Win+Alt+A ancla la ventana");
            Verificar(gestor.Alternar(original.Handle, true) == 10, "estado de ventana anclada");
            Verificar(gestor.Reglas.Count == 1 && File.Exists(ruta), "la regla se guarda de inmediato");
            var reiniciado = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
            CicloHasta(reiniciado, delegate {
                return reiniciado.Activas.Contains(original.Handle);
            }, "un residente nuevo recupera la ventana aun abierta");
            nativas.Estado.Remove(original.Handle);
        }

        gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
        Verificar(gestor.Reglas.Count == 1, "la regla permanece aunque la aplicacion este cerrada");
        using (var reabierta = new ProcesoVentana("TituloDistinto")) {
            nativas.Estado.Add(reabierta.Handle, false);
            CicloHasta(gestor, delegate { return nativas.Estado[reabierta.Handle]; },
                "la aplicacion reabierta se recupera con un titulo distinto");
            nativas.Estado.Remove(reabierta.Handle);
        }

        using (var primera = new ProcesoVentana("Primera"))
        using (var segunda = new ProcesoVentana("Segunda")) {
            nativas.Estado.Add(primera.Handle, false);
            nativas.Estado.Add(segunda.Handle, false);
            gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
            var regla = gestor.Reglas[0];
            CicloHasta(gestor, delegate { return gestor.Candidatas(regla).Count == 2; },
                "se ofrecen las dos ventanas coincidentes");
            Verificar(regla.Ventana == IntPtr.Zero && !nativas.Estado[primera.Handle] && !nativas.Estado[segunda.Handle],
                "la coincidencia ambigua queda pendiente hasta elegir una ventana");
            gestor.Vincular(regla, segunda.Handle);
            CicloHasta(gestor, delegate { return nativas.Estado[segunda.Handle]; }, "se ancla la ventana elegida");
            Verificar(!nativas.Estado[primera.Handle], "la otra ventana sigue libre");

            Verificar(gestor.Alternar(segunda.Handle, false) == 0, "Win+Alt+A quita la regla activa");
            Verificar(!nativas.Estado[segunda.Handle] && gestor.Alternar(segunda.Handle, true) == 11,
                "se retira tambien el anclaje nativo");
            gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
            Verificar(gestor.Reglas.Count == 0, "la baja se conserva tras reiniciar");
        }
        Console.WriteLine("OK persistencia, reapertura, coincidencia ambigua, eleccion manual y baja");
    }

    static void MismaVentanaTrasReiniciar(Escritorios escritorios, string ruta) {
        var nativas = new AnclajesPrueba();
        var gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
        using (var primera = new ProcesoVentana("Video"))
        using (var segunda = new ProcesoVentana("Video")) {
            nativas.Estado.Add(primera.Handle, false);
            nativas.Estado.Add(segunda.Handle, false);
            Verificar(gestor.Alternar(segunda.Handle, false) == 0, "anclaje de una de dos ventanas iguales");
            nativas.Estado[segunda.Handle] = false;
            gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
            CicloHasta(gestor, delegate { return nativas.Estado[segunda.Handle]; }, "se reconoce la ventana, no el titulo");
            Verificar(!nativas.Estado[primera.Handle] && gestor.Reglas[0].Ventana == segunda.Handle, "la otra no se toca");
        }
        Console.WriteLine("OK same window recognised after restarting the resident");
    }

    static void ImportarAnclajeExistente(Escritorios escritorios, string ruta) {
        var nativas = new AnclajesPrueba();
        var gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
        using (var ventana = new ProcesoVentana("AncladaAntes")) {
            nativas.Estado.Add(ventana.Handle, true);
            CicloHasta(gestor, delegate { return gestor.Reglas.Count == 1; }, "se importa el anclaje nativo existente");
            Verificar(gestor.Activas.Contains(ventana.Handle), "el anclaje importado queda activo");
        }
        gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
        Verificar(gestor.Reglas.Count == 1, "la regla importada se conserva en disco");
        gestor.Quitar(gestor.Reglas[0]);
        gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
        Verificar(gestor.Reglas.Count == 0, "se quita una regla aunque su ventana este cerrada");
        Console.WriteLine("OK importacion de anclaje nativo y baja con la ventana cerrada");
    }

    static void AlcanceYGuardadoFallido(Escritorios escritorios, string ruta) {
        var nativas = new AnclajesPrueba();
        var gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
        var actual = escritorios.Actual();
        Verificar(actual != Guid.Empty && escritorios.Lista().ContainsKey(actual), "se reconoce el escritorio actual");
        using (var ventana = new ProcesoVentana("Alcance")) {
            nativas.Estado.Add(ventana.Handle, false);
            Verificar(gestor.Alternar(ventana.Handle, false) == 0, "anclaje inicial");
            var regla = gestor.Reglas[0];
            gestor.Configurar(regla, new List<Guid> { actual, actual });
            Verificar(nativas.Estado[ventana.Handle], "en un escritorio permitido la ventana sigue anclada");
            Verificar(regla.Escritorios.Count == 1 && regla.Escritorios[0] == actual, "se conserva el GUID elegido");
            var reiniciado = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
            Verificar(reiniciado.Reglas[0].Escritorios.Count == 1 &&
                reiniciado.Reglas[0].Escritorios[0] == actual, "el escritorio elegido se recupera del disco");

            bool invalido = false;
            try { gestor.Configurar(regla, new List<Guid> { Guid.Empty }); }
            catch (ArgumentException) { invalido = true; }
            Verificar(invalido && regla.Escritorios.Count == 1 && regla.Escritorios[0] == actual,
                "una seleccion invalida conserva el alcance anterior");

            using (File.Open(ruta, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                bool bloqueado = false;
                try { gestor.Configurar(regla, new List<Guid>()); }
                catch (IOException) { bloqueado = true; }
                Verificar(bloqueado && nativas.Estado[ventana.Handle] &&
                    regla.Escritorios.Count == 1 && regla.Escritorios[0] == actual,
                    "un fallo al guardar conserva el alcance y el anclaje anterior");
            }

            gestor.Soltar();
            Verificar(!nativas.Estado[ventana.Handle], "al salir no queda el anclaje temporal");
            gestor.Ciclo();
            Verificar(nativas.Estado[ventana.Handle] && gestor.Reglas.Count == 1, "el anclaje temporal vuelve y no crea otra regla");

            gestor.Configurar(regla, new List<Guid> { Guid.NewGuid() });
            Verificar(!nativas.Estado[ventana.Handle], "fuera de sus escritorios la ventana no queda anclada");

            gestor.Configurar(regla, new List<Guid>());
            Verificar(nativas.Estado[ventana.Handle], "volver a todos recupera el anclaje nativo");

            gestor.Renombrar(regla, "  Mi nombre  ");
            var conAlias = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
            Verificar(conAlias.Reglas[0].Alias == "Mi nombre", "el nombre elegido se guarda");
        }
        Console.WriteLine("OK alcance, persistencia por GUID y recuperacion ante error de escritura");
    }

    static void QuitarAntesDelPrimerCiclo(Escritorios escritorios, string ruta) {
        var nativas = new AnclajesPrueba();
        var gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
        using (var ventana = new ProcesoVentana("AtajoTrasArranque")) {
            nativas.Estado.Add(ventana.Handle, false);
            Verificar(gestor.Alternar(ventana.Handle, false) == 0, "anclaje antes de reiniciar el residente");
            gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
            Verificar(gestor.Alternar(ventana.Handle, false) == 0, "desanclaje antes de la primera pasada periodica");
            gestor.Ciclo();
            Verificar(!nativas.Estado[ventana.Handle] && gestor.Reglas.Count == 0,
                "el primer ciclo no vuelve a anclar la ventana");
        }
        Console.WriteLine("OK desanclaje desde el atajo inmediatamente despues de reiniciar");
    }

    static void AnclarDesdeSelector(Escritorios escritorios, string ruta) {
        var nativas = new AnclajesPrueba();
        var gestor = new GestorReglas(escritorios, nativas.Consultar, nativas.Cambiar, ruta);
        using (var primera = new ProcesoVentana("SelectorDuplicado"))
        using (var segunda = new ProcesoVentana("SelectorDuplicado")) {
            nativas.Estado.Add(primera.Handle, false);
            nativas.Estado.Add(segunda.Handle, false);
            try {
                var disponibles = gestor.DisponiblesParaAnclar();
                Verificar(disponibles.ContainsKey(primera.Handle) && disponibles.ContainsKey(segunda.Handle) &&
                    disponibles[primera.Handle] != disponibles[segunda.Handle], "el selector distingue titulos iguales");
                var regla = gestor.AnclarSeleccionada(primera.Handle);
                Verificar(nativas.Estado[primera.Handle] && !nativas.Estado[segunda.Handle] &&
                    regla.Ventana == primera.Handle && File.Exists(ruta), "se ancla y guarda solo la ventana elegida");
                Verificar(ReferenceEquals(regla, gestor.AnclarSeleccionada(primera.Handle)) && nativas.Estado[primera.Handle],
                    "reintentar el alta no alterna el anclaje");

                disponibles = gestor.DisponiblesParaAnclar();
                Verificar(!disponibles.ContainsKey(primera.Handle) && disponibles.ContainsKey(segunda.Handle),
                    "las ventanas gestionadas desaparecen del selector");
                gestor.CerrarSelectorAnclaje();
                bool cancelada = false;
                try { gestor.AnclarSeleccionada(segunda.Handle); }
                catch (InvalidOperationException) { cancelada = true; }
                Verificar(cancelada && !nativas.Estado[segunda.Handle], "cancelar invalida la seleccion anterior");
                Verificar(gestor.DisponiblesParaAnclar().ContainsKey(segunda.Handle), "se puede reabrir el selector tras cancelar");
                nativas.Estado[segunda.Handle] = true;
                gestor.AnclarSeleccionada(segunda.Handle);
                Verificar(nativas.Estado[segunda.Handle] && gestor.Reglas.Count == 2,
                    "si Windows ancla entre la lista y la seleccion, se guarda sin desanclar");
            } finally { gestor.CerrarSelectorAnclaje(); }
        }

        var temporal = new ProcesoVentana("SelectorCaducado");
        var handle = temporal.Handle;
        using (temporal) {
            nativas.Estado.Add(handle, false);
            Hasta(() => gestor.DisponiblesParaAnclar().ContainsKey(handle), "se ofrece la ventana antes de cerrarse");   // a new window is briefly not offered
        }
        try {
            bool caducada = false;
            try { gestor.AnclarSeleccionada(handle); }
            catch (InvalidOperationException) { caducada = true; }
            Verificar(caducada && !nativas.Estado[handle] && gestor.Reglas.Count == 2,
                "rechazar la seleccion cerrada no altera las reglas");
        } finally { gestor.CerrarSelectorAnclaje(); }
        Console.WriteLine("OK window picker, duplicate titles, idempotency and stale selection");
    }

    static bool Delante(IntPtr primero, IntPtr segundo) {
        var ventanas = new List<IntPtr>();
        Nat.EnumWindows(delegate(IntPtr h, IntPtr datos) { ventanas.Add(h); return true; }, IntPtr.Zero);
        return ventanas.Contains(primero) && ventanas.Contains(segundo) &&
            ventanas.IndexOf(primero) < ventanas.IndexOf(segundo);
    }

    static void CapturarORestaurar(Escritorios escritorios, HashSet<IntPtr> ancladas) {
        escritorios.Ciclo(ancladas, false);
        Thread.Sleep(260);
        escritorios.Ciclo(ancladas, false);
        Thread.Sleep(360);
        escritorios.Ciclo(ancladas, false);
    }

    static void OrdenPorEscritorio() {
        var shell = (IServiceProv)Activator.CreateInstance(Type.GetTypeFromCLSID(
            new Guid("C2F03A33-21F5-47FA-B4BB-156362A2F239")));
        var servicio = new Guid("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
        var iid = typeof(IDesktopManagerInternal).GUID;
        object resultado;
        Marshal.ThrowExceptionForHR(shell.QueryService(ref servicio, ref iid, out resultado));
        var api = (IDesktopManagerInternal)resultado;
        var inicial = api.GetCurrentDesktop();
        var temporales = new List<IDesktop>();
        try {
            for (int i = 0; i < 3; i++) temporales.Add(api.CreateDesktop());
            api.SwitchDesktop(temporales[0]);
            Thread.Sleep(650);
            using (var escritorios = new Escritorios())
            using (var anclada = new ProcesoVentana("Anclada")) {
                var ids = new List<Guid> { temporales[0].GetId(), temporales[1].GetId() };
                var ancladas = new HashSet<IntPtr> { anclada.Handle };
                api.SwitchDesktop(temporales[1]);
                Thread.Sleep(650);
                Verificar(escritorios.Situar(anclada.Handle, ids), "pin moves to the second desktop");
                using (var anterior = new ProcesoVentana("Anterior"))
                using (var siguiente = new ProcesoVentana("Siguiente")) {
                    const uint soloOrden = 0x13;
                    Nat.SetWindowPos(anclada.Handle, anterior.Handle, 0, 0, 0, 0, soloOrden);
                    Nat.SetWindowPos(siguiente.Handle, anclada.Handle, 0, 0, 0, 0, soloOrden);
                    Verificar(Delante(anterior.Handle, anclada.Handle) && Delante(anclada.Handle, siguiente.Handle),
                        "initial order has an ordinary window on each side of the pin");
                    CapturarORestaurar(escritorios, ancladas);
                    api.SwitchDesktop(temporales[2]);
                    Thread.Sleep(650);
                    Verificar(escritorios.Situar(anclada.Handle, ids) && !escritorios.EnActual(anclada.Handle),
                        "pin stays out of the excluded desktop");
                    CapturarORestaurar(escritorios, ancladas);
                    api.SwitchDesktop(temporales[1]);
                    Thread.Sleep(650);
                    Nat.SetWindowPos(anclada.Handle, siguiente.Handle, 0, 0, 0, 0, soloOrden);
                    Nat.SetWindowPos(anterior.Handle, anclada.Handle, 0, 0, 0, 0, soloOrden);
                    Verificar(Delante(siguiente.Handle, anclada.Handle) && Delante(anclada.Handle, anterior.Handle),
                        "ordinary neighbours reverse on return");
                    var foco = Nat.GetForegroundWindow();
                    CapturarORestaurar(escritorios, ancladas);
                    Verificar(Delante(anclada.Handle, siguiente.Handle) && Delante(siguiente.Handle, anterior.Handle),
                        "pin stays above its original successor without reversing the ordinary windows");
                    Verificar(foco == Nat.GetForegroundWindow(), "restoring order preserves the foreground window");
                }
            }
        } finally {
            api.SwitchDesktop(inicial);
            foreach (var desktop in temporales) api.RemoveDesktop(desktop, inicial);
        }
        Console.WriteLine("OK desktop exclusion, reversed window order and foreground preservation");
    }

    static void AjustesPersistentes(string ruta) {
        var inicial = Ajustes.Cargar(ruta);
        Verificar(inicial.Atajo && inicial.Orden && inicial.Monitores && inicial.Colocar, "sin archivo todo queda activado");
        new Ajustes { Atajo = false, Monitores = false, Colocar = false }.Guardar(ruta);
        Verificar(!Ajustes.Cargar(ruta).Colocar, "el ajuste de colocar al abrirse se guarda");
        new Ajustes { Atajo = false, Orden = false }.Guardar(ruta);
        var leidos = Ajustes.Cargar(ruta);
        Verificar(!leidos.Atajo && !leidos.Orden && leidos.Monitores, "los ajustes se guardan y se reemplazan");
        File.WriteAllText(ruta, "no es xml");
        Verificar(Ajustes.Cargar(ruta).Atajo, "un archivo roto no impide arrancar");
        Console.WriteLine("OK settings persistence");
    }

    static void InicioConWindows(string carpeta) {
        string valor = InicioWindows.Valor, acceso = InicioWindows.Acceso;
        InicioWindows.Valor = "Linde.Prueba";
        InicioWindows.Acceso = Path.Combine(carpeta, "inicio.lnk");   // never the real Startup shortcut
        try {
            Verificar(!InicioWindows.Activo(), "empieza desactivado");
            Verificar(InicioWindows.Establecer(true), "se activa");
            Verificar(Ajustes.Cargar(Path.Combine(carpeta, "no-existe.xml")).Inicio, "los ajustes reflejan el inicio activado");
            using (var clave = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                Verificar((string)clave.GetValue("Linde.Prueba") == InicioWindows.Comando() && InicioWindows.Comando().EndsWith("\" --bandeja"),
                    "el comando va entrecomillado y arranca en la bandeja");
            File.WriteAllText(InicioWindows.Acceso, "");
            Verificar(!InicioWindows.Establecer(false) && !File.Exists(InicioWindows.Acceso), "al desactivar se quitan el valor y el acceso directo");
            File.WriteAllText(InicioWindows.Acceso, "");
            Verificar(InicioWindows.Activo(), "el acceso directo del instalador cuenta como activado");
            InicioWindows.Establecer(false);
        } finally {
            InicioWindows.Establecer(false);
            InicioWindows.Valor = valor;
            InicioWindows.Acceso = acceso;
        }
        Console.WriteLine("OK start with Windows");
    }

    static void PosicionesDeVentanas(string ruta) {
        var disposicion = new Disposicion();
        using (var ventana = new ProcesoVentana("Posicion")) {
            Func<IntPtr, bool> solo = h => h == ventana.Handle;
            Nat.SetWindowPos(ventana.Handle, IntPtr.Zero, 120, 130, 420, 260, 0x14);
            Thread.Sleep(100);
            disposicion.Apuntar("prueba", solo);
            Nat.SetWindowPos(ventana.Handle, IntPtr.Zero, 40, 50, 300, 200, 0x14);
            Thread.Sleep(100);
            Verificar(disposicion.Restaurar("prueba", solo, "prueba") == 1, "se recoloca la ventana movida");
            Hasta(delegate {
                RECT r;
                Nat.GetWindowRect(ventana.Handle, out r);
                return r.Left == 120 && r.Top == 130 && r.Right - r.Left == 420;
            }, "la ventana recupera posicion y tamano");
            Verificar(disposicion.Restaurar("otros monitores", solo, "prueba") == -1, "sin datos para otra disposicion");

            // A transient monitor arrangement must not overwrite the positions of the real one.
            Nat.SetWindowPos(ventana.Handle, IntPtr.Zero, 120, 130, 420, 260, 0x14);
            Thread.Sleep(100);
            disposicion.Apuntar("dos pantallas", solo);
            Nat.SetWindowPos(ventana.Handle, IntPtr.Zero, 10, 20, 300, 200, 0x14);   // Windows crams it onto one screen
            Thread.Sleep(100);
            disposicion.Apuntar("una pantalla", solo);
            Verificar(disposicion.Restaurar("dos pantallas", solo, "prueba") == 1, "las posiciones de dos pantallas siguen intactas");
            Hasta(delegate {
                RECT r;
                Nat.GetWindowRect(ventana.Handle, out r);
                return r.Left == 120 && r.Top == 130 && r.Right - r.Left == 420;
            }, "se recupera la posicion de dos pantallas, no la de una");
            Verificar(disposicion.Restaurar("una pantalla", solo, "prueba") == 1, "la disposicion de una pantalla se guarda aparte");

            // The same monitors in another arrangement: the window follows its monitor.
            var reales = Pantallas.Leer();
            Verificar(reales.Count > 0 && reales[0].Id.Length > 0, "se reconocen los monitores por identidad");
            Verificar(!Pantallas.Firma(reales).Contains(","), "la firma no depende de las coordenadas");
            Func<int, int, List<Pantalla>> movidos = delegate (int dx, int dy) {
                var copia = new List<Pantalla>();
                foreach (var p in reales) {
                    var r = p.R; r.Left += dx; r.Right += dx; r.Top += dy; r.Bottom += dy;
                    copia.Add(new Pantalla { Id = p.Id, H = p.H, R = r });
                }
                return copia;
            };
            Nat.SetWindowPos(ventana.Handle, IntPtr.Zero, 150, 160, 400, 250, 0x14);
            Thread.Sleep(100);
            disposicion.Apuntar("mismos monitores", solo);
            disposicion.FuentePantallas = delegate { return movidos(40, 30); };   // Windows now reports every monitor 40, 30 further on
            Nat.SetWindowPos(ventana.Handle, IntPtr.Zero, 10, 10, 400, 250, 0x14);
            Thread.Sleep(100);
            Verificar(disposicion.Restaurar("mismos monitores", solo, "prueba") == 1, "se recoloca aunque los monitores esten en otras coordenadas");
            Hasta(delegate {
                RECT r;
                Nat.GetWindowRect(ventana.Handle, out r);
                return r.Left == 190 && r.Top == 190;
            }, "la ventana sigue a su monitor (190,190)");
            disposicion.FuentePantallas = Pantallas.Leer;

            // Saved layouts: identity, and the older coordinate-based ones.
            var escritorio = new Guid("11111111-2222-3333-4444-555555555555");
            var devueltas = new List<Guid>();
            disposicion.EscritorioDe = delegate { return escritorio; };
            disposicion.MoverAEscritorio = delegate (IntPtr h, Guid id) { devueltas.Add(id); return true; };
            string archivo = Path.ChangeExtension(ruta, ".guardada.xml");
            if (File.Exists(archivo)) File.Delete(archivo);
            Nat.SetWindowPos(ventana.Handle, IntPtr.Zero, 220, 230, 400, 250, 0x14);
            Thread.Sleep(100);
            Verificar(disposicion.Guardar(archivo, Pantallas.Firma(reales)) >= 1, "se guarda la disposicion");
            Verificar(File.ReadAllText(archivo).Contains("monitor=\"" + reales[0].Id + "\""), "la disposicion guardada recuerda el monitor");
            Verificar(File.ReadAllText(archivo).Contains("escritorio=\"" + escritorio.ToString("D") + "\""),
                "la disposicion guardada recuerda el escritorio virtual");
            disposicion.FuentePantallas = delegate { return movidos(25, 15); };
            Nat.SetWindowPos(ventana.Handle, IntPtr.Zero, 10, 10, 400, 250, 0x14);
            Thread.Sleep(100);
            disposicion.RestaurarGuardada(archivo, Pantallas.Firma(reales));
            Hasta(delegate {
                RECT r;
                Nat.GetWindowRect(ventana.Handle, out r);
                return r.Left == 245 && r.Top == 245;
            }, "la disposicion guardada se traslada a donde esta ahora el monitor");
            Verificar(devueltas.Contains(escritorio), "la disposicion guardada devuelve la ventana a su escritorio");
            disposicion.FuentePantallas = Pantallas.Leer;
            var antigua = File.ReadAllText(archivo).Replace(" monitor=\"" + reales[0].Id + "\"", "")
                .Replace(" escritorio=\"" + escritorio.ToString("D") + "\"", "");
            foreach (var p in reales) antigua = antigua.Replace(Pantallas.Firma(reales), Pantallas.FirmaGeometrica(reales));
            File.WriteAllText(archivo, antigua);
            int devueltasAntes = devueltas.Count;
            Nat.SetWindowPos(ventana.Handle, IntPtr.Zero, 10, 10, 400, 250, 0x14);
            Thread.Sleep(100);
            Verificar(disposicion.RestaurarGuardada(archivo, Pantallas.Firma(reales)) >= 1, "una disposicion de antes (por coordenadas) sigue sirviendo");
            Hasta(delegate {
                RECT r;
                Nat.GetWindowRect(ventana.Handle, out r);
                return r.Left == 220 && r.Top == 230;
            }, "la disposicion antigua devuelve la ventana a sus coordenadas");
            Verificar(devueltas.Count == devueltasAntes, "una disposicion sin escritorio no mueve la ventana de escritorio");
            File.Delete(archivo);

            // Minimized by something else while the screens were off: it comes back, once per sequence.
            Nat.ShowWindow(ventana.Handle, 6);
            Thread.Sleep(150);
            Verificar(Nat.IsIconic(ventana.Handle), "la ventana queda minimizada");
            disposicion.Restaurar("prueba", solo, "x pasada 1");
            Hasta(delegate { return !Nat.IsIconic(ventana.Handle); }, "una ventana minimizada sin querer vuelve");
            Nat.ShowWindow(ventana.Handle, 6);
            Thread.Sleep(150);
            disposicion.Restaurar("prueba", solo, "x pasada 2");
            Thread.Sleep(300);
            Verificar(Nat.IsIconic(ventana.Handle), "no se desminimiza dos veces en la misma secuencia");

            // Minimized by the user before the pause: it stays that way.
            Nat.ShowWindow(ventana.Handle, 4);
            Thread.Sleep(150);
            disposicion.Apuntar("prueba", solo);
            Nat.ShowWindow(ventana.Handle, 6);
            Thread.Sleep(150);
            disposicion.Apuntar("prueba", solo);
            disposicion.Restaurar("prueba", solo, "y pasada 1");
            Thread.Sleep(300);
            Verificar(Nat.IsIconic(ventana.Handle), "una ventana minimizada a proposito se queda minimizada");

            // An app reopening two windows: every saved place goes to one window only.
            string reparto = Path.ChangeExtension(ruta, ".reparto.xml");
            if (File.Exists(reparto)) File.Delete(reparto);
            using (var otra = new ProcesoVentana("Posicion")) {
                Nat.ShowWindow(ventana.Handle, 4);   // the test above left it minimized
                Nat.SetWindowPos(ventana.Handle, IntPtr.Zero, 120, 130, 420, 260, 0x14);
                Nat.SetWindowPos(otra.Handle, IntPtr.Zero, 640, 130, 420, 260, 0x14);
                Thread.Sleep(150);
                disposicion.Guardar(reparto, Pantallas.Firma(reales));
                var primera = disposicion.Candidatas(reparto, Pantallas.Firma(reales), ventana.Handle);
                var segunda = disposicion.Candidatas(reparto, Pantallas.Firma(reales), otra.Handle);
                Verificar(primera.Count >= 2, "se encuentran las dos posiciones guardadas de la misma app");
                Verificar(segunda.Count == primera.Count, "mientras no se toman, las dos ventanas ven las mismas posiciones");
                Verificar(disposicion.ColocarAlAbrir(ventana.Handle, primera[0], true), "se coloca la primera ventana al abrirse");
                segunda = disposicion.Candidatas(reparto, Pantallas.Firma(reales), otra.Handle);
                Verificar(segunda.Count == primera.Count - 1, "la posicion que ya tomo una ventana no se le da a la otra");
                Verificar(disposicion.ColocarAlAbrir(otra.Handle, segunda[0], true), "la segunda ventana toma la otra posicion");
                Verificar(disposicion.Candidatas(reparto, Pantallas.Firma(reales), otra.Handle).Count == 1,
                    "cada ventana sigue viendo la posicion que ya es suya");
                using (var tercera = new ProcesoVentana("Posicion")) {
                    Thread.Sleep(200);
                    Verificar(disposicion.Candidatas(reparto, Pantallas.Firma(reales), tercera.Handle).Count == 0,
                        "una tercera ventana de la misma app ya no tiene posiciones libres");
                }
                File.Delete(reparto);
            }
        }
        Console.WriteLine("OK window positions");
    }

    [STAThread]
    static int Main(string[] args) {
        if (args.Length != 0 && args[0] == "--ventana") {
            using (var ventana = new VentanaPrueba { Text = args[1], Width = 220, Height = 100 }) {
                ventana.Shown += delegate { Console.WriteLine(ventana.Handle.ToInt64()); };
                Application.Run(ventana);
            }
            return 0;
        }
        try {
            if (args.Length > 1 && args[1] == "--escritorios") OrdenPorEscritorio();
            using (var escritorios = new Escritorios()) {
                PersistenciaYAmbiguedad(escritorios, Path.Combine(args[0], "persistencia.xml"));
                MismaVentanaTrasReiniciar(escritorios, Path.Combine(args[0], "marca.xml"));
                ImportarAnclajeExistente(escritorios, Path.Combine(args[0], "importacion.xml"));
                AlcanceYGuardadoFallido(escritorios, Path.Combine(args[0], "alcance.xml"));
                QuitarAntesDelPrimerCiclo(escritorios, Path.Combine(args[0], "atajo.xml"));
                AnclarDesdeSelector(escritorios, Path.Combine(args[0], "selector.xml"));
                AjustesPersistentes(Path.Combine(args[0], "ajustes.xml"));
                InicioConWindows(args[0]);
                PosicionesDeVentanas(Path.Combine(args[0], "disposicion.xml"));
                var gestor = new GestorReglas(escritorios, h => false, (h, valor) => true, Path.Combine(args[0], "panel.xml"));
                using (var bandeja = new Bandeja(gestor, escritorios)) {
                    bandeja.Abrir();
                    var panel = Application.OpenForms[0];
                    Nat.ShowWindow(panel.Handle, 0);
                    bandeja.Abrir();
                    if (!Nat.IsWindowVisible(panel.Handle)) throw new Exception("Panel remained hidden after reopening.");
                    Console.WriteLine("OK reopening a hidden panel");
                }
            }
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
"@
    [IO.File]::WriteAllText($codigo, $fuentePruebas, [Text.Encoding]::UTF8)
    & $csc /nologo /target:exe /platform:x64 /main:Pruebas "/out:$exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll $fuentes
    if ($LASTEXITCODE -ne 0) { throw "No se pudieron compilar las pruebas ($LASTEXITCODE)" }
    $argsPrueba = @($pruebasDir)
    if ($Escritorios) { $argsPrueba += '--escritorios' }
    & $exe @argsPrueba
    if ($LASTEXITCODE -ne 0) { throw "Fallo en las pruebas ($LASTEXITCODE)" }
} finally {
    Get-ChildItem -LiteralPath $pruebasDir -File | Remove-Item
    Remove-Item -LiteralPath $pruebasDir
}
