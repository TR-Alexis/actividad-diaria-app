using Microsoft.Win32;
using static MiTiempo.UI;
using static MiTiempo.PanelVM;
using static Tiempo.Periodos;

namespace MiTiempo;

public partial class Principal
{
    void Datos()
    {
        Seccion("Exportar actividad");
        Nota($"Periodo seleccionado   {Hora(vm.A)} – {Hora(vm.B)}. Incluye las aplicaciones abiertas y los detalles permitidos.");
        void Exportar(bool json)
        {
            string ext = json ? "json" : "csv";
            var d = new SaveFileDialog { FileName = "MiTiempo-" + Local(vm.A).ToString("yyyyMMdd") + "." + ext, Filter = $"{ext.ToUpper()}|*.{ext}" };
            if (d.ShowDialog(this) != true) return;
            var ruta = d.FileName;
            vm.Registro.Modificar(db => db.Exportar(ruta, vm.A, vm.B, json, vm.O));
        }
        Agregar(FilaDe(Boton("Exportar CSV", () => Exportar(false), true), Boton("Exportar JSON", () => Exportar(true))));
        Seccion("Historial y respaldos");
        Nota(programa.Carpeta);
        Nota("Se conservan hasta siete copias automáticas diarias en Respaldos. Los respaldos incluyen la base de actividad, jornadas y planes. Conservas las preferencias del equipo al restaurar.");
        Agregar(FilaDe(Boton("Crear respaldo", () =>
        {
            var d = new SaveFileDialog { FileName = $"MiTiempo-{DateTime.Now:yyyyMMdd-HHmmss}.db", Filter = "SQLite|*.db" };
            if (d.ShowDialog(this) != true) return;
            var destino = d.FileName;
            vm.Registro.Modificar(db => db.Copia(destino));
        }), Boton("Restaurar…", () =>
        {
            if (!vm.O.Pausa) throw new ArgumentException("Pausa el registro antes de restaurar la base.");
            var d = new OpenFileDialog { Filter = "Respaldo SQLite|*.db;*.bak" };
            if (d.ShowDialog(this) != true || !Confirmar("¿Sustituir todo el historial por la copia seleccionada? Se guardará una copia previa de seguridad.")) return;
            var origen = d.FileName;
            vm.Registro.Modificar(db => db.Restaurar(origen, vm.O, vm.Registro.Leer().Ahora));
            Refrescar();
        })));
        Seccion("Retención");
        var dias = Campo(vm.O.Retencion.ToString(), 100);
        Agregar(FilaDe(Etiqueta("Días de historial · 0 conserva todo", dias), Boton("Aplicar", () =>
        {
            int n = Entero(dias, 0, 36500);
            if (n != 0 && !Confirmar($"¿Eliminar datos de más de {n} días y mantener este límite?")) return;
            if (n > 0) vm.Registro.Modificar(db => db.Borrar(long.MinValue, Utc(DateTime.Today.AddDays(1 - n))));
            Aplicar(vm.O with { Retencion = n });
        })));
        Nota("El borrado no modifica archivos ya exportados ni copias previas. Los respaldos automáticos rotan de forma independiente.");
        Agregar(FilaDe(Boton("Borrar el periodo seleccionado…", () =>
        {
            if (Confirmar($"¿Borrar actividad, jornadas y planes del periodo {Hora(vm.A)} – {Hora(vm.B)}? Esta acción no se puede deshacer."))
            {
                vm.Registro.Modificar(db => db.Borrar(vm.A, vm.B));
                Refrescar();
            }
        })));
        Seccion("Exclusiones");
        Nota("Los sitios privados y las páginas internas no se envían. Puedes excluir ejecutables, dominios y fragmentos de títulos en las preferencias.");
        Agregar(FilaDe(Boton("Configuración", () => Ir(9))));
    }
}
