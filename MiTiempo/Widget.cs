using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using static MiTiempo.UI;

namespace MiTiempo;

sealed class Widget : Window
{
    readonly PanelVM vm;
    public Widget(App app, PanelVM modelo)
    {
        vm = modelo; DataContext = vm;
        Style = (Style)FindResource(typeof(Window));
        Title = "Mi Tiempo · Widget";
        ShowActivated = false; ShowInTaskbar = false; WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize; Topmost = vm.O.Encima;
        Width = 295; SizeToContent = SizeToContent.Height;
        var pausa = Boton("", app.Pausa);
        pausa.SetBinding(ContentControl.ContentProperty, "BotonPausa");
        Content = Panel(Pila(Vinculo("EnCurso", 17, "Acento"), Vinculo("Duracion", 24),
            FilaDe(Texto("Hoy   "), Vinculo("Acumulado")), FilaDe(pausa, Boton("Abrir", app.Abrir), Boton("×", app.MostrarWidget))));
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) { DragMove(); Guardar(); } };
        Loaded += (_, _) =>
        {
            var area = SystemParameters.WorkArea;
            Left = vm.O.X ?? area.Right - Width - 25;
            Top = vm.O.Y ?? area.Bottom - ActualHeight - 25;
            var rect = new Rect(PointToScreen(new(0, 0)), PointToScreen(new(Width, ActualHeight)));
            if (!System.Windows.Forms.Screen.AllScreens.Any(s => rect.IntersectsWith(new Rect(s.WorkingArea.X, s.WorkingArea.Y, s.WorkingArea.Width, s.WorkingArea.Height))))
            { Left = area.Right - Width - 25; Top = area.Bottom - ActualHeight - 25; }
        };
        Closing += (_, e) => { if (!app.Saliendo) { e.Cancel = true; if (IsVisible) app.MostrarWidget(); } };
    }
    void Guardar() => Ejecutar(() => vm.Configurar(vm.O with { X = Left, Y = Top }));
}
