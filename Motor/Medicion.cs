using System.Text.Json;

namespace Tiempo;

public sealed record Pestana(int Id, string Dominio, bool Visible = false, bool Video = false,
    bool Audio = false, string Titulo = "", string Url = "");

public sealed record Estado(string Frente, string Abiertas, string Hueco = "", bool Ausente = false,
    string Titulo = "", string Web = "", bool Excepcion = false, bool Manual = false)
{
    public const string Desconocida = "Sin identificar", SinDatos = "Sin datos", Pausa = "Pausa";
    public static Estado Corte(string causa) => new("", "", causa);
    public static Estado Foco(string nombre, IEnumerable<string>? abiertas = null, string titulo = "",
        Pestana[]? tabs = null, bool excepcion = false) =>
        new(nombre, string.Join('|', (abiertas ?? []).Append(nombre).Distinct().Order(StringComparer.Ordinal)),
            Titulo: titulo, Web: tabs is { Length: > 0 } ? JsonSerializer.Serialize(tabs) : "", Excepcion: excepcion);
    public bool Activa => Hueco == "" && !Ausente;
    public string[] Apps() => Abiertas.Split('|', StringSplitOptions.RemoveEmptyEntries);
    public Pestana[] Tabs() => Web == "" ? [] : JsonSerializer.Deserialize<Pestana[]>(Web)!;
    public Pestana? Seleccionada() => Frente == "firefox" ? Tabs().FirstOrDefault(t => t.Visible) : null;
}

public sealed record Tramo(long Inicio, long Fin, Estado Estado, string Zona)
{
    public long Ms => Fin - Inicio;
    public Tramo Recortar(long a, long b) => this with { Inicio = Math.Max(a, Inicio), Fin = Math.Min(b, Fin) };
    public IEnumerable<Tramo> Editar(long a, long b, Func<Estado, Estado?> editar)
    {
        if (b <= Inicio || a >= Fin) { yield return this; yield break; }
        if (Inicio < a) yield return this with { Fin = a };
        if (editar(Estado) is Estado e) yield return Recortar(a, b) with { Estado = e };
        if (Fin > b) yield return this with { Inicio = b };
    }
}

// Un cambio sin tramo reclasifica el intervalo ya emitido, incluso tras un checkpoint.
public sealed record Cambio(long Desde, long Hasta, Tramo? Nuevo = null)
{
    public void Aplicar(List<Tramo> lista)
    {
        if (Nuevo != null) { Agregar(lista, Nuevo); return; }
        var originales = lista.ToArray();
        lista.Clear();
        foreach (var t in originales)
            foreach (var s in t.Editar(Desde, Hasta, e => e.Activa && !e.Excepcion && !e.Manual ? e with { Ausente = true } : e))
                Agregar(lista, s);
    }

    public static void Agregar(List<Tramo> lista, Tramo t)
    {
        if (t.Ms <= 0) return;
        if (lista.Count > 0 && lista[^1].Fin == t.Inicio && lista[^1].Estado == t.Estado && lista[^1].Zona == t.Zona)
            lista[^1] = lista[^1] with { Fin = t.Fin };
        else lista.Add(t);
    }
}

public readonly record struct Marca(long Utc, long Mono, string Zona = "UTC");

public sealed class MotorTiempo(int umbralSegundos = 180)
{
    readonly List<Cambio> cola = [];
    Marca? anterior;
    long inicioBloque, ultimaEntrada;
    public long Ahora { get; private set; }
    public long Desde { get; private set; }
    public long Umbral { get; set; } = umbralSegundos * 1000L;
    public Estado? Actual { get; private set; }
    public bool Salto { get; private set; }
    public bool Pendiente => cola.Count > 0;

    public void Confirmar(Action<IReadOnlyList<Cambio>> guardar)
    {
        if (!Pendiente) return;
        guardar(cola);
        cola.Clear();
    }

    public void Observar(Marca m, Estado siguiente, long sinEntradaMs)
    {
        var previo = Actual;
        Salto = false;
        long nuevoInicio = m.Utc;
        var entrada = m.Mono - Math.Max(0, sinEntradaMs);
        if (anterior is Marca ant && previo != null)
        {
            if (m.Mono < ant.Mono) return;
            var fin = Ahora + (m.Mono - ant.Mono);
            Salto = Math.Abs(m.Utc - fin) > 2000 && Math.Abs(m.Utc - ant.Utc - (m.Mono - ant.Mono)) > 2000;
            // Si hubo una entrada tras cruzar el umbral entre dos muestras, conserva la ausencia.
            var retorno = entrada > ultimaEntrada;
            var limite = retorno ? entrada : m.Mono;
            var vuelve = retorno ? Math.Clamp(fin - (m.Mono - entrada), Ahora, fin) : fin;
            Emitir(Ahora, vuelve, previo, ant.Zona);
            if (previo.Activa && !previo.Excepcion && limite - ultimaEntrada >= Umbral)
            {
                long desde = Math.Max(inicioBloque, fin - (m.Mono - ultimaEntrada));
                if (desde < vuelve) cola.Add(new(desde, vuelve));
                previo = previo with { Ausente = true };
                Desde = desde;
            }
            if (retorno && previo.Ausente) { previo = previo with { Ausente = false }; Desde = vuelve; }
            Emitir(vuelve, fin, previo, ant.Zona);
            if (Salto && m.Utc > fin) Emitir(fin, m.Utc, Estado.Corte(Estado.SinDatos), m.Zona);
            // Un retroceso conserva el eje lógico monótono para no sobrescribir minutos ya medidos.
            nuevoInicio = Salto ? Math.Max(fin, m.Utc) : fin;
            if (retorno) ultimaEntrada = entrada;
        }
        bool corte = previo == null || previo.Hueco != "" || siguiente.Hueco != "" ||
            previo.Excepcion != siguiente.Excepcion || Salto;
        if (corte) { inicioBloque = nuevoInicio; ultimaEntrada = entrada; }
        if (siguiente.Hueco == "" && !siguiente.Excepcion && m.Mono - ultimaEntrada >= Umbral)
            siguiente = siguiente with { Ausente = true };
        if (previo == null || previo.Frente != siguiente.Frente || previo.Hueco != siguiente.Hueco ||
            previo.Ausente != siguiente.Ausente || Salto) Desde = nuevoInicio;
        Actual = siguiente;
        anterior = m;
        Ahora = nuevoInicio;
    }

    void Emitir(long a, long b, Estado e, string zona)
    {
        if (b <= a) return;
        var t = new Tramo(a, b, e, zona);
        if (cola.Count > 0 && cola[^1].Nuevo is Tramo p && p.Fin == a && p.Estado == e && p.Zona == zona)
            cola[^1] = new(p.Inicio, b, p with { Fin = b });
        else cola.Add(new(a, b, t));
    }
}
