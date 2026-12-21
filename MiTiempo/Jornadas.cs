using Microsoft.Win32;
using System.Windows.Controls;
using static MiTiempo.UI;
using static MiTiempo.PanelVM;
using static Tiempo.Periodos;

namespace MiTiempo;

public partial class Principal
{
    void ElegirRango(object sender, RoutedEventArgs e) => Ejecutar(() =>
    {
        var a = new DatePicker { SelectedDate = Local(vm.A).Date, Margin = new(4) };
        var b = new DatePicker { SelectedDate = Local(vm.B - 1).Date, Margin = new(4) };
        var dias = vm.Registro.Datos(d => d.Jornadas());
        var tipo = Lista(["Hoy", "Día calendario", "Rango de fechas", "Jornada"], vm.Hoy ? "Hoy" : "Rango de fechas");
        var opciones = Lista(dias.Select(j => Hora(j.Inicio) + " – " + (j.Fin.HasValue ? Hora(j.Fin.Value) : "En curso")));
        a.SelectedDateChanged += (_, _) => tipo.SelectedIndex = 1;
        b.SelectedDateChanged += (_, _) => tipo.SelectedIndex = 2;
        opciones.SelectionChanged += (_, _) => tipo.SelectedIndex = 3;
        Dialogo(this, "Periodo del reporte", Pila(Etiqueta("Ver", tipo),
            FilaDe(Etiqueta("Fecha inicial", a), Etiqueta("Último día incluido", b)), Etiqueta("Jornada personal", opciones)),
            "Aplicar", () =>
            {
                if (tipo.SelectedIndex == 3)
                {
                    if (opciones.SelectedIndex < 0) throw new ArgumentException("Crea una jornada primero.");
                    VerDia(dias[opciones.SelectedIndex]);
                }
                else
                {
                    DateTime inicio = tipo.SelectedIndex == 0 ? DateTime.Today : a.SelectedDate ?? throw new ArgumentException("Elige una fecha.");
                    DateTime fin = tipo.SelectedIndex == 2 ? b.SelectedDate ?? inicio : inicio;
                    vm.Filtro(Utc(inicio), Utc(fin.AddDays(1)), tipo.SelectedIndex == 0 ? "Hoy" : tipo.SelectedIndex == 1 ? inicio.ToString("dd MMM yyyy") : "Rango de fechas");
                }
                Refrescar();
            });
    });
    void VerDia(Jornada j) => vm.Filtro(j.Inicio, j.Fin ?? Registro.Utc, "Jornada · " + Hora(j.Inicio), j.Fin == null);
    void Jornadas()
    {
        var dias = vm.Registro.Datos(d => d.Jornadas());
        var actual = dias.FirstOrDefault(d => d.Fin == null);
        void Guardar(Jornada j, long? antes = null)
        {
            vm.Registro.Modificar(db => db.Jornada(j, Registro.Utc, antes));
            if ((j.Fin ?? Registro.Utc) > j.Inicio) VerDia(j);
            Refrescar();
        }
        void Despertar(Jornada? j)
        {
            var fecha = Campo(Local(j?.Inicio ?? Registro.Utc).ToString("yyyy-MM-dd HH:mm"));
            Dialogo(this, j == null ? "Ya estaba despierto" : "Corregir despertar", Pila(Texto("Puedes indicar una fecha anterior, incluso ayer. Solo cambian los límites del reporte."),
                Etiqueta("Fecha y hora local · aaaa-mm-dd hh:mm", fecha)), "Guardar", () =>
                {
                    var d = DateTime.ParseExact(fecha.Text.Trim(), "yyyy-MM-dd HH:mm", null);
                    Guardar(new(Utc(d), j?.Fin), j?.Inicio);
                });
        }
        if (actual == null) Agregar(FilaDe(Boton("Iniciar mi día", () => Guardar(new(Registro.Utc, null)), true),
            Boton("Ya estaba despierto", () => Despertar(null))));
        else Agregar(Panel(Pila(Texto("Despertaste el " + Hora(actual.Inicio), 18, "Acento", true),
            Texto(vm.Registro.Datos(db => db.Resumir(actual.Inicio, Registro.Utc))),
            FilaDe(Boton("Finalizar mi día", () =>
            {
                var fin = Registro.Utc;
                Guardar(actual with { Fin = fin }, actual.Inicio);
                MessageBox.Show(vm.Registro.Datos(d => d.Resumir(actual.Inicio, fin)), "Tu jornada");
            }, true), Boton("Corregir despertar", () => Despertar(actual))))));
        Seccion("Historial de jornadas");
        if (dias.Count == 0) { Nota("Inicia tu primera jornada para medir desde el despertar, incluso si cruza medianoche."); return; }
        var tabla = Tabla(dias.Select(d => new
        {
            Despertar = Hora(d.Inicio),
            Fin = d.Fin.HasValue ? Hora(d.Fin.Value) : "En curso",
            Duración = Durar((d.Fin ?? Registro.Utc) - d.Inicio)
        }).ToArray(), i => { VerDia(dias[i]); Ir(0); });
        int Indice() => tabla.SelectedItem == null ? 0 : ((System.Collections.IList)tabla.ItemsSource).IndexOf(tabla.SelectedItem);
        Agregar(tabla, FilaDe(Boton("Abrir resumen", () => { VerDia(dias[Indice()]); Ir(0); }, true),
            Boton("Corregir despertar", () => Despertar(dias[Indice()]))));
        Nota("El doble clic abre el reporte de una jornada. El tiempo sin observación incluye pausas, bloqueos y horas sin registro.");
    }

