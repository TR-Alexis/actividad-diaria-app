namespace Tiempo;

public sealed partial class Archivo
{
    (long a, long b, List<Tramo> filas)? anterior;
    public bool PuedeDeshacer => anterior != null;

    public void Recuperar(long ahora, bool pausa, string zona)
    {
        var fin = Ultimo;
        if (fin <= 0 || ahora <= fin) return;
        Guardar([new(fin, ahora, new(fin, ahora, Estado.Corte(pausa ? Estado.Pausa : Estado.SinDatos), zona))]);
    }

    void Reescribir(long a, long b, Func<Estado, Estado?> editar)
    {
        var nuevos = new List<Tramo>();
        foreach (var t in Consulta(a, b, true))
            foreach (var s in t.Editar(a, b, editar)) Cambio.Agregar(nuevos, s);
        Sustituir(a, b, nuevos);
    }
    public static Estado Corregido(Estado e, string app, bool ausencia)
    {
        app = Opciones.Nombre(app);
        if (e.Hueco != "" || string.IsNullOrEmpty(app) || app.Contains('|') || app.Length > 128)
            throw new ArgumentException("Selecciona tiempo observado e indica un ejecutable válido.");
        return Estado.Foco(app, e.Apps(), app == e.Frente ? e.Titulo : "", e.Tabs()) with { Manual = true, Ausente = ausencia };
    }
    public void Corregir(long a, long b, string app, bool ausencia, Opciones opciones)
    {
        var original = Leer(a, b);
        if (original.Count != 1 || original[0].Ms != b - a) throw new ArgumentException("El tramo cambió. Actualiza el reporte.");
        var e = Corregido(original[0].Estado, app, ausencia);
        if (opciones.Filtrar(e).Hueco != "") throw new ArgumentException("La aplicación está excluida.");
        Transaccion(() => Reescribir(a, b, _ => e));
        anterior = (a, b, original);
    }
    public void Deshacer()
    {
        if (anterior is not { } copia) return;
        Transaccion(() => Reescribir(copia.a, copia.b, _ => copia.filas[0].Estado));
        anterior = null;
    }
    public void Borrar(long a, long b)
    {
        if (b <= a) return;
        Transaccion(() =>
        {
            Reescribir(a, b, _ => null);
            Ejecutar("DELETE FROM plan WHERE a>=$0 AND a<$1", a, b);
            Ejecutar("DELETE FROM jornada WHERE a>=$0 AND a<$1", a, b);
            Ejecutar("DELETE FROM meta WHERE clave LIKE 'resumen%'");
        });
        anterior = null;
    }
    public void Depurar(Opciones o)
    {
        Transaccion(() => Reescribir(long.MinValue, long.MaxValue, o.Filtrar));
        anterior = null;
        Ejecutar("PRAGMA wal_checkpoint(TRUNCATE)");
    }
}
