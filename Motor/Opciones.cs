using System.Text.Json;

namespace Tiempo;

public sealed record Regla(string Tipo, string Patron, string Categoria);
public sealed record Meta(string Categoria, int Minutos, bool Maximo, string Periodo);
public sealed record Opciones
{
    public int Umbral { get; init; } = 180;
    public int Retencion { get; init; }
    public bool Pausa { get; init; }
    public bool Oscuro { get; init; }
    public bool Titulo { get; init; }
    public bool Url { get; init; }
    public bool Video { get; init; }
    public bool Widget { get; init; }
    public bool Encima { get; init; } = true;
    public double? X { get; init; }
    public double? Y { get; init; }
    public string Apps { get; init; } = "";
    public string Dominios { get; init; } = "";
    public string Titulos { get; init; } = "";
    public string Juegos { get; init; } = "";
    public string Productivas { get; init; } = "Desarrollo, Estudio";
    public string Proyectos { get; init; } = "";
    public Regla[] Reglas { get; init; } = [
        new("Ejecutable","code","Desarrollo"),new("Ejecutable","cursor","Desarrollo"),
        new("Dominio","github.com","Desarrollo"),new("Dominio","youtube.com","Entretenimiento"),
        new("Ejecutable","wow","Videojuegos"),new("Ejecutable","discord","Comunicación")
    ];
    public Meta[] Metas { get; init; } = [];
    public static readonly string[] Categorias = ["Desarrollo", "Estudio", "Videojuegos", "Entretenimiento", "Comunicación", "Sin clasificar"];
    public static string[] Lista(string s) => s.Split([',', ';', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    public static string Nombre(string s) => s.Trim().ToLowerInvariant() is var x && x.EndsWith(".exe", StringComparison.Ordinal) ? x[..^4] : x;
    public static bool Incluye(string lista, string app) => Lista(lista).Any(x => Nombre(x) == Nombre(app));
    public static bool EsDominio(string host, string patron) => host.Equals(patron, StringComparison.OrdinalIgnoreCase)
        || host.EndsWith("." + patron, StringComparison.OrdinalIgnoreCase);
    public bool Bloquear(string host) => Lista(Dominios).Any(p => EsDominio(host, p));
    public bool Ocultar(string titulo) => Lista(Titulos).Any(t => titulo.Contains(t, StringComparison.OrdinalIgnoreCase));
    public string Categoria(Estado e)
    {
        var p = e.Seleccionada();
        foreach (var r in Reglas)
            if (r.Tipo switch
            {
                "Ejecutable" => Nombre(r.Patron) == e.Frente,
                "Dominio" => p != null && EsDominio(p.Dominio, r.Patron),
                "Título" => Titulo && (p?.Titulo ?? e.Titulo).Contains(r.Patron, StringComparison.OrdinalIgnoreCase),
                _ => false
            }) return r.Categoria;
        return "Sin clasificar";
    }
    public string Proyecto(Estado e) => Titulo ? Lista(Proyectos).FirstOrDefault(x => e.Titulo.Contains(x, StringComparison.OrdinalIgnoreCase)) ?? "Proyecto desconocido" : "Proyecto desconocido";
    public Estado Filtrar(Estado e)
    {
        if (e.Hueco != "") return e;
        if (Incluye(Apps, e.Frente) || Ocultar(e.Titulo)) return Estado.Corte("Excluido");
        var apps = e.Apps().Where(a => !Incluye(Apps, a));
        var tabs = Incluye(Apps, "firefox") ? [] : e.Tabs().Where(p => !Bloquear(p.Dominio) && !Ocultar(p.Titulo))
            .Select(p => p with { Titulo = Titulo ? p.Titulo : "", Url = Url ? p.Url : "" }).ToArray();
        return Estado.Foco(e.Frente, apps, Titulo ? e.Titulo : "", tabs, e.Excepcion) with { Ausente = e.Ausente, Manual = e.Manual };
    }
    public void Guardar(string archivo)
    {
        File.WriteAllText(archivo + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(archivo + ".tmp", archivo, true);
    }
    public static Opciones Leer(string archivo) => JsonSerializer.Deserialize<Opciones>(File.ReadAllText(archivo)) ?? throw new InvalidDataException();
}
