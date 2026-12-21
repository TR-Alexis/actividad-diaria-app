using System.Text.Json;
using System.Text;
using Microsoft.Data.Sqlite;
using static Tiempo.Periodos;
namespace Tiempo;

public sealed partial class Archivo
{
    public void Exportar(string destino, long a, long b, bool json, Opciones o)
    {
        if (Path.GetFullPath(destino).Equals(Path.GetFullPath(ruta), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("El destino coincide con la base en uso.");
        var datos = Leer(a, b).Select(t =>
        {
            var e = o.Filtrar(t.Estado);
            return new
            {
                InicioUTC = DateTimeOffset.FromUnixTimeMilliseconds(t.Inicio),
                FinUTC = DateTimeOffset.FromUnixTimeMilliseconds(t.Fin),
                t.Ms,
                t.Zona,
                e.Frente,
                e.Abiertas,
                e.Ausente,
                e.Hueco,
                e.Manual,
                e.Titulo,
                Pestanas = e.Tabs()
            };
        });
        if (json)
        {
            using var salida = File.Create(destino);
            JsonSerializer.Serialize(salida, datos);
            return;
        }
        using var csv = new StreamWriter(destino, false, new UTF8Encoding(true));
        static string Celda(string s)
        {
            if (s.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@') s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
        csv.WriteLine("InicioUTC,FinUTC,Milisegundos,Zona,Frente,Abiertas,Ausente,Hueco,Manual,Título,Pestañas");
        foreach (var t in datos)
            csv.WriteLine(string.Join(",", new[]{t.InicioUTC.ToString("O"),t.FinUTC.ToString("O"),t.Ms.ToString(),t.Zona,t.Frente,t.Abiertas,
                t.Ausente.ToString(),t.Hueco,t.Manual.ToString(),t.Titulo,JsonSerializer.Serialize(t.Pestanas)}.Select(Celda)));
    }

    public void Restaurar(string origen, Opciones o, long ahora)
    {
        if (Path.GetFullPath(origen).Equals(Path.GetFullPath(ruta), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Elige un respaldo externo.");
        using var fuente = Abrir(origen, SqliteOpenMode.ReadOnly);
        string? LeerValor(string sql)
        {
            using var c = fuente.CreateCommand(); c.CommandText = sql;
            return c.ExecuteScalar()?.ToString();
        }
        LeerValor("PRAGMA trusted_schema=OFF");
        if (LeerValor("PRAGMA user_version") != Version.ToString() || LeerValor("PRAGMA integrity_check") != "ok" ||
           LeerValor("PRAGMA foreign_key_check") != null ||
           LeerValor("SELECT count(*) FROM sqlite_master WHERE type IN ('view','trigger')") != "0" ||
           LeerValor("SELECT count(*) FROM sqlite_master WHERE type='table' AND name IN ('tramo','abierta','meta','jornada','plan')") != "5")
            throw new InvalidDataException("Respaldo incompatible o dañado.");
        // La restauración copia solo filas de datos a las tablas locales. Nunca ejecuta DDL del respaldo.
        void Filas(string sql, Action<SqliteDataReader> accion)
        {
            using var c = fuente.CreateCommand(); c.CommandText = sql;
            using var r = c.ExecuteReader();
            while (r.Read()) accion(r);
        }
        Copia(ruta + $".antes-{DateTime.UtcNow.Ticks}.bak");
        Transaccion(() =>
        {
            Ejecutar("DELETE FROM tramo;DELETE FROM meta;DELETE FROM jornada;DELETE FROM plan;");
            long fin = long.MinValue;
            Filas("SELECT a,b,zona,estado FROM tramo ORDER BY a", r =>
            {
                long a = r.GetInt64(0), b = r.GetInt64(1);
                if (a < fin || a >= b || b > ahora) throw new InvalidDataException("El respaldo contiene intervalos incompatibles con el reloj.");
                fin = b;
                var e = JsonSerializer.Deserialize<Estado>(r.GetString(3)) ?? throw new InvalidDataException();
                if (e.Hueco == "" && (!e.Apps().Contains(e.Frente) || e.Frente == "")) throw new InvalidDataException("Estado inconsistente.");
                var estado = o.Filtrar(e);
                Protocolo.Validar(new(1, 1, estado.Tabs()), new(1, false, o.Titulo, o.Url, true, Opciones.Lista(o.Dominios), Opciones.Lista(o.Titulos)));
                Insertar(new(a, b, estado, r.GetString(2)));
            });
            fin = long.MinValue;
            Filas("SELECT a,b FROM jornada ORDER BY a", r =>
            {
                var a = r.GetInt64(0); long? b = r.IsDBNull(1) ? null : r.GetInt64(1);
                if (a < fin || a > ahora || a >= b || b > ahora) throw new InvalidDataException("Jornada inválida.");
                fin = b ?? long.MaxValue;
                Ejecutar("INSERT INTO jornada VALUES($0,$1)", a, b);
            });
            Filas("SELECT id,a,nombre,minutos,categoria FROM plan", r => Ejecutar("INSERT INTO plan VALUES($0,$1,$2,$3,$4)", r[0], r[1], r[2], r[3], r[4]));
            Filas("SELECT clave,valor FROM meta WHERE clave LIKE 'aviso/%'", r => Poner(r.GetString(0), r.GetString(1)));
            var ultimo = Ultimo;
            if (ultimo != 0 && ultimo < ahora) Insertar(new(ultimo, ahora, Estado.Corte(Estado.SinDatos), TimeZoneInfo.Local.Id));
        });
        anterior = null;
    }

    public string Mantenimiento(string carpeta, Opciones o, bool inicio)
    {
        var hoy = DateTime.Today;
        var clave = hoy.ToString("yyyyMMdd");
        var dir = Directory.CreateDirectory(Path.Combine(carpeta, "Respaldos")).FullName;
        var destino = Path.Combine(dir, "MiTiempo-" + clave + ".db");
        if (!File.Exists(destino) && Ultimo != 0)
        {
            if (o.Retencion > 0) Borrar(long.MinValue, Utc(hoy.AddDays(1 - o.Retencion)));
            Copia(destino + ".tmp");
            File.Move(destino + ".tmp", destino, true);
            foreach (var f in Directory.EnumerateFiles(dir, "MiTiempo-????????.db").OrderDescending().Skip(7))
                if (DateTime.TryParseExact(Path.GetFileNameWithoutExtension(f)[9..], "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out _)) File.Delete(f);
        }
        if (Valor("resumenDia") == clave || Ultimo == 0) return "";
        var anterior = Utc(hoy.AddDays(-1));
        if (Numero("SELECT count(*) FROM tramo WHERE b>$0 AND a<$1", anterior, Utc(hoy)) == 0) return "";
        Poner("resumenDia", clave);
        return "Ayer · " + Resumir(anterior, Utc(hoy));
    }
}
