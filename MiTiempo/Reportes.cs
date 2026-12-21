using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static MiTiempo.UI;
using static MiTiempo.PanelVM;
using static Tiempo.Periodos;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.WPF;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace MiTiempo;

public partial class Principal
{
    string[] Todas => Opciones.Categorias.Concat(vm.O.Reglas.Select(r => r.Categoria)).Distinct().ToArray();
    void Aplicar(Opciones o)
    {
        vm.Configurar(o);
        Tema(o.Oscuro);
        Refrescar();
    }
    void Categorias()
    {
        Nota("Se aplica la primera regla que coincide. Cada minuto activo va a una sola categoría. El orden también se aplica al historial.");
        var reglas = vm.O.Reglas.ToList();
        var tabla = Tabla(reglas);
        void Mover(int n)
        {
            if (tabla.SelectedItem is not Regla r) return;
            int i = reglas.IndexOf(r);
            if (n != 0 && (i + n < 0 || i + n >= reglas.Count)) return;
            reglas.RemoveAt(i);
            if (n != 0) reglas.Insert(i + n, r);
            Aplicar(vm.O with { Reglas = reglas.ToArray() });
        }
        Agregar(tabla, FilaDe(Boton("Subir", () => Mover(-1)), Boton("Bajar", () => Mover(1)), Boton("Quitar", () => Mover(0))));
        Seccion("Nueva regla");
        var tipo = Lista(["Ejecutable", "Dominio", "Título"]);
        var patron = Campo("", 210);
        var categoria = Lista(Todas); categoria.IsEditable = true;
        Agregar(FilaDe(Etiqueta("Buscar en", tipo), Etiqueta("Patrón", patron), Etiqueta("Categoría o nueva", categoria)),
            FilaDe(Boton("Agregar regla", () =>
            {
                if (tipo.Text == "Título" && !vm.O.Titulo) throw new ArgumentException("Primero autoriza los títulos en Configuración.");
                var regla = new Regla(tipo.Text, Requerido(patron.Text), Requerido(categoria.Text));
                if (!reglas.Contains(regla)) Aplicar(vm.O with { Reglas = [.. reglas, regla] });
            }, true)));
        Nota("Usa el nombre del ejecutable, un dominio con sus subdominios o un fragmento del título autorizado.");
        Seccion("Tiempo por categoría");
        foreach (var c in vm.Categorias()) Agregar(Barra(c.Key, c.Value, () => Detalle(c.Key, vm.Tramos.Where(t => t.Estado.Activa && vm.O.Categoria(t.Estado) == c.Key))));
    }

