using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.ComponentModel;
using static MiTiempo.UI;
using static MiTiempo.PanelVM;
using static Tiempo.Periodos;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.WPF;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace MiTiempo;

public partial class Principal : Window
{
    readonly PanelVM vm;
    readonly App programa;
    int vista;
    readonly string[] secciones = ["Hoy", "Aplicaciones", "Navegación", "Categorías", "Hábitos y reportes", "Mi jornada", "Mi Día", "Datos y privacidad", "Diagnóstico", "Configuración"];
    readonly string[] iconos = ["\uE80F", "\uE71D", "\uE774", "\uE8EC", "\uE9D2", "\uE823", "\uE8E5", "\uE72E", "\uE9D9", "\uE713"];
    public Principal(App app, PanelVM modelo)
    {
        programa = app; vm = modelo; DataContext = vm;
        InitializeComponent();
        for (int i = 0; i < secciones.Length; i++)
        {
            int n = i;
            var b = Boton("", () => Ir(n));
            var ico = Texto(iconos[i], 16); ico.FontFamily = new("Segoe MDL2 Assets");
            ico.Foreground = Brushes.White; ico.Width = 29;
            var titulo = Texto(secciones[i], 14); titulo.Foreground = Brushes.White;
            var fila = new StackPanel { Orientation = Orientation.Horizontal };
            fila.Children.Add(ico); fila.Children.Add(titulo);
            b.Content = fila;
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Margin = new(0, i is 5 or 7 ? 15 : 1, 7, 1);
            b.Padding = new(11, 7, 2, 7);
            Menu.Children.Add(b);
        }
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F5) Ejecutar(() => Ir(vista));
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.P) Pausa(this, new());
        };
        Ir(0);
    }
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!programa.Saliendo) { e.Cancel = true; Hide(); programa.Aviso(vm.O.Pausa ? "El registro sigue pausado." : "Mi Tiempo sigue registrando desde la bandeja."); }
        base.OnClosing(e);
    }
    void Agregar(params UIElement[] items) { foreach (var h in items) Contenido.Children.Add(h); }
    void Seccion(string nombre) => Agregar(Texto(nombre, 19, "Tinta", true));
    void Nota(string s) => Agregar(Texto(s, 14, "Secundario"));
    public void Refrescar() => Ir(vista);
    public void RefrescarInicio()
    {
        if (vista == 0 && IsVisible && !Contenido.IsKeyboardFocusWithin && !Contenido.IsMouseOver)
        {
            var y = Scroll.VerticalOffset;
            Subtitulo.Text = $"{Hora(vm.A)}  –  {Hora(Math.Min(vm.B, Math.Max(vm.A, vm.Lectura.Ahora)))}    ·    F5 para actualizar";
            Contenido.Children.Clear();
            Inicio();
            Scroll.ScrollToVerticalOffset(y);
        }
    }
    public void Ir(int n)
    {
        vm.Cargar();
        vista = n;
        for (int i = 0; i < Menu.Children.Count; i++) ((Button)Menu.Children[i]).Background = i == n ? Color("#126C65") : Brushes.Transparent;
        Titulo.Text = n == 0 && !vm.Hoy ? "Resumen" : secciones[n];
        Subtitulo.Text = n < 7 ? $"{Hora(vm.A)}  –  {Hora(Math.Min(vm.B, Math.Max(vm.A, vm.Lectura.Ahora)))}    ·    F5 para actualizar" : "Mi Tiempo   /   Este equipo";
        AccionRango.Visibility = n is 8 or 9 ? Visibility.Collapsed : Visibility.Visible;
        Contenido.Children.Clear();
        Scroll.ScrollToTop();
        Action[] vistas = [Inicio, () => Aplicaciones(false), () => Aplicaciones(true), Categorias, Habitos, Jornadas, MiDia, Datos, Diagnostico, Ajustes];
        vistas[n]();
    }
    void Pausa(object sender, RoutedEventArgs e) => Ejecutar(programa.Pausa);
    void MostrarWidget(object sender, RoutedEventArgs e) => Ejecutar(programa.MostrarWidget);

    Button Indicador(string titulo, string ruta, Func<Tramo, bool> filtro, string color)
    {
        var boton = Boton("", () => Detalle(titulo, ruta == "SinObservar" ? vm.Huecos() : vm.Tramos.Where(filtro)));
        boton.Content = Pila(Texto(titulo, 14, "Secundario", true), Vinculo(ruta, 30, color));
        boton.Background = Brushes.Transparent;
        boton.HorizontalContentAlignment = HorizontalAlignment.Left;
        return boton;
    }
    void Inicio()
    {
        var estado = FilaDe(Vinculo("EnCurso", 16, "Acento"), Texto("    ·    "), Vinculo("Duracion", 16), Texto("    en esta sesión", 14, "Secundario"));
        Agregar(estado, Panel(Columnas(Indicador("Tiempo activo", "Total", t => t.Estado.Activa, "Acento"),
            Indicador("Ausencia", "Ausente", t => t.Estado.Ausente, "Tinta"),
            Indicador("Sin observación", "SinObservar", t => t.Estado.Hueco != "", "Tinta"))));
        if (vm.Tramos.Count == 0) { Nota("Aún no hay tramos en este periodo. Usa una aplicación o elige otra fecha."); return; }
        Seccion("Línea de tiempo");
        var fila = new Cronologia(vm.Tramos, Editar);
        var ancho = new Slider { Minimum = 1, Maximum = 30, Value = 1, Width = 145, Margin = new(8), ToolTip = "Acercar la línea de tiempo" };
        var sc = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = fila, Height = 70 };
        void Dibujar()
        {
            fila.Width = Math.Max(450, sc.ActualWidth - 3) * ancho.Value;
        }
        ancho.ValueChanged += (_, _) => Dibujar();
        sc.SizeChanged += (_, _) => Dibujar();
        Agregar(sc, FilaDe(Texto("Activo", 14, "Acento", true), Texto("   ·   Ausencia en ámbar   ·   Pausa en violeta   ·   Huecos en gris    "), ancho,
            Boton("Ver tramos", () => Detalle("Cronología", vm.Tramos))));
        foreach (var h in vm.Informe.Huecos) Agregar(Boton($"{h.Key}   {Durar(h.Value)}", () => Detalle(h.Key, vm.Tramos.Where(t => t.Estado.Hueco == h.Key))));
        var apps = vm.Informe.Aplicaciones.OrderByDescending(k => k.Value.Activa).Take(6).ToArray();
        var cats = vm.Categorias().OrderByDescending(k => k.Value).Take(6).ToArray();
        var izq = Pila(Texto("Aplicaciones principales", 18, "Tinta", true));
        var der = Pila(Texto("Categorías", 18, "Tinta", true));
        foreach (var a in apps) izq.Children.Add(Barra(Nombre(a.Key), a.Value.Activa, () => Detalle(Nombre(a.Key), vm.Tramos.Where(t => t.Estado.Frente == a.Key && t.Estado.Activa))));
        foreach (var c in cats) der.Children.Add(Barra(c.Key, c.Value, () => Detalle(c.Key, vm.Tramos.Where(t => t.Estado.Activa && vm.O.Categoria(t.Estado) == c.Key))));
        Agregar(Panel(Columnas(izq, der)));
        Nota("Cada barra usa como base el tiempo activo del periodo. Las pestañas ya están incluidas en Firefox.");
    }
    Button Barra(string nombre, long ms, Action abrir)
    {
        var b = Boton("", abrir);
        b.Background = Brushes.Transparent;
        b.Padding = new(0, 4, 14, 4);
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var fila = new DockPanel();
        var d = Texto(Durar(ms), 14, "Secundario"); DockPanel.SetDock(d, Dock.Right);
        fila.Children.Add(d); fila.Children.Add(Texto(nombre, 14, "Tinta", true));
        b.Content = Pila(fila, new ProgressBar
        {
            Maximum = Math.Max(1, vm.Informe.Activo),
            Value = ms,
            Height = 5,
            Foreground = Color("#149480"),
            Background = Recurso("Suave"),
            BorderThickness = new(0)
        });
        return b;
    }
    void Aplicaciones(bool web)
    {
        var buscar = Campo("", 260);
        var modos = web ? Lista(["Dominios", "Pestañas"]) : Lista(["Aplicaciones", "Proyectos"]);
        var contenedor = Pila();
        Agregar(FilaDe(Etiqueta("Buscar", buscar), Etiqueta("Agrupar por", modos)), contenedor);
        void Llenar()
        {
            contenedor.Children.Clear();
            bool otro = modos.SelectedIndex == 1;
            var datos = web ? (otro ? vm.Informe.Pestanas : vm.Informe.Dominios) : vm.Informe.Aplicaciones;
            bool Proyecto(Tramo t) => t.Estado.Frente is "code" or "cursor";
            if (!web && otro)
            {
                datos = vm.Tramos.Where(Proyecto).GroupBy(t => vm.O.Proyecto(t.Estado))
                    .ToDictionary(g => g.Key, g => new Metrica(g.Sum(t => t.Ms), g.Sum(t => t.Ms), g.Where(t => t.Estado.Activa).Sum(t => t.Ms)));
                contenedor.Children.Add(Texto("Solo se desglosa el primer plano en VS Code y Cursor. Autoriza títulos y define proyectos en Configuración."));
            }
            var lista = datos.Where(k => Nombre(k.Key).Contains(buscar.Text, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.Value.Activa).ToArray();
            if (lista.Length == 0) { contenedor.Children.Add(Texto("Sin coincidencias en este periodo. Prueba con otra fecha o búsqueda.")); return; }
            bool Corresponde(Tramo t, string clave)
            {
                if (!web) return otro ? Proyecto(t) && vm.O.Proyecto(t.Estado) == clave : t.Estado.Apps().Contains(clave);
                return clave == Resumen.SinDetalle ? t.Estado.Frente == "firefox" && t.Estado.Seleccionada() == null :
                    t.Estado.Tabs().Any(p => (otro ? Resumen.Nombre(p) : p.Dominio) == clave);
            }
            contenedor.Children.Add(Tabla(lista.Select(x => vm.Fila(x.Key, x.Value)).ToArray(),
                i => Detalle(lista[i].Key, vm.Tramos.Where(t => Corresponde(t, lista[i].Key))), 490));
        }
        buscar.TextChanged += (_, _) => Llenar();
        modos.SelectionChanged += (_, _) => Llenar();
        Llenar();
        Nota($"% activo sobre {Durar(vm.Informe.Activo)} de uso total. Doble clic o Intro para consultar tramos.");
        if (web) Nota("Solo se asigna actividad a la pestaña visible con Firefox al frente. El audio de fondo no cuenta como actividad.");
    }
    void Detalle(string nombre, IEnumerable<Tramo> datos)
    {
        var tramos = datos.ToArray();
        if (tramos.Length == 0) { MessageBox.Show("No hay tramos para esta selección."); return; }
        var tabla = Tabla(tramos.Select(Representar).ToArray(), i => Editar(tramos[i]), 460);
        Dialogo(this, nombre, Pila(Texto("Doble clic o Intro para dividir, corregir o reasignar un tramo observado."), tabla,
            Boton("Deshacer última corrección", Deshacer)), "Cerrar", ancho: 1020);
    }
    void Deshacer()
    {
        if (!vm.Registro.Datos(d => d.PuedeDeshacer)) { MessageBox.Show("No hay correcciones pendientes de deshacer."); return; }
        vm.Registro.Modificar(d => d.Deshacer());
        Refrescar();
    }
    void Editar(Tramo t)
    {
        if (t.Estado.Hueco != "") { MessageBox.Show(t.Estado.Hueco + " · " + Durar(t.Ms)); return; }
        var app = Campo(t.Estado.Frente);
        var ausencia = Casilla("Marcar como ausencia", t.Estado.Ausente);
        var a = Campo("0", 145); var b = Campo((t.Ms / 1000m).ToString(), 145);
        var detalle = Representar(t);
        Dialogo(this, "Corregir tramo", Pila(Texto($"{detalle.Inicio} – {detalle.Fin}   ·   {detalle.Aplicación}"),
            Texto("Define la parte a modificar en segundos desde el inicio. El resto conserva su estado."),
            FilaDe(Etiqueta("Desde", a), Etiqueta("Hasta", b)), Etiqueta("Ejecutable al frente", app), ausencia,
            Texto("Abiertas · " + string.Join(", ", t.Estado.Apps()), 13, "Secundario"),
            Texto("Pestañas · " + string.Join(", ", t.Estado.Tabs().Select(p => Resumen.Nombre(p) + (p.Video ? " (video visible)" : p.Audio ? " (audio)" : ""))), 13, "Secundario")),
            "Vista previa", () =>
            {
                long inicio = t.Inicio + (long)(decimal.Parse(a.Text) * 1000);
                long fin = t.Inicio + (long)(decimal.Parse(b.Text) * 1000);
                if (inicio < t.Inicio || fin > t.Fin || inicio >= fin) throw new ArgumentException("El rango debe estar dentro del tramo.");
                var e = Archivo.Corregido(t.Estado, app.Text, ausencia.IsChecked == true);
                if (Confirmar($"{Hora(inicio)} – {Hora(fin)}\n{detalle.Aplicación} → {e.Frente} · {(e.Ausente ? "Ausencia" : "Activo")}\n¿Guardar la corrección de {Durar(fin - inicio)}?"))
                {
                    vm.Registro.Modificar(d => d.Corregir(inicio, fin, e.Frente, e.Ausente, vm.O));
                    Refrescar();
                }
            });
    }
}
