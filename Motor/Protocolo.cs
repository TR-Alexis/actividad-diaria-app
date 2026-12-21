using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tiempo;

public sealed record Permisos(long Version, bool Pausa, bool Titulo, bool Url, bool Video, string[] Dominios, string[] Titulos);
public sealed record Mensaje(long Version, long Serie, Pestana[] Tabs);
public sealed class Secuencia
{
    long ultima;
    public Pestana[] Tabs { get; private set; } = [];
    public bool Recibir(Mensaje m, Permisos p)
    {
        if (m.Version != p.Version || m.Serie <= ultima || p.Pausa) return false;
        Protocolo.Validar(m, p);
        ultima = m.Serie;
        Tabs = m.Tabs;
        return true;
    }
    public void Limpiar() => Tabs = [];
    public void Fondo(Pestana[] fondo) => Tabs = fondo;
}

public static class Protocolo
{
    public const string Id = "mi-tiempo@local.invalid";
    public static string Tubo(int sesion) => "MiTiempo.Firefox." + sesion;
    static readonly JsonSerializerOptions formato = new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 6 };
    public static void Validar(Mensaje m, Permisos p)
    {
        if (m.Serie < 1 || m.Version != p.Version || p.Pausa || m.Tabs == null || m.Tabs.Length > 2000) throw new InvalidDataException();
        var ids = new HashSet<int>();
        int visibles = 0;
        foreach (var t in m.Tabs)
        {
            if (t == null || t.Id < 0 || !ids.Add(t.Id) || t.Visible && ++visibles > 1 || t.Video && (!p.Video || !t.Visible) ||
                string.IsNullOrWhiteSpace(t.Dominio) || t.Dominio.Length > 253 || Uri.CheckHostName(t.Dominio) == UriHostNameType.Unknown ||
                p.Dominios.Any(x => Opciones.EsDominio(t.Dominio, x)) || t.Titulo == null || t.Url == null ||
                t.Titulo.Length > 300 || t.Url.Length > 2048 || !p.Titulo && t.Titulo != "" || !p.Url && t.Url != "" ||
                t.Titulo.Any(char.IsControl) || t.Url.Any(char.IsControl) ||
                p.Titulos.Any(x => t.Titulo.Contains(x, StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException();
            if (t.Url != "" && (!Uri.TryCreate(t.Url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") ||
                u.Host != t.Dominio || u.UserInfo != "" || u.Query != "" || u.Fragment != "" || t.Url.IndexOfAny(['?', '#']) >= 0))
                throw new InvalidDataException();
        }
    }
    public static async Task<T> Leer<T>(Stream s, CancellationToken ct = default)
    {
        byte[] n = new byte[4];
        await s.ReadExactlyAsync(n, ct);
        int l = BinaryPrimitives.ReadInt32LittleEndian(n);
        if (l is < 2 or > 950000) throw new InvalidDataException();
        byte[] b = new byte[l];
        await s.ReadExactlyAsync(b, ct);
        return JsonSerializer.Deserialize<T>(b, formato) ?? throw new InvalidDataException();
    }
    public static async Task Enviar<T>(Stream s, T valor, CancellationToken ct = default)
    {
        var datos = JsonSerializer.SerializeToUtf8Bytes(valor, formato);
        if (datos.Length > 950000) throw new InvalidDataException();
        byte[] n = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(n, datos.Length);
        await s.WriteAsync(n, ct);
        await s.WriteAsync(datos, ct);
        await s.FlushAsync(ct);
    }
}
