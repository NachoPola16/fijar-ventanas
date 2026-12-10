# Compile the production rule manager and exercise it with disposable windows and settings.
$ErrorActionPreference = 'Stop'
$pruebasDir = Join-Path ([IO.Path]::GetTempPath()) ('fijar-pruebas-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $pruebasDir | Out-Null
try {
    $codigo = Join-Path $pruebasDir 'Pruebas.cs'
    $exe = Join-Path $pruebasDir 'Pruebas.exe'
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $fuentes = 'fijar-ventanas.cs','Escritorios.cs','Reglas.cs','Rutas.cs','PanelAnclajes.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
    $fuentes += $codigo
    $fuentePruebas = @"
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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
            Verificar(!nativas.Estado[ventana.Handle], "la seleccion quita el anclaje en todos los escritorios");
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
                Verificar(bloqueado && !nativas.Estado[ventana.Handle] &&
                    regla.Escritorios.Count == 1 && regla.Escritorios[0] == actual,
                    "un fallo al guardar conserva el alcance y el anclaje anterior");
            }

            gestor.Configurar(regla, new List<Guid>());
            Verificar(nativas.Estado[ventana.Handle], "volver a todos recupera el anclaje nativo");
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
            using (var escritorios = new Escritorios()) {
                PersistenciaYAmbiguedad(escritorios, Path.Combine(args[0], "persistencia.xml"));
                ImportarAnclajeExistente(escritorios, Path.Combine(args[0], "importacion.xml"));
                AlcanceYGuardadoFallido(escritorios, Path.Combine(args[0], "alcance.xml"));
                QuitarAntesDelPrimerCiclo(escritorios, Path.Combine(args[0], "atajo.xml"));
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
    & $exe $pruebasDir
    if ($LASTEXITCODE -ne 0) { throw "Fallo en las pruebas ($LASTEXITCODE)" }
} finally {
    Get-ChildItem -LiteralPath $pruebasDir -File | Remove-Item
    Remove-Item -LiteralPath $pruebasDir
}
