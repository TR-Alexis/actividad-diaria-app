using System.Runtime.InteropServices;
using System.Windows.Interop;
using Microsoft.Win32.SafeHandles;

namespace MiTiempo;

// Los hooks fuera de proceso se entregan al hilo que los registró mediante su cola de mensajes.
internal sealed class Windows : IDisposable
{
    delegate void Evento(nint hook, uint tipo, nint hwnd, int objeto, int hijo, uint hilo, uint hora);
    delegate bool Enumerar(nint h, nint p);
    [StructLayout(LayoutKind.Sequential)] struct Entrada { public uint Tam, Tick; }
    [DllImport("user32")] static extern nint SetWinEventHook(uint inicio, uint fin, nint mod, Evento fn, uint pid, uint tid, uint flags);
    [DllImport("user32")] static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32")] internal static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern bool EnumWindows(Enumerar fn, nint p);
    [DllImport("user32")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] static extern nint GetWindow(nint h, int cmd);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] static extern nint Estilo(nint h, int index);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint h, StringBuilder s, int max);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder s, int max);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint h, int attr, out int val, int size);
    [DllImport("kernel32")] static extern SafeProcessHandle OpenProcess(uint acceso, bool heredar, uint pid);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(SafeProcessHandle p, int flags, StringBuilder s, ref int n);
    [DllImport("kernel32")] internal static extern long GetTickCount64();
    [DllImport("user32")] static extern bool GetLastInputInfo(ref Entrada e);
    [DllImport("wtsapi32")] static extern bool WTSRegisterSessionNotification(nint h, int flags);
    [DllImport("wtsapi32")] static extern bool WTSUnRegisterSessionNotification(nint h);
    [DllImport("user32")] static extern nint OpenInputDesktop(uint flags, bool heredar, uint acceso);
    [DllImport("user32")] static extern bool CloseDesktop(nint escritorio);

    readonly Evento callback;
    readonly HwndSource mensajes;
    readonly nint foco, ventanas;
    readonly Action<string, bool> cambio;
    readonly HashSet<string> cortes = [];
    bool pendiente;
    public string Corte => cortes.FirstOrDefault() ?? "";
    public bool Completo { get; }
    public static long Inactividad(long mono)
    {
        var e = new Entrada { Tam = 8 };
        if (!GetLastInputInfo(ref e)) return -1;
        // Una entrada puede ocurrir entre GetTickCount64 y GetLastInputInfo.
        uint transcurrido = unchecked((uint)mono - e.Tick);
        return transcurrido > uint.MaxValue - 1000 ? 0 : transcurrido;
    }
    public static bool Disponible()
    {
        var d = OpenInputDesktop(0, false, 1);
        if (d == 0) return false;
        CloseDesktop(d);
        return true;
    }
    public Windows(Action<string, bool> accion)
    {
        cambio = accion;
        mensajes = new HwndSource(new HwndSourceParameters("Mi Tiempo · sesión") { Width = 0, Height = 0, WindowStyle = 0 });
        mensajes.AddHook(Mensaje);
        callback = Notificar;
        foco = SetWinEventHook(3, 3, 0, callback, 0, 0, 0);
        ventanas = SetWinEventHook(0x8001, 0x8003, 0, callback, 0, 0, 0);
        Completo = WTSRegisterSessionNotification(mensajes.Handle, 0) && foco != 0 && ventanas != 0;
    }
    void Notificar(nint hook, uint tipo, nint h, int objeto, int hijo, uint tid, uint tiempo)
    {
        if (tipo == 3) { cambio("Foco de Windows", true); return; }
        if (objeto != 0 || hijo != 0 || pendiente || ((long)Estilo(h, -16) & 0x40000000) != 0) return;
        pendiente = true;
        mensajes.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            pendiente = false;
            cambio("Ventanas", true);
        }));
    }
    nint Mensaje(nint h, int msg, nint w, nint l, ref bool handled)
    {
        if (msg == 0x2b1)
        {
            switch ((int)w)
            {
                case 2: case 4: case 6: cortes.Add("Sesión desconectada"); break;
                case 1: case 3: case 5: cortes.Remove("Sesión desconectada"); break;
                case 7: cortes.Add("Bloqueo"); break;
                case 8: cortes.Remove("Bloqueo"); break;
                default: return 0;
            }
            cambio("Sesión de Windows", true);
        }
        if (msg == 0x218)
        {
            if (w == 4) cortes.Add("Suspensión");
            else if (w == 7 || w == 18) cortes.Remove("Suspensión");
            else return 0;
            cambio("Energía", true);
        }
        if (msg == 0x1e) { TimeZoneInfo.ClearCachedData(); cambio("Reloj", true); }
        return 0;
    }
    static bool Principal(nint h)
    {
        if (!IsWindowVisible(h)) return false;
        long estilo = Estilo(h, -20);
        if ((estilo & 0x80) != 0 || (GetWindow(h, 4) != 0 && (estilo & 0x40000) == 0)) return false;
        var clase = new StringBuilder(128);
        GetClassName(h, clase, 128);
        if (clase.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW" or "Windows.UI.Core.CoreWindow" or "tooltips_class32") return false;
        return DwmGetWindowAttribute(h, 14, out int oculto, 4) != 0 || (oculto & 1) == 0;
    }
    static string Identidad(nint h)
    {
        if (h == 0 || GetWindowThreadProcessId(h, out uint pid) == 0) return Estado.Desconocida;
        using var proceso = OpenProcess(0x1000, false, pid);
        int n = 2048;
        var ruta = new StringBuilder(n);
        if (proceso.IsInvalid || !QueryFullProcessImageName(proceso, 0, ruta, ref n)) return Estado.Desconocida;
        var nombre = Opciones.Nombre(Path.GetFileName(ruta.ToString()));
        return nombre switch { "calculatorapp" or "calc" => "calculadora", "wowclassic" or "wowclassict" => "wow", _ => nombre };
    }
    public static void ComprobarVentanaPropia(nint h)
    {
        if (Identidad(h) != "mitiempo") throw new InvalidOperationException("No se identificó el ejecutable de prueba.");
        // ShowInTaskbar=false hace que WPF cree una ventana propietaria oculta.
        if (GetWindow(h, 4) != 0 && (Estilo(h, -20) & 0x40000) == 0 && Principal(h))
            throw new InvalidOperationException("Se incluyó una ventana auxiliar.");
        int propias = 0;
        EnumWindows((v, _) => { if (v == h) propias++; return true; }, 0);
        if (propias != 1) throw new InvalidOperationException("La ventana de prueba no apareció en EnumWindows.");
    }
    public static Estado Capturar(nint h, Opciones o, Pestana[] tabs)
    {
        var apps = new HashSet<string>();
        EnumWindows((v, _) => { if (Principal(v)) apps.Add(Identidad(v)); return true; }, 0);
        string app = Identidad(h);
        if (Opciones.Incluye(o.Apps, app)) return Estado.Corte("Excluido");
        string titulo = "";
        if (app is not ("firefox" or "mitiempo" or Estado.Desconocida) && (o.Titulo || o.Titulos.Length > 0))
        {
            var s = new StringBuilder(513);
            GetWindowText(h, s, s.Capacity);
            titulo = s.ToString();
            if (o.Ocultar(titulo)) return Estado.Corte("Excluido");
        }
        bool excepcion = Opciones.Incluye(o.Juegos, app) ||
            (app == "firefox" && o.Video && tabs.Any(t => t.Visible && t.Video));
        return o.Filtrar(Estado.Foco(app, apps, o.Titulo ? titulo : "", apps.Contains("firefox") || app == "firefox" ? tabs : [], excepcion));
    }
    public void Dispose()
    {
        if (foco != 0) UnhookWinEvent(foco);
        if (ventanas != 0) UnhookWinEvent(ventanas);
        WTSUnRegisterSessionNotification(mensajes.Handle);
        mensajes.Dispose();
        GC.KeepAlive(callback);
    }
}
