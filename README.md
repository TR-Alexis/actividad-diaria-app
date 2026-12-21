# Mi Tiempo

Seguimiento local de uso de aplicaciones para Windows x64 en español de México. Funciona con un solo usuario, sin cuentas, telemetría, servicios de red ni elevación para el uso diario.

## Abrir la aplicación

Ejecuta **MiTiempo.exe** en la carpeta distribuida. Desde el proyecto se encuentra en `artifacts\MiTiempo-win-x64\MiTiempo.exe`. Conserva juntas las bibliotecas y subcarpetas. La publicación incluye .NET 10 para Windows x64. Se recomienda Windows 10 versión 2004 o posterior o Windows 11.

Antes de comenzar, configura las exclusiones. Los títulos y las URL completas están desactivados inicialmente. La ausencia se estima tras 180 segundos. Selecciona **Configuración → Editar preferencias** para cambiar estos valores o activar y desactivar el inicio automático por usuario.

- **Hoy** permite abrir cifras, ampliar la línea temporal y consultar intervalos. El botón de fecha arriba a la derecha cambia entre hoy, fecha, rango inclusivo de días y jornada. F5 actualiza los datos.
- **Aplicaciones** y **Navegación** permiten buscar, ordenar por encabezado y consultar el detalle con doble clic o Intro. En el detalle vuelve a abrir una fila para corregir todo o parte del intervalo. Indica segundos desde su inicio y revisa la vista previa. Puedes deshacer la última corrección en la sesión actual. Las preferencias de privacidad, la restauración y el borrado invalidan el deshacer.
- **Categorías** aplica la primera regla que coincide por ejecutable, dominio o título autorizado. Se puede escribir otra categoría al agregar la regla. Los proyectos se identifican mediante fragmentos de títulos autorizados en VS Code y Cursor. El primer fragmento configurado que coincida identifica al proyecto.
- **Hábitos y reportes** compara periodos calendario, muestra sesiones productivas de al menos 25 minutos continuos en una aplicación y permite configurar límites y metas. El mapa acumula minutos activos por hora local y día de la semana. Los avisos dependen de las notificaciones de Windows y se evalúan cada 30 segundos.
- **Mi jornada** admite una hora de despertar anterior y permite cerrar la jornada después de medianoche. Al finalizar se muestra un resumen. Al abrir se recupera el resumen pendiente de ayer si hay actividad guardada. Corregir el despertar modifica el rango del informe y conserva los intervalos. Los datos sin observar se indican por separado.
- **Ctrl + P** pausa o reanuda. La pausa persiste aunque reinicies. La X oculta la ventana, la bandeja mantiene el control del registro. Para detener completamente el proceso elige **Salir**. El widget es opcional. Arrástralo desde su texto. Puedes desactivar la opción de mantenerlo encima.
- **Diagnóstico** muestra los últimos 80 cambios en memoria, con hora, fuente y motivo. El indicador de Firefox es independiente del monitoreo de Windows.

## Cómo se mide

Los intervalos incluyen el inicio y excluyen el final. Se conservan los instantes UTC, milisegundos y el identificador de zona. Los filtros de calendario usan la zona local actual. Un reloj monótono marca la duración. Ante un salto hacia delante se señala el hueco. Tras un retroceso, el eje lógico continúa desde la última evidencia para evitar superposición, por lo que las etiquetas horarias pueden diferir del reloj corregido.

| Métrica | Cálculo |
|---|---|
| Abierta | Unión de las ventanas principales observadas, incluidas las minimizadas. |
| Primer plano | Parte abierta con el foco de Windows. |
| Activa | Primer plano con actividad estimada. |
| Ausencia al frente | Primer plano menos activa. |
| Segundo plano | Abierta menos primer plano. |
| Porcentaje | Tiempo activo de la fila dividido entre tiempo activo exclusivo del periodo. |
| Productivo | Suma activa de las categorías configuradas como productivas. |

