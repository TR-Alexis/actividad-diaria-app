using Tiempo;
using Xunit;
using static Medicion;

public class Casos
{
    static List<Tramo> Serie(params (long ms, Estado e, long idle)[] muestras)
    {
        var motor = new MotorTiempo();
        var datos = new List<Tramo>();
        foreach (var x in muestras)
        {
            motor.Observar(new(x.ms, x.ms), x.e, x.idle);
            motor.Confirmar(l => { foreach (var c in l) c.Aplicar(datos); });
        }
        return datos;
    }
    static readonly Estado code = Estado.Foco("code");
    static readonly Estado wow = Estado.Foco("wow");
    static Estado Firefox(bool git) => Estado.Foco("firefox", ["firefox", "firefox", "firefox"], tabs: [
        new(11,"github.com",git),new(12,"youtube.com",!git),new(13,"github.com")]);

    [Fact]
    public void TresVentanasSoloUnaActiva()
    {
        var tramos = Serie((0, Firefox(true), 0), (2 * Min, Firefox(true), 0), (4 * Min, Firefox(false), 0),
            (6 * Min, Firefox(false), 0), (8 * Min, Firefox(false), 0), (10 * Min, Firefox(false), 0));
        var r = new Resumen(tramos);
        Assert.Equal(new Metrica(10 * Min, 10 * Min, 10 * Min), r.Aplicaciones["firefox"]);
        Assert.Equal(10 * Min, r.Activo);
        Assert.Equal(4 * Min, r.Dominios["github.com"].Activa);
        Assert.Equal(10 * Min, r.Dominios["github.com"].Abierta);
        Assert.Equal(6 * Min, r.Dominios["youtube.com"].Activa);
        Assert.Equal(r.Activo, r.Pestanas.Values.Sum(p => p.Activa));
    }

    [Fact]
    public void Provisional179_Reclasifica180_RegresoConservado()
    {
        var previo = new Resumen(Serie((0, code, 0), (179000, code, 179000)));
        Assert.Equal(179000, previo.Activo);
        var r = new Resumen(Serie((0, code, 0), (179000, code, 179000), (180000, code, 180000), (181000, code, 0), (182000, code, 0)));
        Assert.Equal(181000, r.Ausencia);
        Assert.Equal(1000, r.Activo);
        var entreMuestras = new Resumen(Serie((0, code, 0), (179000, code, 179000), (181000, code, 500)));
        Assert.Equal(180500, entreMuestras.Ausencia);
    }

    [Fact]
    public void RapidezUnionCierreYSinIdentificar()
    {
        var dos = Estado.Foco("code", ["code", "code", "wow"]);
        var sin = Estado.Foco(Estado.Desconocida, ["wow"]);
        var r = new Resumen(Serie((0, dos, 0), (50, dos, 0), (125, wow, 0), (165, sin, 0), (200, sin, 0)));
        Assert.Equal(125, r.Aplicaciones["code"].Abierta);
        Assert.Equal(40, r.Aplicaciones["wow"].Activa);
        Assert.Equal(200, r.Aplicaciones["wow"].Abierta);
        Assert.Equal(35, r.Aplicaciones[Estado.Desconocida].Activa);
        Assert.Equal(2, r.Cambios);
    }
    [Fact]
    public void SecuenciaYDesconexion()
    {
        var p = new Permisos(1, false, false, false, false, [], []);
        var s = new Secuencia();
        Assert.True(s.Recibir(new(1, 4, Firefox(true).Tabs()), p));
        Assert.False(s.Recibir(new(1, 4, []), p));
        Assert.False(s.Recibir(new(1, 3, []), p));
        Assert.False(s.Recibir(new(0, 5, []), p));
        var inicial = Estado.Foco("firefox", tabs: s.Tabs);
        s.Limpiar();
        var sin = Estado.Foco("firefox", tabs: s.Tabs);
        var r = new Resumen(Serie((0, inicial, 0), (Min, sin, 0), (2 * Min, sin, 0)));
        Assert.Equal(Min, r.Dominios[Resumen.SinDetalle].Activa);
        Assert.Equal(Min, r.Dominios["github.com"].Activa);
    }
    [Fact]
    public void SuspenderBloquearPausarReiniciar()
    {
        var r = new Resumen(Serie((0, code, 0), (Min, Estado.Corte("Suspensión"), 0), (121 * Min, code, 0),
            (122 * Min, Estado.Corte("Bloqueo"), 0), (123 * Min, Estado.Corte(Estado.Pausa), 0), (128 * Min, code, 0), (129 * Min, code, 0)));
        Assert.Equal(3 * Min, r.Activo);
        Assert.Equal(3 * Min, r.Aplicaciones["code"].Abierta);
        Assert.Equal(120 * Min, r.Huecos["Suspensión"]);
        using var temp = new Temporal();
        using (var db = new Archivo(temp.Ruta)) db.Guardar([new(0, Min, new(0, Min, code, "UTC"))]);
        using var trasFallo = new Archivo(temp.Ruta);
        trasFallo.Recuperar(6 * Min, false, "UTC");
        trasFallo.Recuperar(6 * Min, false, "UTC");
        trasFallo.Recuperar(7 * Min, true, "UTC");
        var informe = trasFallo.Reporte(0, 7 * Min);
        Assert.Equal(5 * Min, informe.Huecos[Estado.SinDatos]);
        Assert.Equal(Min, informe.Huecos[Estado.Pausa]);
        Assert.Equal(Min, informe.Activo);
        var config = temp.Ruta + ".json";
        new Opciones { Pausa = true }.Guardar(config);
        Assert.True(Opciones.Leer(config).Pausa);
    }
    [Fact]
    public void NoReclasificaAntesDePausaNiExcepcion()
    {
        var juego = wow with { Excepcion = true };
        var r = new Resumen(Serie((0, code, 0), (Min, Estado.Corte(Estado.Pausa), 0), (2 * Min, juego, 0),
            (10 * Min, code, 8 * Min), (15 * Min, code, 13 * Min)));
        Assert.Equal(9 * Min, r.Activo);
        Assert.Equal(5 * Min, r.Ausencia);
    }

