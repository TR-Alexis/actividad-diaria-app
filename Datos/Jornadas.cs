namespace Tiempo;

public sealed partial class Archivo
{
    public List<Jornada> Jornadas()
    {
        var lista = new List<Jornada>();
        using var c = Comando("SELECT a,b FROM jornada ORDER BY a DESC");
        using var r = c.ExecuteReader();
        while (r.Read()) lista.Add(new(r.GetInt64(0), r.IsDBNull(1) ? null : r.GetInt64(1)));
        return lista;
    }
    public void Jornada(Jornada dia, long ahora, long? anterior = null)
    {
        if (dia.Inicio > ahora || dia.Fin > ahora || dia.Fin <= dia.Inicio)
            throw new ArgumentException("La jornada debe empezar antes de terminar y no puede adelantarse al reloj.");
        Transaccion(() =>
        {
            if (anterior.HasValue && Ejecutar("DELETE FROM jornada WHERE a=$0", anterior.Value) != 1) throw new ArgumentException("No existe la jornada.");
            if (Numero("SELECT count(*) FROM jornada WHERE a<$0 AND (b IS NULL OR b>$1)", dia.Fin ?? long.MaxValue, dia.Inicio) > 0)
                throw new ArgumentException("Esta jornada se superpone con otra.");
            Ejecutar("INSERT INTO jornada VALUES($0,$1)", dia.Inicio, dia.Fin);
        });
    }
    public int Importar(IEnumerable<Bloque> bloques)
    {
        int n = 0;
        Transaccion(() =>
        {
            foreach (var b in bloques)
                n += Ejecutar("INSERT OR IGNORE INTO plan VALUES($0,$1,$2,$3,$4)", b.Id, b.Inicio, b.Nombre, b.Minutos, b.Categoria);
        });
        return n;
    }
    public void Vincular(string id, string categoria) => Ejecutar("UPDATE plan SET categoria=$1 WHERE id=$0", id, categoria);
    public List<Bloque> Plan(long a, long b)
    {
        var lista = new List<Bloque>();
        using var c = Comando("SELECT id,a,nombre,minutos,categoria FROM plan WHERE a>=$0 AND a<$1 ORDER BY a", a, b);
        using var r = c.ExecuteReader();
        while (r.Read()) lista.Add(new(r.GetString(0), r.GetInt64(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetInt32(3), r.GetString(4)));
        return lista;
    }
    public string Resumir(long a, long b)
    {
        var r = Reporte(a, b);
        long falta = Math.Max(0, b - a - r.Activo - r.Ausencia);
        return $"{r.Activo / 60000} min activos · {r.Ausencia / 60000} min de ausencia · {falta / 60000} min sin observación";
    }
}
