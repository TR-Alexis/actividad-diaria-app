namespace Tiempo;

public record Jornada(long Inicio, long? Fin);
public record Bloque(string Id, long Inicio, string Nombre, int? Minutos, string Categoria);
public record Concentracion(long Inicio, long Fin, string App)
{
    public long Ms => Fin - Inicio;
}

public static class Periodos
{
    public static long Utc(DateTime local)
    {
        if (TimeZoneInfo.Local.IsInvalidTime(local)) throw new ArgumentException("Hora local inexistente.");
        return new DateTimeOffset(local).ToUnixTimeMilliseconds();
    }
    public static DateTime Local(long utc) => DateTimeOffset.FromUnixTimeMilliseconds(utc).LocalDateTime;
    public static DateTime Inicio(DateTime d, string periodo) => periodo switch
    {
        "Semana" => d.Date.AddDays(-((int)d.DayOfWeek + 6) % 7),
        "Mes" => new(d.Year, d.Month, 1),
        "Año" => new(d.Year, 1, 1),
        _ => d.Date
    };
    public static DateTime Sumar(DateTime d, string periodo, int n) => periodo switch
    {
        "Semana" => d.AddDays(7 * n),
        "Mes" => d.AddMonths(n),
        "Año" => d.AddYears(n),
        _ => d.AddDays(n)
    };

    public static List<Concentracion> Sesiones(IEnumerable<Tramo> filas, Opciones o)
    {
        var sesiones = new List<Concentracion>();
        var productivas = Opciones.Lista(o.Productivas);
        foreach (var t in filas.Where(t => t.Estado.Activa && productivas.Contains(o.Categoria(t.Estado), StringComparer.OrdinalIgnoreCase)))
        {
            if (sesiones.Count > 0 && sesiones[^1].Fin == t.Inicio && sesiones[^1].App == t.Estado.Frente)
                sesiones[^1] = sesiones[^1] with { Fin = t.Fin };
            else sesiones.Add(new(t.Inicio, t.Fin, t.Estado.Frente));
        }
        return sesiones.Where(t => t.Ms >= 25 * 60000).ToList();
    }
    public static long[,] Mapa(IEnumerable<Tramo> filas)
    {
        var mapa = new long[7, 24];
        foreach (var t in filas.Where(t => t.Estado.Activa))
        {
            for (long a = t.Inicio; a < t.Fin;)
            {
                var d = Local(a);
                var b = Math.Min(t.Fin, a + 3600000 - (long)d.TimeOfDay.TotalMilliseconds % 3600000);
                mapa[((int)d.DayOfWeek + 6) % 7, d.Hour] += b - a;
                a = b;
            }
        }
        return mapa;
    }
}
