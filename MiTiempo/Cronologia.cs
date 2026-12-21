using System.Windows.Input;
using System.Windows.Media;
using static MiTiempo.UI;
using static MiTiempo.PanelVM;

namespace MiTiempo;

// Un único visual incluso al ampliar varios días. La búsqueda de un instante es logarítmica.
sealed class Cronologia : FrameworkElement
{
    readonly List<Tramo> filas;
    readonly Action<Tramo> editar;
    readonly long inicio, duracion;
    readonly Brush verde = Color("#0C897A"), ambar = Color("#D99335"), violeta = Color("#7B73BF"), gris = Color("#81909A");
    public Cronologia(List<Tramo> datos, Action<Tramo> abrir)
    {
        filas = datos; editar = abrir;
        inicio = filas[0].Inicio;
        duracion = filas[^1].Fin - inicio;
        Height = 49;
        Cursor = Cursors.Hand;
        ToolTip = "Consultar tramo";
        MouseMove += (_, e) =>
        {
            var t = Buscar(e.GetPosition(this).X);
            ToolTip = t == null ? "Sin datos" : $"{Hora(t.Inicio)} · {Representar(t).Estado} · {Nombre(t.Estado.Frente)} · {Durar(t.Ms)}";
        };
        MouseLeftButtonUp += (_, e) => { if (Buscar(e.GetPosition(this).X) is { } t) Ejecutar(() => editar(t)); };
    }
    Tramo? Buscar(double x)
    {
        long ms = inicio + (long)(x / ActualWidth * duracion);
        int a = 0, b = filas.Count - 1;
        while (a <= b)
        {
            int i = (a + b) / 2;
            if (ms < filas[i].Inicio) b = i - 1;
            else if (ms >= filas[i].Fin) a = i + 1;
            else return filas[i];
        }
        return null;
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var rect = new Rect(0, 4, ActualWidth, 39);
        dc.PushClip(new RectangleGeometry(rect, 7, 7));
        dc.DrawRectangle(gris, null, rect);
        double escala = ActualWidth / duracion;
        var separador = new Pen(Recurso("Fondo"), 2);
        foreach (var t in filas)
        {
            var color = t.Estado.Hueco switch { Estado.Pausa => violeta, "" => t.Estado.Ausente ? ambar : verde, _ => gris };
            double x = (t.Inicio - inicio) * escala;
            dc.DrawRectangle(color, null, new Rect(x, 4, t.Ms * escala, 39));
            if (x > 0 && t.Ms * escala >= 5) dc.DrawLine(separador, new Point(x, 4), new Point(x, 43));
        }
        dc.Pop();
    }
}
