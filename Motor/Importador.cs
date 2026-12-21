using Microsoft.VisualBasic.FileIO;
using System.Text;
using System.Globalization;

namespace Tiempo;

public record Mapeo(string Nombre, string Hora, string Despertar = "", string Duracion = "", string Categoria = "");
public sealed class Importador
{
    public string[] Columnas { get; }
    readonly List<string[]> filas = [];
    public Mapeo Predeterminado { get; }
    public Importador(string ruta)
    {
        using var lineas = new TextFieldParser(ruta, new UTF8Encoding(false, true), false);
        lineas.SetDelimiters(",");
        lineas.HasFieldsEnclosedInQuotes = true;
        Columnas = lineas.ReadFields() ?? throw new InvalidDataException("El archivo está vacío.");
        Columnas[0] = Columnas[0].TrimStart('\uFEFF');
        if (Columnas.Length < 2 || Columnas.Any(string.IsNullOrWhiteSpace) || Columnas.Distinct().Count() != Columnas.Length)
            throw new InvalidDataException("Revisa los encabezados y el separador de comas.");
        while (!lineas.EndOfData)
        {
            var fila = lineas.ReadFields();
            if (fila?.Length != Columnas.Length) throw new InvalidDataException($"Fila {filas.Count + 2} incompleta.");
            filas.Add(fila);
        }
        string Buscar(params string[] nombres) => Columnas.FirstOrDefault(x => nombres.Contains(x, StringComparer.OrdinalIgnoreCase)) ?? "";
        Predeterminado = new(Buscar("Actividad", "Nombre"), Buscar("Programada", "Inicio", "Minutos desde despertar"), Buscar("Despertar"),
            Buscar("Minutos", "Duración prevista", "Duración del bloque"), Buscar("Categoría", "Categoria"));
    }
    public List<Bloque> VistaPrevia(Mapeo m, long? despertar = null)
    {
        var lista = new List<Bloque>();
        var ids = new HashSet<string>();
        for (int i = 0; i < filas.Count; i++)
        {
            string Celda(string columna) => Array.IndexOf(Columnas, columna) is int j && j >= 0 ? filas[i][j].Trim() : "";
            if (Celda("Prueba") is "Sí" or "Si" or "1") continue;
            string nombre = Celda(m.Nombre), hora = Celda(m.Hora), d = Celda(m.Duracion);
            var error = new InvalidDataException($"Fila {i + 2} inválida. Revisa actividad, hora programada, despertar y minutos.");
            if (nombre.Length == 0 || hora.Length == 0) throw error;
            int? minutos = null;
            if (d != "")
            {
                if (!int.TryParse(d, out int n) || n <= 0 || n > 10080) throw error;
                minutos = n;
            }
            long Fecha(string x)
            {
                if (!DateTimeOffset.TryParse(x, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var f)) throw error;
                return f.ToUnixTimeMilliseconds();
            }
            long a;
            if (int.TryParse(hora, out int desplazamiento))
            {
                if (desplazamiento is < 0 or > 10080) throw error;
                long baseDia = Celda(m.Despertar) != "" ? Fecha(Celda(m.Despertar)) : despertar ?? throw error;
                a = baseDia + 60000L * desplazamiento;
            }
            else a = Fecha(hora);
            string id = $"{a}/{nombre.ToUpperInvariant()}";
            if (ids.Add(id)) lista.Add(new(id, a, nombre, minutos, Celda(m.Categoria)));
        }
        return lista;
    }
}
