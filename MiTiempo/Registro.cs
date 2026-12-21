using Microsoft.Data.Sqlite;

namespace MiTiempo;

public record Diagnostico(DateTime Hora, string Fuente, string Motivo);
public record Lectura(Estado Estado, long Duracion, long Ahora, bool Firefox, string Error, Diagnostico[] Eventos);

public sealed class Registro : IDisposable
{
    readonly string ajustes;
    readonly Thread hilo;
    readonly Queue<Diagnostico> eventos = [];
    readonly MotorTiempo motor = new();
    Dispatcher cola = null!;
    Archivo db = null!;
    Windows windows = null!;
    DispatcherTimer reloj = null!;
    Canal navegador = null!;
    Opciones opciones;
    nint ultimoFoco;
    long ultimaMuestra, guardado, revision, proximoIntento;
    bool bloqueado, muestreando, terminando;
    Estado? baseActual;
    string error = "";
    public static long Utc => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public Registro(string carpeta, Opciones o, string archivo)
    {
        ajustes = archivo;
        opciones = o;
        var listo = new TaskCompletionSource();
        hilo = new Thread(() =>
        {
            try
            {
                cola = Dispatcher.CurrentDispatcher;
                using var datos = new Archivo(Path.Combine(carpeta, "tiempo.db"));
                db = datos;
                db.Recuperar(Utc, o.Pausa, TimeZoneInfo.Local.Id);
                using var fuente = new Windows(Muestrear);
                windows = fuente;
                using var canal = new Canal(cola, () => opciones, () => bloqueado, () => Muestrear("Firefox", true));
                navegador = canal;
                reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                reloj.Tick += (_, _) => Muestrear("Comprobación", false);
                Muestrear("Inicio", true);
                reloj.Start();
                listo.SetResult();
                Dispatcher.Run();
            }
            catch (Exception ex) { if (!listo.TrySetException(ex)) error = "Se interrumpió el monitor. Reinicia Mi Tiempo."; }
        })
        { IsBackground = true, Name = "Observación de Windows" };
        hilo.SetApartmentState(ApartmentState.STA);
        hilo.Start();
        listo.Task.GetAwaiter().GetResult();
    }