Una sola aplicación recibe tiempo activo en cada instante. Firefox se cuenta una vez. Una pestaña recibe actividad solo con selección, foco de su ventana y Firefox activo. Las pestañas en segundo plano pueden permanecer abiertas simultáneamente. Si falta la conexión o hay una página no permitida, el tiempo al frente se presenta como **Firefox sin detalle**.

La captura usa eventos de Windows y verifica el foco y la última entrada cada segundo. Revisa ventanas cada cinco segundos y ante cambios. Agrupa por nombre normalizado del ejecutable, vuelve a consultar la identidad en cada enumeración y descarta ventanas auxiliares. Dos programas distintos con el mismo nombre pueden agruparse. Algunos anfitriones de aplicaciones o juegos elevados pueden aparecer como **Sin identificar**. No se reconstruye tiempo anterior al inicio de la observación.

La actividad es provisional hasta superar el umbral. Entonces se reclasifica desde la última entrada, incluso después de guardar. Leer, usar un control o ver videos puede requerir ajustes. Puedes autorizar juegos concretos en primer plano y video reproducido en el área visible de la pestaña. La comprobación opcional de video consulta cada tres segundos el estado de elementos de video del documento principal. Hay reproductores incrustados y sitios restringidos que no permiten confirmarlo. El audio por sí solo no genera actividad.

## Firefox opcional

