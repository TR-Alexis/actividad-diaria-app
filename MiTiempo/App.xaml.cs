using System.Globalization;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using static MiTiempo.UI;

namespace MiTiempo;

public partial class App : Application
{
    Mutex? unica;
    Registro registro = null!;
    PanelVM vm = null!;
    Principal? ventana;
    Principal panel
    {
        get
        {
            if (ventana == null) { ventana = new Principal(this, vm); MainWindow = ventana; }
            return ventana;
        }
    }
    Widget? widget;
    Forms.NotifyIcon? icono;
    DispatcherTimer reloj = null!;
    internal string Carpeta { get; private set; } = "";
    internal bool Saliendo { get; private set; }
    bool prueba;
    string destinoPrueba = "";
    int tick;
    string ultimoError = "";
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-MX");
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
        prueba = e.Args.Contains("--verificar");
        destinoPrueba = Environment.GetEnvironmentVariable("MITIEMPO_INFORME") ?? AppContext.BaseDirectory;
        try
        {
            unica = new Mutex(true, prueba ? @"Local\MiTiempo.Prueba" : @"Local\MiTiempo.Escritorio", out bool nueva);
            if (!nueva) { Shutdown(); return; }
            Carpeta = prueba ? Directory.CreateTempSubdirectory("MiTiempo-UI-").FullName :
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MiTiempo");
            Directory.CreateDirectory(Carpeta);
            var ruta = Path.Combine(Carpeta, "preferencias.json");
            Tema(false);
            Opciones? o = prueba ? new Opciones { Pausa = true } : File.Exists(ruta) ? Opciones.Leer(ruta) : Principal.Preferencias(null, new(), true);
            if (o == null) { Shutdown(); return; }
            Tema(o.Oscuro);
            if (!File.Exists(ruta)) o.Guardar(ruta);
            if (prueba)
            {
                using var temporal = new Archivo(Path.Combine(Carpeta, "tiempo.db"));
                long a = Registro.Utc - 360000;
                temporal.Guardar([new(a,a+120000,new(a,a+120000,Estado.Foco("code"),"UTC")),
                    new(a+120000,a+240000,new(a+120000,a+240000,Estado.Foco("firefox"),"UTC")),
                    new(a+240000,a+300000,new(a+240000,a+300000,Estado.Foco("firefox") with {Ausente=true},"UTC"))]);
            }
            registro = new Registro(Carpeta, o, ruta);
            vm = new PanelVM(registro, o);
            if (prueba)
            {
                if (e.Args.Contains("--reposo"))
                {
                    reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                    reloj.Tick += (_, _) => { Actualizar(); if (tick >= 70) Salir(); };
                    reloj.Start();
                    return;
                }
                panel.ShowActivated = false;
                panel.ShowInTaskbar = false;
                panel.Left = -10000;
                panel.WindowStartupLocation = WindowStartupLocation.Manual;
                panel.Show();
                _ = Verificar();
                return;
            }
            Bandeja();
            if (!e.Args.Contains("--bandeja")) panel.Show();
            if (o.Widget) ActualizarWidget();
            reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            reloj.Tick += (_, _) => Actualizar();
            reloj.Start();
            Dispatcher.BeginInvoke(new Action(() => Ejecutar(() => Mantenimiento(true))));
        }
        catch (Exception ex)
        {
            if (prueba) File.WriteAllText(Path.Combine(destinoPrueba, "verificacion.log"), ex.ToString());
            else MessageBox.Show("No se pudo iniciar Mi Tiempo. Revisa los permisos de la carpeta de datos y la versión de tu respaldo. No se sobrescribió la configuración existente.", "Mi Tiempo");
            Shutdown(1);
        }
    }
    async Task Verificar()
    {
        try
        {
            foreach (bool oscuro in new[] { false, true })
            {
                vm.Configurar(vm.O with { Oscuro = oscuro }); Tema(oscuro);
                for (int i = 0; i < 10; i++)
                {
                    panel.Ir(i);
                    panel.UpdateLayout();
                    await Task.Delay(90);
                    if (i is 0 or 1 or 4 or 9)
                    {
                        var imagen = new System.Windows.Media.Imaging.RenderTargetBitmap((int)panel.ActualWidth, (int)panel.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                        imagen.Render(panel);
                        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(imagen));
                        using var archivo = File.Create(Path.Combine(destinoPrueba, $"verificar-{i}-{oscuro}.png"));
                        png.Save(archivo);
                    }
                }
            }
            MiTiempo.Windows.ComprobarVentanaPropia(new WindowInteropHelper(panel).Handle);
            Bandeja(false);
            var mini = new Widget(this, vm);
            mini.ShowActivated = false;
            mini.ShowInTaskbar = false;
            mini.Opacity = 0;
            mini.Show();
            await Task.Delay(200);
            if (registro.Leer().Estado.Hueco != Estado.Pausa) throw new InvalidOperationException();
            if (MiTiempo.Windows.Inactividad(MiTiempo.Windows.GetTickCount64()) < 0) throw new InvalidOperationException("Sesión de Windows no disponible.");
            _ = MiTiempo.Windows.GetForegroundWindow();
            File.WriteAllText(Path.Combine(destinoPrueba, "verificacion.log"), "10 vistas en ambos temas, widget, API de entrada y registro pausado. " + registro.Leer().Error);
            Salir();
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(destinoPrueba, "verificacion.log"), ex.ToString());
            Saliendo = true;
            Shutdown(1);
        }
    }
    void Bandeja(bool visible = true)
    {
        var menu = new Forms.ContextMenuStrip();
        void Accion(string texto, Action accion) => menu.Items.Add(texto, null, (_, _) => Ejecutar(accion));
        Accion("Abrir", Abrir);
        Accion("Pausar", () => { if (!vm.O.Pausa) Pausa(); });
        Accion("Reanudar", () => { if (vm.O.Pausa) Pausa(); });
        Accion("Mostrar u ocultar widget", MostrarWidget);
        menu.Items.Add(new Forms.ToolStripSeparator());
        Accion("Salir", Salir);
        var relojIcono = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Information;
        icono = new Forms.NotifyIcon { Icon = relojIcono, Visible = visible, Text = "Mi Tiempo · " + vm.EstadoActual, ContextMenuStrip = menu };
        icono.DoubleClick += (_, _) => Abrir();
    }
    void Actualizar()
    {
        try
        {
            tick++;
            bool visible = ventana?.IsVisible == true || widget?.IsVisible == true;
            if (!visible && tick % 10 != 0) return;
            bool cambio = vm.Tick(visible);
            if (cambio) ventana?.RefrescarInicio();
            if (vm.Lectura.Error != "" && vm.Lectura.Error != ultimoError) Aviso(vm.Lectura.Error);
            ultimoError = vm.Lectura.Error;
            if (tick % 30 == 0 && vm.O.Metas.Length > 0 && !vm.O.Pausa)
            {
                vm.Avance(true);
                if (vm.Aviso != null) Aviso(vm.Aviso);
            }
            if (tick % 1800 == 0) Mantenimiento(false);
        }
        catch (Exception) { if (ultimoError == "") Aviso(ultimoError = "No se pudo actualizar el reporte. Se volverá a intentar."); }
    }
    void Mantenimiento(bool inicio)
    {
        var aviso = registro.Datos(d => d.Mantenimiento(Carpeta, vm.O, inicio), true);
        if (aviso != "") Aviso(aviso);
    }
    public void Aviso(string texto) => icono?.ShowBalloonTip(4000, "Mi Tiempo", texto, Forms.ToolTipIcon.Info);
    public void Pausa()
    {
        vm.Configurar(vm.O with { Pausa = !vm.O.Pausa });
        if (icono != null) icono.Text = "Mi Tiempo · " + vm.EstadoActual;
        ventana?.Refrescar();
    }
    public void Abrir()
    {
        panel.Show(); panel.WindowState = WindowState.Normal; panel.Activate(); panel.Refrescar();
    }
    public void MostrarWidget()
    {
        vm.Configurar(vm.O with { Widget = widget?.IsVisible != true });
        ActualizarWidget();
    }
    public void ActualizarWidget()
    {
        if (!vm.O.Widget) { widget?.Hide(); return; }
        widget ??= new Widget(this, vm);
        widget.Topmost = vm.O.Encima;
        widget.Show();
    }
    public void Salir() { Saliendo = true; Shutdown(); }
    protected override void OnExit(ExitEventArgs e)
    {
        Saliendo = true;
        reloj?.Stop();
        icono?.Dispose();
        registro?.Dispose();
        unica?.Dispose();
        if (prueba && Carpeta != "" && Path.GetFileName(Carpeta).StartsWith("MiTiempo-UI-") && Path.GetDirectoryName(Carpeta) == Path.TrimEndingDirectorySeparator(Path.GetTempPath()))
            Directory.Delete(Carpeta, true);
        base.OnExit(e);
    }
}
