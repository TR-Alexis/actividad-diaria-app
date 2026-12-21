using Tiempo;
using Xunit;
using static Medicion;

public class Complementarias
{
    [Fact]
    public void CincoMinutosConUmbralTemporal()
    {
        var motor = new MotorTiempo(30);
        var filas = new List<Tramo>();
        for (int s = 0; s <= 300; s++)
        {
            var app = Estado.Foco(s < 120 ? "notepad" : "calculadora");
            motor.Observar(new(s * 1000, s * 1000), app, Math.Max(0, s - 240) * 1000);
            if (s % 15 == 0) motor.Confirmar(cambios => { foreach (var c in cambios) c.Aplicar(filas); });
        }
        var resumen = new Resumen(filas);
        Assert.Equal(2 * Min, resumen.Aplicaciones["notepad"].Activa);
        Assert.Equal(2 * Min, resumen.Aplicaciones["calculadora"].Activa);
        Assert.Equal(4 * Min, resumen.Activo); Assert.Equal(Min, resumen.Ausencia);
        motor.Umbral = 180000;
    }
    [Fact]
    public void RespaldoAutomaticoConsistenteYRestauracionFallida()
    {
        using var temp = new Temporal();
        var carpeta = Path.GetDirectoryName(temp.Ruta)!;
        var t = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        using var db = new Archivo(temp.Ruta);
        db.Guardar([new(t - Min, t, new(t - Min, t, Estado.Foco("code"), "UTC"))]);
        db.Mantenimiento(carpeta, new(), true);
        db.Mantenimiento(carpeta, new(), true);
        var copia = Directory.GetFiles(Path.Combine(carpeta, "Respaldos")).Single();
        using (var otro = new Archivo(copia)) Assert.Equal(Min, otro.Activo(t - Min, t));
        Assert.Throws<InvalidDataException>(() => db.Restaurar(copia, new(), t - Min));
        Assert.Equal(Min, db.Activo(t - Min, t));
    }
    [Fact]
    public void PrioridadCategoriasEInterseccionFirefox()
    {
        var o = new Opciones { Reglas = [new("Dominio", "github.com", "Estudio"), new("Ejecutable", "firefox", "Navegación")] };
        var s = Estado.Foco("firefox", tabs: [new(1, "gist.github.com", true), new(2, "youtube.com", Audio: true)]);
        Assert.Equal("Estudio", o.Categoria(s));
        var r = new Resumen([new(0, Min, s, "UTC"), new(Min, 2 * Min, Estado.Foco("code", ["firefox"], tabs: s.Tabs()), "UTC")]);
        Assert.Equal(Min, r.Dominios["gist.github.com"].Activa);
        Assert.Equal(0, r.Dominios["youtube.com"].Activa);
        Assert.Equal(2 * Min, r.Activo);
    }
    [Fact]
    public void DepurarAlCambiarExclusiones()
    {
        using var temp = new Temporal();
        using var db = new Archivo(temp.Ruta);
        db.Guardar([new(0, Min, new(0, Min, Estado.Foco("code", titulo: "proyecto privado"), "UTC"))]);
        db.Depurar(new Opciones { Titulos = "privado" });
        Assert.Empty(db.Reporte(0, Min).Aplicaciones);
        Assert.Equal(0, db.Activo(0, Min));
    }
}
