namespace Tiempo;

public readonly record struct Metrica(long Abierta, long Frente, long Activa)
{
    public long Segundo => Abierta - Frente;
    public long Inactiva => Frente - Activa;
}

public sealed class Resumen
{
    public Dictionary<string, Metrica> Aplicaciones { get; } = new();
    public Dictionary<string, Metrica> Dominios { get; } = new();
    public Dictionary<string, Metrica> Pestanas { get; } = new();
    public Dictionary<string, long> Huecos { get; } = new();
    public long Activo { get; }
    public long Ausencia { get; }
    public int Cambios { get; }
    public static string Nombre(Pestana p) => $"{p.Dominio} · #{p.Id} {p.Titulo} {p.Url}".Trim();
    public const string SinDetalle = "Firefox sin detalle";

    public Resumen(IEnumerable<Tramo> tramos)
    {
        string anterior = "";
        foreach (var t in tramos)
        {
            var e = t.Estado;
            if (e.Hueco != "") { Huecos[e.Hueco] = Huecos.GetValueOrDefault(e.Hueco) + t.Ms; anterior = ""; continue; }
            if (anterior != "" && anterior != e.Frente) Cambios++;
            anterior = e.Frente;
            if (e.Ausente) Ausencia += t.Ms; else Activo += t.Ms;
            void Sumar(Dictionary<string, Metrica> grupo, string clave, bool frente)
            {
                var m = grupo.GetValueOrDefault(clave);
                grupo[clave] = new(m.Abierta + t.Ms, m.Frente + (frente ? t.Ms : 0), m.Activa + (frente && e.Activa ? t.Ms : 0));
            }
            var abiertas = e.Apps();
            foreach (var app in abiertas) Sumar(Aplicaciones, app, app == e.Frente);
            if (!abiertas.Contains("firefox")) continue;
            var tabs = e.Tabs();
            var elegida = e.Frente == "firefox" ? tabs.FirstOrDefault(p => p.Visible) : null;
            foreach (var dominio in tabs.Select(p => p.Dominio).Distinct()) Sumar(Dominios, dominio, elegida?.Dominio == dominio);
            foreach (var tab in tabs) Sumar(Pestanas, Nombre(tab), tab == elegida);
            if (e.Frente == "firefox" && elegida == null)
            {
                Sumar(Dominios, SinDetalle, true);
                Sumar(Pestanas, SinDetalle, true);
            }
        }
    }
}
