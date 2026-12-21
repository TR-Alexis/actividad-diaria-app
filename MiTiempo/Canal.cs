using System.Diagnostics;
using System.IO.Pipes;
using System.Threading.Channels;

namespace MiTiempo;

sealed class Canal : IDisposable
{
    readonly CancellationTokenSource fin = new();
    readonly Dispatcher cola;
    readonly Func<Opciones> ajustes;
    readonly Func<bool> parado;
    readonly Action cambio;
    NamedPipeServerStream? tubo;
    Channel<Permisos>? salidas;
    Permisos permisos = new(0, true, false, false, false, [], []);
    Secuencia serie = new();
    public Pestana[] Tabs => serie.Tabs;
    public bool Conectado => tubo != null;

    public Canal(Dispatcher dispatcher, Func<Opciones> o, Func<bool> pausa, Action alerta)
    {
        cola = dispatcher; ajustes = o; parado = pausa; cambio = alerta;
        _ = Task.Run(Atender);
    }
    public void Actualizar(bool limpiar = true)
    {
        if (limpiar) serie.Limpiar();
        else if (serie.Tabs.Any(t => t.Visible))
        {
            var fondo = serie.Tabs.Select(t => t with { Visible = false, Video = false }).ToArray();
            serie.Fondo(fondo);
        }
        var o = ajustes();
        permisos = new(permisos.Version + 1, parado() || o.Pausa || Opciones.Incluye(o.Apps, "firefox"),
            o.Titulo, o.Url, o.Video, Opciones.Lista(o.Dominios), Opciones.Lista(o.Titulos));
        salidas?.Writer.TryWrite(permisos);
    }
    async Task Atender()
    {
        while (!fin.IsCancellationRequested)
        {
            using var c = CancellationTokenSource.CreateLinkedTokenSource(fin.Token);
            try
            {
                using var s = new NamedPipeServerStream(Protocolo.Tubo(Process.GetCurrentProcess().SessionId),
                    PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await s.WaitForConnectionAsync(c.Token);
                var salida = Channel.CreateBounded<Permisos>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
                await cola.InvokeAsync(() => { tubo = s; salidas = salida; serie = new(); Actualizar(); cambio(); });
                async Task Enviar()
                {
                    await foreach (var p in salida.Reader.ReadAllAsync(c.Token)) await Protocolo.Enviar(s, p, c.Token);
                }
                async Task Recibir()
                {
                    while (!c.IsCancellationRequested)
                    {
                        var m = await Protocolo.Leer<Mensaje>(s, c.Token);
                        await cola.InvokeAsync(() => { if (tubo == s && serie.Recibir(m, permisos)) cambio(); });
                    }
                }
                await await Task.WhenAny(Enviar(), Recibir());
            }
            catch (Exception) when (!fin.IsCancellationRequested) { await Task.Delay(250); }
            finally
            {
                c.Cancel();
                if (!fin.IsCancellationRequested) await cola.InvokeAsync(() =>
                {
                    tubo = null; salidas = null; serie.Limpiar(); cambio();
                });
            }
        }
    }
    public void Reiniciar() { tubo?.Dispose(); serie.Limpiar(); cambio(); }
    public void Dispose() { fin.Cancel(); tubo?.Dispose(); }
}
