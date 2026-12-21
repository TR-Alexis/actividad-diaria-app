using Microsoft.Win32;
using static MiTiempo.UI;
using System.Windows.Controls;

namespace MiTiempo;

public partial class Principal
{
    const string Clave = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal static Opciones? Preferencias(Window? padre, Opciones o, bool inicial)
    {
        var apps = Campo(o.Apps); var sitios = Campo(o.Dominios); var titulos = Campo(o.Titulos);
        var titulo = Casilla("Guardar títulos de ventanas y pestañas permitidas", o.Titulo);
        var url = Casilla("Guardar URL sin credenciales, parámetros ni fragmentos", o.Url);
        var video = Casilla("Contar video confirmado en la pestaña visible de Firefox", o.Video);
        var umbral = Campo(o.Umbral.ToString(), 130);
        var juegos = Campo(o.Juegos); var proyectos = Campo(o.Proyectos);
        var oscuro = Casilla("Modo oscuro", o.Oscuro);
        var encima = Casilla("Mantener el widget encima", o.Encima);
        bool arranca = false;
        if (!inicial) { using var k = Registry.CurrentUser.OpenSubKey(Clave); arranca = k?.GetValue("MiTiempo") != null; }
        var inicio = Casilla("Iniciar con Windows", arranca);
        var panel = Pila(Texto("Mi Tiempo estima el uso a partir de las ventanas abiertas, el foco y los segundos desde la última interacción. Guarda intervalos en esta PC y, con la extensión, dominios. No registra teclas, contenido ni capturas.", 15),
            Texto("Al leer, ver videos o usar un control puedes necesitar otro umbral. Al alcanzar el límite se corrige desde la última entrada.", 14, "Secundario"),
            Etiqueta("Umbral de ausencia en segundos", umbral), Texto("Excluir antes de registrar", 17, "Acento", true),
            Texto("Separa los valores con comas. Los títulos se pueden descartar sin guardarlos.", 13, "Secundario"),
            Etiqueta("Ejecutables", apps), Etiqueta("Dominios y subdominios", sitios), Etiqueta("Fragmentos de título", titulos), titulo, url, video,
            Etiqueta("Juegos que cuentan mientras tengan el foco", juegos), Etiqueta("Proyectos en títulos de VS Code y Cursor, en orden", proyectos), oscuro, encima, inicio);
        if (inicial) inicio.Visibility = Visibility.Collapsed;
        if (!inicial) panel.Children.Add(Texto("Al ampliar exclusiones o desactivar detalles se depura el historial local. Las copias y exportaciones anteriores se conservan.", 13, "Secundario"));
        Opciones? resultado = null;
        Dialogo(padre, inicial ? "Antes de comenzar" : "Preferencias de registro", panel, inicial ? "Comenzar registro" : "Guardar", () =>
        {
            resultado = o with
            {
                Umbral = Entero(umbral, 5, 86400),
                Apps = apps.Text,
                Dominios = sitios.Text,
                Titulos = titulos.Text,
                Titulo = titulo.IsChecked == true,
                Url = url.IsChecked == true,
                Video = video.IsChecked == true,
                Juegos = juegos.Text,
                Proyectos = proyectos.Text,
                Oscuro = oscuro.IsChecked == true,
                Encima = encima.IsChecked == true
            };
            if (!inicial && inicio.IsChecked != arranca)
            {
                using var clave = Registry.CurrentUser.CreateSubKey(Clave);
                if (inicio.IsChecked == true) clave.SetValue("MiTiempo", "\"" + Environment.ProcessPath + "\" --bandeja");
                else clave.DeleteValue("MiTiempo", false);
            }
        }, 610);
        return resultado;
    }
    void Ajustes()
    {
        Agregar(Panel(Pila(Texto("Medición y privacidad", 18, "Tinta", true),
            Texto($"Ausencia tras {vm.O.Umbral} segundos sin interacción. La clasificación es provisional durante ese intervalo."),
            Texto($"Títulos {(vm.O.Titulo ? "autorizados" : "desactivados")}   ·   URL {(vm.O.Url ? "autorizada" : "desactivada")}"),
            FilaDe(Boton("Editar preferencias", () =>
            {
                if (Preferencias(this, vm.O, false) is { } o) { Aplicar(o); programa.ActualizarWidget(); }
            }, true), Boton("Datos y respaldos", () => Ir(7))))));
        Seccion("Control del registro");
        Nota("Ctrl + P pausa o reanuda. Durante una pausa no se recaban detalles. Cerrar la ventana mantiene la aplicación en la bandeja. Salir detiene el registro y libera los recursos.");
        Agregar(FilaDe(Boton(vm.BotonPausa, programa.Pausa), Boton("Deshacer corrección", Deshacer), Boton("Salir de Mi Tiempo", programa.Salir)));
    }
}
