using System.Diagnostics;
using System.IO.Pipes;
using Tiempo;
using Xunit;

public class Host
{
    [Fact]
    public async Task ProcesoNativoRecibePermisosYEntregaUnaSolaCopia()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("MITIEMPO_HOST") is not string exe) return;
        using var tiempo = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var ct = tiempo.Token;
        using var servidor = new NamedPipeServerStream(Protocolo.Tubo(Process.GetCurrentProcess().SessionId), PipeDirection.InOut,
            1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
        Process Iniciar(string id) => Process.Start(new ProcessStartInfo(exe)
        {
            ArgumentList = { "mx.mitiempo.json", id },
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        })!;
        using (var ajeno = Iniciar("otra@local.invalid"))
        {
            await ajeno.WaitForExitAsync(ct);
            Assert.Equal(1, ajeno.ExitCode);
        }
        using var host = Iniciar(Protocolo.Id);
        try
        {
            await servidor.WaitForConnectionAsync(ct);
            var p = new Permisos(1, false, false, false, false, ["privado.test"], []);
            await Protocolo.Enviar(servidor, p, ct);
            var recibido = await Protocolo.Leer<Permisos>(host.StandardOutput.BaseStream, ct);
            Assert.Equal(p.Version, recibido.Version);
            var mensaje = new Mensaje(1, 1, [new(2, "ejemplo.test", true)]);
            foreach (var m in new[] { mensaje, mensaje, mensaje with { Serie = 2 } }) await Protocolo.Enviar(host.StandardInput.BaseStream, m, ct);
            Assert.Equal(1, (await Protocolo.Leer<Mensaje>(servidor, ct)).Serie);
            Assert.Equal(2, (await Protocolo.Leer<Mensaje>(servidor, ct)).Serie);
            await Protocolo.Enviar(host.StandardInput.BaseStream, new Mensaje(1, 3, [new(2, "privado.test")]), ct);
            await host.WaitForExitAsync(ct);
            Assert.Equal(2, host.ExitCode);
        }
        finally { host.StandardInput.Close(); }
    }
}