La extensión requiere Firefox de escritorio 140 o posterior. La aplicación de escritorio funciona también sin ella. La extensión usa [mensajería nativa de Mozilla](https://developer.mozilla.org/en-US/docs/Mozilla/Add-ons/WebExtensions/Native_messaging), un host local C# y una tubería limitada al usuario y la sesión. Solo el escritorio escribe en SQLite. El manifiesto del host autoriza únicamente `mi-tiempo@local.invalid`. No abre puertos.

1. Desde la carpeta que contiene **MiTiempo.exe**, ejecuta `.\Firefox\Registrar.ps1` en PowerShell. El script instala para tu usuario la ruta del host en `HKCU\Software\Mozilla\NativeMessagingHosts\mx.mitiempo`. Si mueves la carpeta, repite el registro.
2. Abre Mi Tiempo. En Firefox entra a `about:debugging#/runtime/this-firefox`, selecciona **Cargar complemento temporal** y elige `Firefox\dist\manifest.json`. Revisa los permisos solicitados. La carga temporal termina al reiniciar el navegador.
3. Visita dos páginas HTTP o HTTPS y cambia entre ellas. Abre **Navegación** en Mi Tiempo. La extensión envía las pestañas existentes al conectarse. Si el escritorio se cerró, se reconecta con espera progresiva de hasta un minuto. Puedes solicitar otra conexión con el botón de la extensión o desde Diagnóstico.
4. Para retirar la integración, elimina el complemento y ejecuta `.\Firefox\Desregistrar.ps1` desde la misma carpeta.

Los permisos de pestañas y sitios permiten distinguir el dominio, el foco y el estado multimedia. La [declaración de permisos de datos de Mozilla](https://extensionworkshop.com/documentation/develop/firefox-builtin-data-consent/) abarca los datos que pueden pasar al programa de escritorio. El intercambio permanece en la PC. Las páginas internas, ventanas privadas, títulos excluidos y dominios bloqueados se descartan en la extensión. Con URL habilitada se eliminan usuario, contraseña, parámetros y fragmento. La ruta puede contener datos sensibles. Con títulos habilitados también se pueden guardar datos personales.

La instalación permanente en Firefox estable requiere un XPI firmado por Mozilla. Existe una opción de distribución no listada según la [guía oficial de firma y distribución](https://extensionworkshop.com/documentation/publish/signing-and-distribution-overview/). El ZIP local está sin firmar. No se publicó la extensión ni se cambió la seguridad del navegador.

## Importar la rutina de Mi Día

Usa **Mi Día → Importar CSV de Mi Día** con el historial UTF-8 exportado por Mi Día. La aplicación lee el CSV sin abrir la base del otro programa. Las columnas predeterminadas son **Actividad**, **Programada** y **Despertar**. Se omiten las jornadas marcadas como prueba y los duplicados con la misma actividad y hora. Se admiten comillas, comas dentro de celdas y fechas con desfase horario. Revisa las columnas y la vista previa antes de importar.

- `Ejemplos\Mi-Dia.csv` reproduce los encabezados del historial. **Duración** corresponde a toda la jornada. Las actividades conservan su duración sin determinar.
- `Ejemplos\relativo.csv` utiliza minutos desde el despertar, duración prevista opcional en minutos y categoría. Si no hay columna de despertar, selecciona primero la jornada personal.

Abre una fila con doble clic para asociar una categoría. El tiempo observado suma la intersección del periodo, el bloque y los minutos activos de esa categoría. El tiempo fuera de la PC no determina cumplimiento.

## Datos personales y recuperación

Los archivos están en `%LOCALAPPDATA%\MiTiempo`. La actividad se guarda en `tiempo.db` y las preferencias y listas de exclusión en `preferencias.json`. No hay cifrado adicional. Protege tu sesión y los archivos exportados. Las exclusiones se evalúan antes de guardar. Al ampliar filtros se depura el historial local identificable. Los respaldos y archivos exportados anteriores conservan su contenido.

Durante el registro activo se consolidan los cambios de estado y se guarda un punto de recuperación aproximadamente cada 15 segundos. Durante la pausa manual, la preferencia persiste y los puntos periódicos se espacian a cinco minutos. Ante un cierre inesperado, el tiempo posterior a la última evidencia se marca como **Sin datos** o se conserva la pausa. Si falla una escritura hay tres intentos, un aviso y un nuevo intento tras 30 segundos. Salir durante un fallo persistente puede perder los cambios pendientes.

**Datos y privacidad** exporta los tramos del filtro actual a CSV y JSON. Permite hacer respaldos, restaurar durante una pausa y borrar por rango con confirmación. Se generan copias diarias en `Respaldos` durante el uso y se conservan las siete más recientes. La retención de historial se configura en días, con cero para conservar todo. La restauración exige una base compatible, valida su integridad y copia las filas en una transacción. Se crea una copia previa a la restauración o migración. Los respaldos de actividad incluyen planes y jornadas. Las preferencias se mantienen separadas.

## Compilar y publicar localmente

Desde la raíz del código fuente, con Windows x64, SDK de .NET 10, PowerShell y Node.js con npm. La primera restauración requiere acceso a NuGet y npm o una caché completa. En el equipo de compilación se usaron SDK 10.0.405, Node 25.2.0 y npm 11.6.2.

```powershell
.\Compilar.ps1
.\Publicar.ps1 -SinCompilar
.\Empaquetar.ps1
.\artifacts\MiTiempo-win-x64\MiTiempo.exe
```

También puedes ejecutar solo `.\Publicar.ps1` para compilar, probar y publicar. El segundo pase de pruebas ejecuta el host autocontenido con datos sintéticos. Si tu organización usa certificados del sistema y Node no reconoce la cadena de confianza, en versiones compatibles configura `$env:NODE_USE_SYSTEM_CA='1'` en esa terminal.

```powershell
dotnet restore MiTiempo.slnx -r win-x64 --locked-mode
dotnet build MiTiempo.slnx -c Release --no-restore
dotnet test Pruebas/Pruebas.csproj -c Release --no-build
npm.cmd --prefix Firefox ci --ignore-scripts --no-audit --no-fund
npm.cmd --prefix Firefox test
```

Para probar el motor y SQLite en otra plataforma con .NET 10, usa `dotnet test Pruebas/Pruebas.csproj -c Release`. Para verificar la interfaz de la publicación en Windows, ejecuta `.\Verificar.ps1` en la raíz del proyecto. Usa una base temporal y escribe resultados en `artifacts\Pruebas`. Consulta [la guía de cinco minutos](PRUEBA-MANUAL.md) para las pruebas con actividad real.

El código se divide en **Motor** para la medición y el protocolo, **Datos** para SQLite, **MiTiempo** para WPF y Win32, **Enlace** para el host, **Firefox** para TypeScript y **Pruebas** para xUnit.