    [Fact]
    public void JornadaNocheLimitesYCorreccion()
    {
        long h = 60 * Min;
        using var temp = new Temporal();
        using var db = new Archivo(temp.Ruta);
        db.Guardar([new(22 * h, 30 * h, new(22 * h, 30 * h, code, "UTC"))]);
        db.Jornada(new(22 * h, 30 * h), 31 * h);
        Assert.Equal(8 * h, db.Reporte(22 * h, 30 * h).Activo);
        Assert.Equal(2 * h, db.Reporte(0, 24 * h).Activo);
        Assert.Equal(6 * h, db.Reporte(24 * h, 48 * h).Activo);
        Assert.Throws<ArgumentException>(() => db.Jornada(new(29 * h, null), 31 * h));
        Assert.Throws<ArgumentException>(() => db.Jornada(new(32 * h, null), 31 * h));
        db.Jornada(new(21 * h, 30 * h), 31 * h, 22 * h);
        Assert.Single(db.Jornadas());
        Assert.Equal(22 * h, db.Leer(0, 40 * h).Single().Inicio);
        Assert.Contains("60 min sin", db.Resumir(21 * h, 30 * h));
    }
    [Fact]
    public void RelojAdelantadoYAtrasado()
    {
        var motor = new MotorTiempo();
        motor.Observar(new(0, 0), code, 0);
        motor.Observar(new(10 * Min, Min), code, 0);
        Assert.True(motor.Salto);
        motor.Observar(new(3 * Min, 2 * Min), code, 0);
        Assert.True(motor.Salto);
        var filas = new List<Tramo>();
        motor.Confirmar(l => { foreach (var c in l) c.Aplicar(filas); });
        var r = new Resumen(filas);
        Assert.Equal(2 * Min, r.Activo);
        Assert.Equal(9 * Min, r.Huecos[Estado.SinDatos]);
        Assert.All(filas, t => Assert.True(t.Ms > 0));
    }
    [Fact]
    public void DatosPrivadosNoLleganABaseNiRespaldo()
    {
        using var temp = new Temporal();
        var o = new Opciones { Dominios = "privado-marca.test", Titulos = "TITULO_PROHIBIDO", Titulo = true, Url = true };
        var estado = o.Filtrar(Estado.Foco("firefox", tabs: [new(7, "privado-marca.test", true, Url: "https://privado-marca.test/URL_OCULTA")]));
        var oculto = o.Filtrar(Estado.Foco("code", titulo: "TITULO_PROHIBIDO"));
        var log = new List<string>();
        using (var db = new Archivo(temp.Ruta))
        {
            db.Guardar([new(0, Min, new(0, Min, estado, "UTC")), new(Min, 2 * Min, new(Min, 2 * Min, oculto, "UTC"))]);
            log.Add(db.Resumir(0, 2 * Min));
            db.Copia(temp.Ruta + ".bak");
            foreach (var json in new[] { false, true }) db.Exportar(temp.Ruta + "." + json, 0, 2 * Min, json, o);
        }
        File.WriteAllLines(temp.Ruta + ".log", log);
        foreach (var ruta in Directory.GetFiles(Path.GetDirectoryName(temp.Ruta)!))
        {
            var texto = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(ruta));
            foreach (var dato in new[] { "privado-marca", "TITULO_PROHIBIDO", "URL_OCULTA" }) Assert.DoesNotContain(dato, texto);
        }
    }
    [Fact]
    public void CorrigeDeshaceRepiteCsvYRestaura()
    {
        using var temp = new Temporal();
        var csv = temp.Ruta + ".csv";
        File.WriteAllText(csv, "Actividad,Despertar,Minutos desde despertar,Minutos,Categoría\n\"Plan, A\",2026-12-20 07:00:00 -07:00,30,60,Estudio\n");
        var lector = new Importador(csv);
        var datos = lector.VistaPrevia(lector.Predeterminado);
        Assert.Equal("Plan, A", datos.Single().Nombre);
        using var db = new Archivo(temp.Ruta);
        Assert.Equal(1, db.Importar(datos));
        Assert.Equal(0, db.Importar(datos));
        db.Guardar([new(0, 10 * Min, new(0, 10 * Min, code, "UTC"))]);
        var resumen = db.Resumir(0, 10 * Min);
        db.Corregir(2 * Min, 6 * Min, "wow", true, new());
        Assert.Equal(3, db.Leer(0, 10 * Min).Count);
        Assert.NotEqual(resumen, db.Resumir(0, 10 * Min));
        db.Deshacer();
        Assert.Equal(resumen, db.Resumir(0, 10 * Min));
        Assert.Single(db.Leer(0, 10 * Min));
        db.Copia(temp.Ruta + ".bak");
        db.Borrar(2 * Min, 5 * Min);
        Assert.Equal(7 * Min, db.Reporte(0, 10 * Min).Activo);
        db.Restaurar(temp.Ruta + ".bak", new(), 10 * Min);
        Assert.Single(db.Plan(0, long.MaxValue));
        Assert.Equal(resumen, db.Resumir(0, 10 * Min));
    }

    [Fact]
    public void MiDiaNoConfundeDuracionJornada()
    {
        using var temp = new Temporal();
        File.WriteAllText(temp.Ruta, "Fecha,Prueba,Duración,Actividad,Programada\n2026-12-20,No,12:00,Comer,2026-12-20 14:00:00 -07:00\n2026-12-20,Sí,10:00,Prueba,2026-12-20 14:05:00 -07:00");
        var lector = new Importador(temp.Ruta);
        Assert.Null(lector.VistaPrevia(lector.Predeterminado).Single().Minutos);
    }
    [Fact]
    public async Task ValidarTramasDelHost()
    {
        var p = new Permisos(1, false, true, true, true, ["privado.test"], ["secreto"]);
        foreach (var tab in new Pestana[]{new(1,"privado.test"),new(1,"www.privado.test"),new(1,"abc.test",Titulo:"SECRETO"),
            new(1,"abc.test",Url:"https://abc.test/?dato"),new(1,"abc.test",Url:"https://x:y@abc.test"),new(1,"abc.test",Video:true)})
            Assert.Throws<InvalidDataException>(() => Protocolo.Validar(new(1, 1, [tab]), p));
        using var s = new MemoryStream();
        await Protocolo.Enviar(s, p); s.Position = 0;
        Assert.Equal(1, (await Protocolo.Leer<Permisos>(s)).Version);
        await Assert.ThrowsAsync<InvalidDataException>(() => Protocolo.Leer<Mensaje>(new MemoryStream([255, 255, 255, 255])));
    }
    [Fact]
    public void ReintentoTrasFallaNoPierdeTramos()
    {
        var motor = new MotorTiempo();
        motor.Observar(new(0, 0), code, 0);
        motor.Observar(new(Min, Min), wow, 0);
        Assert.Throws<IOException>(() => motor.Confirmar(_ => throw new IOException()));
        Assert.True(motor.Pendiente);
        var lista = new List<Tramo>();
        motor.Confirmar(l => { foreach (var c in l) c.Aplicar(lista); });
        Assert.Single(lista); Assert.False(motor.Pendiente);
    }
}