    void MiDia()
    {
        Agregar(FilaDe(Boton("Importar CSV de Mi Día", Importar, true)));
        Nota("Se usa una copia de la rutina. Las actividades fuera de la PC no se califican como incumplidas.");
        var bloques = vm.Registro.Datos(d => d.Plan(vm.A, vm.B));
        if (bloques.Count == 0) { Nota("Sin actividades planeadas en estas fechas. Importa el historial o selecciona otra jornada."); return; }
        string Medido(Bloque b)
        {
            if (b.Categoria == "" || b.Minutos == null) return "Sin determinar";
            long fin = b.Inicio + 60000L * b.Minutos.Value;
            var filas = vm.Tramos.Where(t => t.Fin > b.Inicio && t.Inicio < fin && t.Estado.Hueco == "").ToArray();
            if (filas.Length == 0) return "Sin observación";
            var ms = filas.Where(t => t.Estado.Activa && vm.O.Categoria(t.Estado) == b.Categoria).Sum(t => t.Recortar(b.Inicio, fin).Ms);
            return $"{ms / 60000.0:0.#} min";
        }
        void Vincular(int i)
        {
            var b = bloques[i];
            var c = Lista(Todas, b.Categoria);
            Dialogo(this, b.Nombre, Etiqueta("Categoría observada", c), "Vincular", () =>
            {
                string seleccion = c.Text;
                vm.Registro.Modificar(d => d.Vincular(b.Id, seleccion));
                Refrescar();
            });
        }
        var tabla = Tabla(bloques.Select(b => new
        {
            Actividad = b.Nombre,
            Inicio = Hora(b.Inicio),
            Categoría = b.Categoria,
            Planeado = b.Minutos.HasValue ? $"{b.Minutos} min" : "Sin determinar",
            Observado = Medido(b)
        }).ToArray(), Vincular);
        Agregar(tabla);
        Nota("Doble clic para vincular una categoría. Se suman sus minutos activos dentro del bloque planeado y el filtro. La duración de la jornada no indica la duración de una actividad.");
    }
    void Importar()
    {
        var abrir = new OpenFileDialog { Filter = "CSV UTF-8|*.csv" };
        if (abrir.ShowDialog(this) != true) return;
        var csv = new Importador(abrir.FileName);
        var m = csv.Predeterminado;
        ComboBox CampoCsv(string x) => Lista(new[] { "" }.Concat(csv.Columnas), x);
        var nombre = CampoCsv(m.Nombre); var hora = CampoCsv(m.Hora); var despertar = CampoCsv(m.Despertar);
        var duracion = CampoCsv(m.Duracion); var categoria = CampoCsv(m.Categoria);
        Dialogo(this, "Columnas del CSV", Pila(Etiqueta("Actividad", nombre), Etiqueta("Hora absoluta o minutos desde el despertar", hora),
            Etiqueta("Despertar opcional", despertar), Etiqueta("Minutos previstos del bloque, si existen", duracion), Etiqueta("Categoría", categoria),
            Texto("Se omiten las jornadas de prueba. Sin columna de despertar se usa el inicio de la jornada seleccionada.")),
            "Vista previa", () =>
            {
                var datos = csv.VistaPrevia(new(nombre.Text, hora.Text, despertar.Text, duracion.Text, categoria.Text),
                    vm.Rango.StartsWith("Jornada") ? vm.A : null);
                if (datos.Count == 0) throw new ArgumentException("No hay actividades para importar.");
                var existentes = vm.Registro.Datos(d => d.Plan(datos.Min(b => b.Inicio), datos.Max(b => b.Inicio) + 1)).Select(b => b.Id).ToHashSet();
                var tabla = Tabla(datos.Select(b => new
                {
                    Actividad = b.Nombre,
                    Hora = Hora(b.Inicio),
                    Minutos = b.Minutos?.ToString() ?? "—",
                    Categoría = b.Categoria,
                    Estado = existentes.Contains(b.Id) ? "Duplicada" : "Nueva"
                }).ToArray());
                if (!Dialogo(this, "Vista previa", tabla, "Importar sin duplicar", ancho: 830)) return;
                int total = vm.Registro.Datos(d => d.Importar(datos));
                MessageBox.Show($"{total} actividades nuevas. Las repeticiones se omitieron.");
                Refrescar();
            });
    }
}
