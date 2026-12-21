using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace Tiempo;

public sealed partial class Archivo : IDisposable
{
    readonly SqliteConnection db;
    readonly string ruta;
    const int Version = 2;

    static SqliteConnection Abrir(string path, SqliteOpenMode modo = SqliteOpenMode.ReadWriteCreate)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = modo, Pooling = false, DefaultTimeout = 2 }.ToString());
        c.Open();
        return c;
    }

    public Archivo(string path)
    {
        ruta = path;
        db = Abrir(path);
        try
        {
            Ejecutar("PRAGMA foreign_keys=ON; PRAGMA secure_delete=ON; PRAGMA trusted_schema=OFF;");
            long version = Numero("PRAGMA user_version");
            if (version > Version) throw new InvalidDataException("Base creada con una versión más reciente.");
            if (version > 0 && version < Version) Copia(path + $".v{version}-{DateTime.UtcNow.Ticks}.bak");
            Transaccion(() =>
            {
                if (version < 1) Ejecutar("""
                    CREATE TABLE tramo(a INTEGER PRIMARY KEY, b INTEGER NOT NULL CHECK(b>a),
                      ms INTEGER GENERATED ALWAYS AS (b-a) STORED, zona TEXT NOT NULL, estado TEXT NOT NULL);
                    CREATE INDEX por_fin ON tramo(b);
                    CREATE TABLE abierta(app TEXT, a INTEGER REFERENCES tramo(a) ON DELETE CASCADE, PRIMARY KEY(a,app));
                    CREATE INDEX por_app ON abierta(app,a);
                    PRAGMA user_version=1;
                    """);
                if (version < 2) Ejecutar("""
                    CREATE TABLE meta(clave TEXT PRIMARY KEY, valor TEXT NOT NULL);
                    CREATE TABLE jornada(a INTEGER PRIMARY KEY,b INTEGER);
                    CREATE TABLE plan(id TEXT PRIMARY KEY,a INTEGER NOT NULL,nombre TEXT,minutos INTEGER,categoria TEXT);
                    CREATE INDEX por_hora ON plan(a);
                    PRAGMA user_version=2;
                    """);
            });
            Ejecutar("PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL");
        }
        catch { db.Dispose(); throw; }
    }

    SqliteCommand Comando(string sql, params object?[] args)
    {
        var c = db.CreateCommand();
        c.CommandText = sql;
        for (int i = 0; i < args.Length; i++) c.Parameters.AddWithValue("$" + i, args[i] ?? DBNull.Value);
        return c;
    }
    int Ejecutar(string sql, params object?[] args)
    {
        using var c = Comando(sql, args);
        return c.ExecuteNonQuery();
    }
    long Numero(string sql, params object?[] args)
    {
        using var c = Comando(sql, args);
        return Convert.ToInt64(c.ExecuteScalar());
    }
    void Transaccion(Action accion)
    {
        using var tx = db.BeginTransaction();
        accion();
        tx.Commit();
    }
    public string? Valor(string clave)
    {
        using var c = Comando("SELECT valor FROM meta WHERE clave=$0", clave);
        return c.ExecuteScalar() as string;
    }
    public void Poner(string clave, string valor) => Ejecutar("INSERT OR REPLACE INTO meta VALUES($0,$1)", clave, valor);

    List<Tramo> Consulta(long a, long b, bool bordes)
    {
        var lista = new List<Tramo>();
        using var c = Comando(bordes ?
            "SELECT a,b,zona,estado FROM tramo WHERE b>=$0 AND a<=$1 ORDER BY a" :
            "SELECT a,b,zona,estado FROM tramo WHERE b>$0 AND a<$1 ORDER BY a", a, b);
        using var r = c.ExecuteReader();
        while (r.Read())
        {
            var t = new Tramo(r.GetInt64(0), r.GetInt64(1), JsonSerializer.Deserialize<Estado>(r.GetString(3))!, r.GetString(2));
            lista.Add(bordes ? t : t.Recortar(a, b));
        }
        return lista;
    }
    public List<Tramo> Leer(long a, long b) => a < b ? Consulta(a, b, false) : [];
    public Resumen Reporte(long a, long b) => new(Leer(a, b));
    public long Activo(long a, long b) => Numero("""
        SELECT coalesce(sum(min(b,$1)-max(a,$0)),0) FROM tramo
        WHERE b>$0 AND a<$1 AND json_extract(estado,'$.Activa')=1
        """, a, b);
    public long Ultimo => Numero("SELECT coalesce(max(b),0) FROM tramo");

    void Insertar(Tramo t)
    {
        Ejecutar("INSERT INTO tramo(a,b,zona,estado) VALUES($0,$1,$2,$3)", t.Inicio, t.Fin, t.Zona, JsonSerializer.Serialize(t.Estado));
        foreach (var app in t.Estado.Apps()) Ejecutar("INSERT INTO abierta VALUES($0,$1)", app, t.Inicio);
    }
    void Sustituir(long a, long b, List<Tramo> lista)
    {
        Ejecutar("DELETE FROM tramo WHERE b>=$0 AND a<=$1", a, b);
        foreach (var t in lista) Insertar(t);
    }
    public void Guardar(IReadOnlyList<Cambio> cambios)
    {
        Transaccion(() =>
        {
            foreach (var cambio in cambios)
            {
                long a = cambio.Desde, b = cambio.Hasta;
                if (cambio.Nuevo is Tramo t)
                {
                    if (Ejecutar("UPDATE tramo SET b=$1 WHERE b=$0 AND zona=$2 AND estado=$3", a, b, t.Zona, JsonSerializer.Serialize(t.Estado)) > 0) continue;
                    if (Ultimo > a) throw new InvalidOperationException("Se detectó un intervalo superpuesto.");
                    Insertar(t);
                }
                else
                {
                    var lista = Consulta(a, b, true);
                    cambio.Aplicar(lista);
                    Sustituir(a, b, lista);
                }
            }
        });
    }
    public void Copia(string destino)
    {
        if (Path.GetFullPath(destino).Equals(Path.GetFullPath(ruta), StringComparison.OrdinalIgnoreCase))
            throw new IOException("Selecciona un archivo distinto de la base en uso.");
        using var copia = Abrir(destino);
        db.BackupDatabase(copia);
    }
    public void Dispose() => db.Dispose();
}