    void Anotar(string fuente, string motivo)
    {
        eventos.Enqueue(new(DateTime.Now, fuente, motivo));
        if (eventos.Count > 80) eventos.Dequeue();
    }
    void Muestrear(string origen, bool comprobar)
    {
        if (muestreando || terminando) return;
        if (opciones.Pausa && origen is "Foco de Windows" or "Ventanas") return;
        muestreando = true;
        try
        {
            long mono = Windows.GetTickCount64(), utc = Utc;
            var zona = TimeZoneInfo.Local.Id;
            var anterior = motor.Actual;
            var corte = opciones.Pausa ? Estado.Pausa : windows.Corte;
            if (corte == "" && !Windows.Disponible()) corte = "Bloqueo";
            long idle = corte == "" ? Windows.Inactividad(mono) : 0;
            if (idle < 0) { corte = Estado.SinDatos; idle = 0; }
            if (ultimaMuestra > 0 && mono - ultimaMuestra > 30000 && anterior?.Hueco == "")
            {
                motor.Observar(new(motor.Ahora, ultimaMuestra, zona), Estado.Corte(Estado.SinDatos), 0);
                Anotar("Recuperación", "Interrupción sin evidencia");
            }
            ultimaMuestra = mono;
            if (bloqueado != (corte != ""))
            {
                bloqueado = corte != "";
                navegador.Actualizar();
            }
            if (bloqueado) baseActual = Estado.Corte(corte);
            else
            {
                var h = Windows.GetForegroundWindow();
                bool nuevo = h != ultimoFoco;
                if (comprobar || nuevo || baseActual == null || baseActual.Hueco != "" || mono - revision >= 5000)
                {
                    if (nuevo && navegador.Conectado) navegador.Actualizar(false);
                    ultimoFoco = h;
                    baseActual = Windows.Capturar(h, opciones, navegador.Tabs);
                    revision = mono;
                }
            }
            motor.Umbral = opciones.Umbral * 1000L;
            motor.Observar(new(Math.Max(utc, anterior == null ? db.Ultimo : 0), mono, zona), baseActual!, idle);
            var actual = motor.Actual!;
            var transicion = actual != anterior;
            if (transicion || motor.Salto)
            {
                string motivo = motor.Salto ? "Cambio del reloj" : actual.Hueco != "" ? actual.Hueco :
                    actual.Ausente ? "Umbral de ausencia" : anterior?.Ausente == true ? "Nueva entrada" :
                    actual.Excepcion ? "Excepción autorizada" : anterior?.Frente != actual.Frente ? "Primer plano" :
                    anterior?.Web != actual.Web ? "Cambio de pestañas" : "Cambio de ventanas o título";
                Anotar(origen, motivo);
            }
            // La pausa ya está guardada en preferencias y se reconstruye hasta el siguiente inicio.
            var intervalo = actual.Hueco == Estado.Pausa ? 300000 : 15000;
            if ((transicion || motor.Salto || mono - guardado >= intervalo || error != "") && mono >= proximoIntento) Guardar();
        }
        catch (Exception) { error = "Falló la lectura del estado. Se volverá a comprobar."; baseActual = null; }
        finally { muestreando = false; }
    }
    bool Guardar()
    {
        for (int intento = 0; intento < 3; intento++)
        {
            try
            {
                motor.Confirmar(db.Guardar);
                guardado = Windows.GetTickCount64();
                error = "";
                return true;
            }
            catch (Exception ex) when (ex is SqliteException or IOException or InvalidOperationException)
            { if (intento < 2) Thread.Sleep(50 * (intento + 1)); }
        }
        error = "No se pudo guardar. Reintento en 30 segundos.";
        proximoIntento = Windows.GetTickCount64() + 30000;
        Anotar("SQLite", "Escritura pendiente");
        return false;
    }
    public Lectura Leer() => cola.Invoke(() => new Lectura(motor.Actual ?? Estado.Corte(Estado.SinDatos),
        motor.Ahora - motor.Desde, motor.Ahora, navegador.Conectado,
        error != "" ? error : windows.Completo ? "" : "Eventos de Windows incompletos. Comprobación periódica activa.", eventos.Reverse().ToArray()));

    public T Datos<T>(Func<Archivo, T> accion, bool consolidar = false) => cola.Invoke(() =>
    {
        if (consolidar && !Guardar()) throw new IOException(error);
        return accion(db);
    });
    public void Modificar(Action<Archivo> accion) => Datos(d => { accion(d); return true; }, true);

    public void Configurar(Opciones o) => cola.Invoke(() =>
    {
        var p = opciones;
        o.Guardar(ajustes);
        opciones = o;
        if (p.Apps != o.Apps || p.Dominios != o.Dominios || p.Titulos != o.Titulos ||
            p.Titulo != o.Titulo || p.Url != o.Url || p.Video != o.Video) navegador.Actualizar();
        Muestrear("Preferencias", true);
        if (p.Titulos != o.Titulos || p.Dominios != o.Dominios || p.Apps != o.Apps || p.Titulo && !o.Titulo || p.Url && !o.Url)
        {
            if (!Guardar()) throw new IOException(error);
            db.Depurar(o);
        }
    });
    public void Reconectar() => cola.Invoke(() => navegador.Reiniciar());
    public void Dispose()
    {
        if (!cola.HasShutdownStarted) cola.Invoke(() =>
        {
            reloj.Stop();
            Muestrear("Salida", true);
            terminando = true;
            Guardar();
            cola.BeginInvokeShutdown(DispatcherPriority.Send);
        });
        hilo.Join(5000);
    }
}
