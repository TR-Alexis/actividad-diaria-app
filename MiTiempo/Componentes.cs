using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Collections;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;

namespace MiTiempo;

internal static class UI
{
    public static Brush Color(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
    public static Brush Recurso(string nombre) => (Brush)Application.Current.FindResource(nombre);
    public static void Tema(bool oscuro)
    {
        void Definir(string k, string claro, string noche) => Application.Current.Resources[k] = Color(oscuro ? noche : claro);
        Definir("Fondo", "#F2F5F7", "#10212B");
        Definir("Papel", "#FFFFFF", "#19323C");
        Definir("Tinta", "#142D38", "#EEF7F7");
        Definir("Secundario", "#526670", "#B0C8CE");
        Definir("Borde", "#A7BBC2", "#56828B");
        Definir("Suave", "#DFEAEF", "#264754");
        Definir("Acento", "#05695F", "#7BE5C8");
    }
    public static void Ejecutar(Action accion)
    {
        try { accion(); }
        catch (Exception ex)
        {
            var texto = ex is ArgumentException or InvalidDataException or FormatException ? ex.Message :
                "No se pudo completar la operación. Revisa el formato, los permisos y el espacio disponible.";
            MessageBox.Show(texto, "Mi Tiempo", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
    public static bool Confirmar(string texto) => MessageBox.Show(texto, "Mi Tiempo", MessageBoxButton.YesNo,
        MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    public static TextBlock Texto(string texto, double tam = 14, string color = "Tinta", bool fuerte = false)
    {
        var t = new TextBlock
        {
            Text = texto,
            FontSize = tam,
            TextWrapping = TextWrapping.Wrap,
            Margin = new(0, 3, 0, 3),
            FontWeight = fuerte ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
        t.SetResourceReference(TextBlock.ForegroundProperty, color);
        return t;
    }
    public static TextBlock Vinculo(string ruta, double tam = 14, string color = "Tinta")
    {
        var t = Texto("", tam, color, true);
        t.SetBinding(TextBlock.TextProperty, new Binding(ruta));
        return t;
    }
    public static Button Boton(string etiqueta, Action click, bool principal = false)
    {
        var b = new Button { Content = etiqueta };
        if (principal) { b.Background = Recurso("Marca"); b.Foreground = Brushes.White; }
        b.Click += (_, _) => Ejecutar(click);
        return b;
    }
    public static TextBox Campo(string valor = "", double ancho = double.NaN) => new() { Text = valor, Width = ancho };
    public static ComboBox Lista(IEnumerable<string> items, string? seleccionado = null)
    {
        var c = new ComboBox { ItemsSource = items.ToArray(), SelectedIndex = 0 };
        if (seleccionado != null && c.Items.Contains(seleccionado)) c.SelectedItem = seleccionado;
        return c;
    }
    public static CheckBox Casilla(string nombre, bool valor) => new() { Content = nombre, IsChecked = valor };
    public static StackPanel Pila(params UIElement[] hijos)
    {
        var p = new StackPanel();
        foreach (var h in hijos) p.Children.Add(h);
        return p;
    }
    public static WrapPanel FilaDe(params UIElement[] hijos)
    {
        var p = new WrapPanel();
        foreach (var h in hijos) p.Children.Add(h);
        return p;
    }
    public static StackPanel Etiqueta(string nombre, FrameworkElement campo)
    {
        AutomationProperties.SetName(campo, nombre);
        return Pila(Texto(nombre, 13, "Secundario"), campo);
    }
    public static UniformGrid Columnas(params UIElement[] hijos)
    {
        var p = new UniformGrid { Rows = 1 };
        foreach (var h in hijos) p.Children.Add(h);
        return p;
    }
    public static Border Panel(UIElement contenido)
    {
        var b = new Border { CornerRadius = new(12), Padding = new(20, 14, 20, 16), Margin = new(0, 4, 0, 12), Child = contenido };
        b.SetResourceReference(Border.BackgroundProperty, "Papel");
        return b;
    }
    public static DataGrid Tabla(IEnumerable datos, Action<int>? abrir = null, double alto = 340)
    {
        var t = new DataGrid { ItemsSource = datos, MaxHeight = alto, MinHeight = 51, CanUserSortColumns = true };
        t.AutoGeneratingColumn += (_, e) =>
        {
            e.Column.Header = e.PropertyName switch
            {
                "Porcentaje" => "% activo",
                "Fondo" => "2.º plano",
                "Frente" => "1.er plano",
                "Inactiva" => "Ausente",
                _ => e.PropertyName
            };
            if (e.PropertyName is "Nombre" or "Detalle" or "Actividad") e.Column.MinWidth = 170;
        };
        if (abrir != null)
        {
            void Seleccion()
            {
                if (t.SelectedItem != null) Ejecutar(() => abrir(((IList)datos).IndexOf(t.SelectedItem)));
            }
            t.MouseDoubleClick += (_, e) => { if (e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(t, d) is DataGridRow) Seleccion(); };
            t.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Seleccion(); } };
            t.ToolTip = "Doble clic o Intro para abrir";
        }
        return t;
    }
    public static bool Dialogo(Window? padre, string titulo, UIElement cuerpo, string aceptar = "Aceptar", Action? validar = null, double ancho = 530)
    {
        var w = new Window
        {
            Title = titulo,
            Width = ancho,
            MaxWidth = SystemParameters.WorkArea.Width,
            MaxHeight = SystemParameters.WorkArea.Height * 0.92,
            SizeToContent = SizeToContent.Height,
            Owner = padre,
            WindowStartupLocation = padre == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner
        };
        var si = Boton(aceptar, () => { validar?.Invoke(); w.DialogResult = true; }, true);
        var no = Boton("Cancelar", () => w.DialogResult = false);
        no.IsCancel = true;
        var botones = FilaDe(si, no);
        botones.Margin = new(0, 15, 0, 0);
        var contenido = new DockPanel { Margin = new(24) };
        DockPanel.SetDock(botones, Dock.Bottom);
        contenido.Children.Add(botones);
        contenido.Children.Add(new ScrollViewer { Content = Pila(Texto(titulo, 22, "Tinta", true), cuerpo), VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        w.Content = contenido;
        return w.ShowDialog() == true;
    }
    public static int Entero(TextBox t, int min, int max) => int.TryParse(t.Text, out int n) && n >= min && n <= max ?
        n : throw new ArgumentException($"Escribe un número entre {min} y {max}.");
    public static string Requerido(string s) => !string.IsNullOrWhiteSpace(s) ? s.Trim() : throw new ArgumentException("Faltan datos.");
}
