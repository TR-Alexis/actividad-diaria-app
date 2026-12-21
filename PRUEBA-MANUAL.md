# Prueba de cinco minutos y consumo

## Preparación

Abre Mi Tiempo, Bloc de notas y Calculadora. Verifica que ninguna esté excluida y que no haya una excepción para ellas. En **Configuración → Editar preferencias** anota el umbral original, normalmente 180 segundos, y ajústalo temporalmente a **30 segundos**. Recuerda la hora de inicio y el acumulado de cada aplicación o inicia una jornada si no tienes otra abierta. Usa un cronómetro externo para conservar el foco.

| Tiempo | Acción | Resultado esperado |
|---|---|---|
| 0 a 2 min | Mantén el Bloc de notas al frente. Interactúa cada 5 a 10 segundos. | Aproximadamente 2 minutos activos en Bloc de notas. |
| 2 a 4 min | Cambia a Calculadora. Realiza operaciones o mueve el ratón cada 5 a 10 segundos. Haz la última entrada al minuto 4. | Aproximadamente 2 minutos activos en Calculadora. |
| 4 a 5 min | Deja Calculadora al frente. No uses teclado ni ratón. | A los 30 segundos se reclasifica desde la última entrada. Al minuto 5 debe haber aproximadamente 1 minuto de ausencia. |

Al cumplirse los cinco minutos, vuelve a Mi Tiempo y pulsa F5. Abre la cronología y comprueba el intervalo exacto. Debe sumar **unos 4 minutos activos y 1 minuto de ausencia**. El tiempo de cambiar de ventana y consultar el reporte puede sumar algunos segundos. Las dos aplicaciones pueden acumular cinco minutos abiertas simultáneamente.

**Restaura el umbral original al terminar**, incluso si interrumpiste la prueba. Anota las diferencias con los valores esperados y los motivos registrados en Diagnóstico.

| Campo | Resultado observado |
|---|---|
| Fecha, inicio y fin | Pendiente |
| Bloc de notas activo | Pendiente |
| Calculadora activa y ausencia | Pendiente |
| Diferencia frente a 4 min activos y 1 min de ausencia | Pendiente |
| Motivos de transición y desviaciones | Pendiente |
| Umbral original restablecido | Pendiente |

## CPU, memoria y escrituras

1. Abre Mi Tiempo y deja una aplicación al frente. Cierra el panel a la bandeja, oculta el widget y espera un minuto para que termine el arranque. Anota si Firefox está conectado y si el registro está activo o en pausa.
2. Desde la carpeta distribuida, abre PowerShell y ejecuta `.\Medir.ps1 -Segundos 60`. Evita entradas durante la medición. Repite tres veces y compara la mediana en reposo, con widget y durante uso normal.
3. El script mide el incremento del tiempo de CPU normalizado entre los procesadores lógicos y el tiempo real. Muestra el conjunto de trabajo en MiB al inicio y al final, junto con los bytes y operaciones de escritura de todo el proceso. Estos contadores pueden incluir tuberías y otras operaciones de E/S.
4. Para distinguir escrituras de disco, abre Monitor de recursos, selecciona **Disco**, filtra por **MiTiempo.exe** y revisa las filas de `tiempo.db`, `tiempo.db-wal` y `tiempo.db-shm`. Observa los promedios y los picos al consolidar tramos. Distingue la primera copia diaria de los puntos de recuperación.

### Mediciones de desarrollo

En Windows x64 se midió el proceso autocontenido con una base temporal, el registro pausado, el panel sin mostrar y sin una conexión real de Firefox. La prueba se puede repetir desde el proyecto con `.\Verificar.ps1 -Medir`. El script termina el proceso de prueba después de 70 segundos.

| Muestra de 60.1 s | CPU del equipo | RAM de inicio a fin | Operaciones de escritura | Bytes escritos |
|---|---:|---:|---:|---:|
| Antes de aplazar la creación del panel y espaciar las escrituras en pausa | 0.0520 % | 146.9 a 150.6 MiB | 16 | 32,960 |
| Después de los ajustes | 0.0152 % | 135.2 a 138.1 MiB | 0 | 0 |

Son dos muestras individuales de un entorno controlado. El registro activo, la interfaz abierta y la extensión real necesitan sus propias mediciones. La simulación automatizada de cinco minutos con el umbral de 30 segundos produjo 240 segundos activos y 60 de ausencia. La comprobación manual permanece pendiente.

## Integraciones nativas

- Minimiza y restaura una aplicación, abre dos ventanas y cierra solo una. Abierta debe continuar hasta cerrar la última. Confirma que el foco cambia de inmediato y que los minutos activos no se duplican.
- Pausa, cierra desde la bandeja y vuelve a abrir. Debe conservarse la pausa. Reanuda y comprueba el corte de la cronología.
- Cambia de sesión, bloquea y suspende el equipo en pruebas separadas. Cada corte debe excluir el intervalo de las métricas por aplicación.
- Con Firefox instalado temporalmente, abre tres ventanas, alterna dominios y prueba una ventana privada, una página interna y una exclusión de prueba. Desconecta el complemento y verifica **Firefox sin detalle**. Comprueba que música de fondo no activa la excepción de video.
- Arrastra el widget a otro monitor, reinicia la aplicación y verifica que conserva su posición sin quitar el foco. Comprueba el escalado de ambos monitores.
