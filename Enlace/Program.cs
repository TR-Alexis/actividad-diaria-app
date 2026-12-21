using System.Diagnostics;
using System.IO.Pipes;
using Tiempo;

if (args.Length < 2 || args[1] != Protocolo.Id) return 1;
try
{
    using var tubo = new NamedPipeClientStream(".", Protocolo.Tubo(Process.GetCurrentProcess().SessionId),
        PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
    await tubo.ConnectAsync(2000);
    var entrada = Console.OpenStandardInput();
    var salida = Console.OpenStandardOutput();
    Permisos? permisos = null;
    var haciaFirefox = Task.Run(async () =>
    {
        while (true)
        {
            var p = await Protocolo.Leer<Permisos>(tubo);
            Volatile.Write(ref permisos, p);
            await Protocolo.Enviar(salida, p);
        }
    });
    var haciaWindows = Task.Run(async () =>
    {
        var orden = new Secuencia();
        while (true)
        {
            var m = await Protocolo.Leer<Mensaje>(entrada);
            if (Volatile.Read(ref permisos) is { } p && orden.Recibir(m, p))
                await Protocolo.Enviar(tubo, m);
        }
    });
    await await Task.WhenAny(haciaWindows, haciaFirefox);
    return 0;
}
catch (EndOfStreamException) { return 0; }
catch (Exception) { return 2; }
