using Tiempo;
using Xunit;

public class Medicion
{
    public const long Min = 60_000;

    [Fact]
    public void HoraCompleta_Memoria_BaseReabierta_Reporte()
    {
        using var temp = new Temporal();
        var memoria = new List<Tramo>();
        using (var db = new Archivo(temp.Ruta))
        {
            var reloj = new MotorTiempo(180);
            for (int i = 0; i <= 240; i++)
            {
                var t = i * 15000L;
                var estado = i < 120 ? Estado.Foco("wow") : Estado.Foco("code", ["wow", "code"]);
                reloj.Observar(new Marca(t, t), estado, Math.Max(0, t - 50 * Min));
                reloj.Confirmar(cambios =>
                {
                    foreach (var cambio in cambios) cambio.Aplicar(memoria);
                    db.Guardar(cambios);
                });
            }
            Verificar(memoria);
        }
        using var otra = new Archivo(temp.Ruta);
        Verificar(otra.Leer(0, 60 * Min));
        var resumen = otra.Reporte(0, 60 * Min);
        Assert.Equal(50 * Min, resumen.Activo);
        Assert.Equal(10 * Min, resumen.Ausencia);
        Assert.Equal(30 * Min, resumen.Aplicaciones["wow"].Activa);
        Assert.Equal(20 * Min, resumen.Aplicaciones["code"].Activa);
    }

    static void Verificar(List<Tramo> filas)
    {
        Assert.Equal(3, filas.Count);
        var r = new Resumen(filas);
        Assert.Equal(new Metrica(60 * Min, 30 * Min, 30 * Min), r.Aplicaciones["wow"]);
        Assert.Equal(new Metrica(30 * Min, 30 * Min, 20 * Min), r.Aplicaciones["code"]);
        Assert.Equal(30 * Min, r.Aplicaciones["wow"].Segundo);
        Assert.Equal(10 * Min, r.Aplicaciones["code"].Inactiva);
        Assert.Equal(50 * Min, r.Activo);
        Assert.Equal(10 * Min, r.Ausencia);
        foreach (var m in r.Aplicaciones.Values)
        {
            Assert.Equal(m.Abierta, m.Frente + m.Segundo);
            Assert.Equal(m.Frente, m.Activa + m.Inactiva);
        }
    }
}

public sealed class Temporal : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("MiTiempo-").FullName;
    public string Ruta => Path.Combine(dir, "prueba.db");
    public void Dispose() => Directory.Delete(dir, true);
}
