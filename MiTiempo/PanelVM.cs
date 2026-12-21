using System.ComponentModel;
using System.Globalization;
using static Tiempo.Periodos;

namespace MiTiempo;

public record Fila(string Nombre, string Abierta, string Frente, string Activa, string Inactiva, string Fondo, string Porcentaje);
public record Linea(string Inicio, string Fin, string Duración, string Aplicación, string Estado, string Detalle);
public record Comparacion(string Periodo, string Actual, string Anterior, string Diferencia);
public record Limite(string Categoría, string Tipo, string Periodo, int Minutos, string Acumulado);

public sealed class PanelVM : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public readonly Registro Registro;
    public Opciones O { get; private set; }
    public Lectura Lectura { get; private set; }
    public long A { get; private set; } = Utc(DateTime.Today);
    public long B { get; private set; } = Utc(DateTime.Today.AddDays(1));
    public List<Tramo> Tramos { get; private set; } = [];
    public Resumen Informe { get; private set; } = new([]);
    public string Rango { get; private set; } = "Hoy";
    public bool Hoy => Rango == "Hoy";
    bool enCurso;
    public string EnCurso => Lectura.Estado.Hueco != "" ? Lectura.Estado.Hueco :
        Lectura.Estado.Ausente ? "Ausencia" : Nombre(Lectura.Estado.Frente);
    public string Duracion => Durar(Lectura.Duracion);
    public string Acumulado => Durar(dia + Extra(false));
    public string SinObservar => Durar(Math.Max(0, Math.Min(B, Lectura.Ahora) - A - Informe.Activo - Informe.Ausencia - (Hoy ? Extra(false) + Extra(true) : 0)));
    public List<Tramo> Huecos()
    {
        long cursor = A;
        var lista = new List<Tramo>();
        foreach (var t in Tramos)
        {
            if (t.Inicio > cursor) lista.Add(new(cursor, t.Inicio, Estado.Corte(Estado.SinDatos), TimeZoneInfo.Local.Id));
            if (t.Estado.Hueco != "") lista.Add(t);
            cursor = t.Fin;
        }
        long fin = Math.Min(B, baseDia);
        if (cursor < fin) lista.Add(new(cursor, fin, Estado.Corte(Estado.SinDatos), TimeZoneInfo.Local.Id));
        return lista;
    }
    public string Total => Durar(Informe.Activo + (Hoy ? Extra(false) : 0));
    public string Ausente => Durar(Informe.Ausencia + (Hoy ? Extra(true) : 0));
    public string BotonPausa => O.Pausa ? "Reanudar" : "Pausar";
    public string EstadoConexion => Lectura.Firefox ? "Firefox conectado" : "Firefox sin conexión";
    public string EstadoActual => Lectura.Error != "" ? Lectura.Error : O.Pausa ? "Registro pausado" : Lectura.Estado.Hueco != "" ? Lectura.Estado.Hueco : "Registro en curso";
    public string? Aviso { get; private set; }
    long dia, baseDia;
    int actualizaciones;

    public PanelVM(Registro registro, Opciones ajustes)
    {
        Registro = registro;
        O = ajustes;
        Lectura = registro.Leer();
        Cargar();
    }
    public static string Nombre(string x) => x switch
    {
        "code" => "VS Code",
        "wow" => "WoW",
        "firefox" => "Firefox",
        "cursor" => "Cursor",
        "calculadora" => "Calculadora",
        "notepad" => "Bloc de notas",
        "mitiempo" => "Mi Tiempo",
        _ => x
    };
    public static string Durar(long ms) => $"{ms / 3600000:00}:{ms / 60000 % 60:00}:{ms / 1000 % 60:00}";
    public static string Porcentaje(long ms, long total) => total == 0 ? "—" : ((double)ms / total).ToString("P1");
    public static string Hora(long ms) => Local(ms).ToString("dd MMM HH:mm:ss");
    long Extra(bool ausencia) => Lectura.Estado.Hueco == "" && Lectura.Estado.Ausente == ausencia ?
        Math.Clamp(Lectura.Ahora - baseDia, 0, Math.Max(Lectura.Duracion, 0)) : 0;
    public void Configurar(Opciones o)
    {
        Registro.Configurar(o);
        O = o;
        Cargar();
    }
    public void Filtro(long a, long b, string rango, bool abierta = false)
    {
        if (b <= a) throw new ArgumentException("Revisa el inicio y el fin.");
        A = a; B = b; Rango = rango; enCurso = abierta;
        Cargar();
    }
    public void Cargar()
    {
        if (Hoy) { A = Utc(DateTime.Today); B = Utc(DateTime.Today.AddDays(1)); }
        else if (enCurso) B = Registro.Utc;
        Lectura = Registro.Leer();
        Tramos = Registro.Datos(d => d.Leer(A, B), true);
        Informe = new(Tramos);
        ActualizarDia();
        PropertyChanged?.Invoke(this, new(null));
    }
    void ActualizarDia()
    {
        var hoy = Utc(DateTime.Today);
        (dia, baseDia) = Registro.Datos(d => (Hoy ? Informe.Activo : d.Activo(hoy, Utc(DateTime.Today.AddDays(1))), d.Ultimo));
    }
    public bool Tick(bool visible)
    {
        var previa = Lectura;
        Lectura = Registro.Leer();
        if (!visible) return false;
        bool cambio = previa.Estado != Lectura.Estado || ++actualizaciones % 15 == 0;
        if (cambio)
        {
            if (Hoy || enCurso)
            {
                if (enCurso) B = Registro.Utc;
                else if (A != Utc(DateTime.Today)) { A = Utc(DateTime.Today); B = Utc(DateTime.Today.AddDays(1)); }
                Tramos = Registro.Datos(d => d.Leer(A, B));
                Informe = new(Tramos);
            }
            ActualizarDia();
        }
        PropertyChanged?.Invoke(this, new(null));
        return cambio;
    }
    public Dictionary<string, long> Categorias() => Tramos.Where(t => t.Estado.Activa)
        .GroupBy(t => O.Categoria(t.Estado)).ToDictionary(g => g.Key, g => g.Sum(t => t.Ms));
    public Fila Fila(string x, Metrica m) => new(Nombre(x), Durar(m.Abierta), Durar(m.Frente), Durar(m.Activa), Durar(m.Inactiva), Durar(m.Segundo), Porcentaje(m.Activa, Informe.Activo));
    public static Linea Representar(Tramo t) => new(Hora(t.Inicio), Hora(t.Fin), Durar(t.Ms), Nombre(t.Estado.Frente),
        t.Estado.Hueco != "" ? t.Estado.Hueco : t.Estado.Ausente ? "Ausencia" : t.Estado.Manual ? "Corregido" : "Activo",
        t.Estado.Seleccionada() is { } p ? Resumen.Nombre(p) : t.Estado.Frente == "firefox" ? Resumen.SinDetalle : t.Estado.Titulo);

    public (Comparacion fila, double activo, double previo)[] Comparar() => Registro.Datos(d => new[] { "Día", "Semana", "Mes", "Año" }.Select(p =>
    {
        var inicio = Inicio(Local(A), p);
        var ahora = d.Activo(Utc(inicio), Utc(Sumar(inicio, p, 1)));
        var antes = d.Activo(Utc(Sumar(inicio, p, -1)), Utc(inicio));
        return (new Comparacion(p, Durar(ahora), Durar(antes), (ahora >= antes ? "+" : "−") + Durar(Math.Abs(ahora - antes))), ahora / 3600000d, antes / 3600000d);
    }).ToArray());

    public List<Limite> Avance(bool avisar)
    {
        Aviso = null;
        var resultado = new List<Limite>();
        Registro.Datos(d =>
        {
            foreach (var meta in O.Metas)
            {
                var a = Utc(Inicio(DateTime.Today, meta.Periodo));
                string clave = $"aviso/{a}/{meta}";
                if (avisar && d.Valor(clave) != null) continue;
                long ms = d.Leer(a, Lectura.Ahora).Where(t => t.Estado.Activa && O.Categoria(t.Estado) == meta.Categoria).Sum(t => t.Ms);
                var tipo = meta.Maximo ? "Límite" : "Meta";
                resultado.Add(new(meta.Categoria, tipo, meta.Periodo, meta.Minutos, Durar(ms)));
                if (!avisar || ms < meta.Minutos * 60000L) continue;
                Aviso = $"{tipo} de {meta.Minutos} min en {meta.Categoria} alcanzado.";
                d.Poner(clave, "1");
                break;
            }
            return true;
        });
        return resultado;
    }
}