    void Habitos()
    {
        var sesiones = Sesiones(vm.Tramos, vm.O);
        var prod = Opciones.Lista(vm.O.Productivas);
        var productivo = vm.Categorias().Where(c => prod.Contains(c.Key, StringComparer.OrdinalIgnoreCase)).Sum(c => c.Value);
        Agregar(Panel(Columnas(Pila(Texto("Productivo"), Texto(Durar(productivo), 23, "Acento", true)),
            Pila(Texto("Concentración"), Texto($"{sesiones.Count} sesiones", 23, "Tinta", true)),
            Pila(Texto("Cambios de app"), Texto(vm.Informe.Cambios.ToString(), 23, "Tinta", true)))));
        Seccion("Actividad en el periodo");
        var mapa = Mapa(vm.Tramos);
        long max = mapa.Cast<long>().Max();
        var grid = new UniformGrid { Columns = 25, Rows = 8 };
        grid.Children.Add(Texto(""));
        for (int i = 0; i < 24; i++) grid.Children.Add(Texto(i % 3 == 0 ? i.ToString("00") : "", 11, "Secundario"));
        var dias = new[] { "L", "M", "X", "J", "V", "S", "D" };
        for (int d = 0; d < 7; d++)
        {
            grid.Children.Add(Texto(dias[d], 12));
            for (int h = 0; h < 24; h++)
            {
                long ms = mapa[d, h];
                grid.Children.Add(new Border
                {
                    Margin = new(2),
                    CornerRadius = new(3),
                    Height = 19,
                    Background = ms == 0 ? Recurso("Suave") : Color(vm.O.Oscuro ? "#71E6C9" : "#087668"),
                    Opacity = ms == 0 ? 1 : 0.2 + 0.8 * ms / max,
                    ToolTip = $"{dias[d]} {h}:00 · {Durar(ms)}"
                });
            }
        }
        Agregar(Panel(grid));
        Nota("La intensidad indica el tiempo activo acumulado por día de la semana y hora local. Pasa el cursor para ver la duración.");
        Seccion("Comparación con el periodo anterior");
        var comparaciones = vm.Comparar();
        var comps = comparaciones.Select(x => x.fila).ToArray();
        var activo = comparaciones.Select(x => x.activo).ToArray();
        var previo = comparaciones.Select(x => x.previo).ToArray();
        var tinta = new SolidColorPaint(SKColor.Parse(vm.O.Oscuro ? "#B0C8CE" : "#526670"));
        var chart = new CartesianChart
        {
            Height = 200,
            AnimationsSpeed = TimeSpan.Zero,
            Background = Recurso("Papel"),
            Series = new ISeries[] {
                new ColumnSeries<double>{Name="Actual · h",Values=activo,Fill=new SolidColorPaint(SKColor.Parse("#149480")),Stroke=null},
                new ColumnSeries<double>{Name="Anterior · h",Values=previo,Fill=new SolidColorPaint(SKColor.Parse("#92A6C4")),Stroke=null}
            },
            XAxes = [new Axis { Labels = comps.Select(x => x.Periodo).ToArray(), LabelsPaint = tinta, TextSize = 13, MinStep = 1, ForceStepToMin = true }],
            YAxes = [new Axis { MinLimit = 0, LabelsPaint = tinta, TextSize = 12 }]
        };
        Agregar(Panel(chart), Tabla(comps, i =>
        {
            var a = Periodos.Inicio(Local(vm.A), comps[i].Periodo);
            Detalle(comps[i].Periodo, vm.Registro.Datos(db => db.Leer(Utc(a), Utc(Sumar(a, comps[i].Periodo, 1)))).Where(t => t.Estado.Activa));
        }));
        Nota("Horas activas del periodo que contiene la fecha inicial (verde) y del periodo anterior completo (azul). La semana comienza el lunes.");
        Seccion("Sesiones de concentración");
        Nota("Al menos 25 minutos activos consecutivos en una misma aplicación productiva. Los cambios cuentan al pasar entre aplicaciones al frente sin huecos.");
        if (sesiones.Count > 0) Agregar(Tabla(sesiones.Select(s => new { Aplicación = Nombre(s.App), Inicio = Hora(s.Inicio), Fin = Hora(s.Fin), Duración = Durar(s.Ms) }).ToArray(),
            i => Detalle(sesiones[i].App, vm.Tramos.Where(t => t.Inicio >= sesiones[i].Inicio && t.Fin <= sesiones[i].Fin))));
        var productivas = Campo(vm.O.Productivas, 310);
        Agregar(FilaDe(Etiqueta("Categorías productivas, separadas por comas", productivas),
            Boton("Guardar", () => Aplicar(vm.O with { Productivas = productivas.Text }))));
        Seccion("Metas y límites vigentes");
        var avance = Tabla(vm.Avance(false));
        var cat = Lista(Todas); var tipo = Lista(["Meta mínima", "Límite máximo"]); var periodo = Lista(["Día", "Semana", "Mes", "Año"]); var min = Campo("60", 95);
        Agregar(avance, FilaDe(Etiqueta("Categoría", cat), Etiqueta("Tipo", tipo), Etiqueta("Periodo", periodo), Etiqueta("Minutos", min)),
            FilaDe(Boton("Agregar", () =>
            {
                var meta = new Meta(cat.Text, Entero(min, 1, 525600), tipo.SelectedIndex == 1, periodo.Text);
                Aplicar(vm.O with { Metas = vm.O.Metas.Append(meta).Distinct().ToArray() });
            }, true), Boton("Quitar selección", () =>
            {
                if (avance.SelectedItem is Limite m) Aplicar(vm.O with { Metas = vm.O.Metas.Where(x => x != new Meta(m.Categoría, m.Minutos, m.Tipo == "Límite", m.Periodo)).ToArray() });
            })));
        Nota("Se envía un solo aviso por umbral y periodo al alcanzar los minutos activos de la categoría. Los últimos minutos pueden reclasificarse por ausencia.");
    }
    void Diagnostico()
    {
        Agregar(Panel(Pila(Vinculo("EstadoActual", 17, "Acento"), Vinculo("EnCurso", 24), Vinculo("Duracion", 18),
            Vinculo("EstadoConexion"), FilaDe(Boton("Reconectar Firefox", vm.Registro.Reconectar), Boton("Actualizar", Refrescar)))));
        Seccion("Últimas transiciones");
        Agregar(Tabla(vm.Lectura.Eventos.Select(e => new { Hora = e.Hora.ToString("HH:mm:ss.fff"), e.Fuente, e.Motivo }).ToArray(), alto: 450));
        Nota("El diagnóstico solo vive en memoria. No muestra títulos, sitios ni rutas. F5 actualiza los eventos.");
    }
}
