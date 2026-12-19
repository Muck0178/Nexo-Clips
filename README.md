# Nexo Clips

Captura los últimos segundos de una partida, graba una sesión completa o guarda una región de la pantalla. La aplicación para Windows incluye perfiles por juego, biblioteca, editor y envío opcional a Discord.

**[Descargar Nexo Clips 1.3.0 para Windows x64](https://github.com/Muck0178/Nexo-Clips/releases/download/v1.3.0/NexoClips-Setup-1.3.0-win-x64.exe)** · [Versiones y SHA256](https://github.com/Muck0178/Nexo-Clips/releases)

## Instalación

1. Si usabas la versión portátil, elige **Salir** en la bandeja de Windows antes de instalar.
2. Abre **NexoClips-Setup-1.3.0-win-x64.exe** y sigue el asistente. La opción de crear un acceso directo en el escritorio está marcada por defecto.
3. Abre Nexo Clips desde el escritorio o Inicio. El instalador incluye .NET Desktop, FFmpeg, FFprobe y LibVLC. La versión no tiene firma digital.
4. Para desinstalar, usa Aplicaciones instaladas de Windows. Tus videos y preferencias se conservan.

| Acción | Atajo inicial |
| --- | --- |
| Activar o detener clips | Ctrl + Shift + F9 |
| Guardar clip | Ctrl + Shift + F8 |
| Iniciar o detener grabación | Ctrl + Shift + R |
| Seleccionar una región | Ctrl + Shift + S |

![Estudio de Nexo Clips con una señal de prueba](https://raw.githubusercontent.com/Muck0178/Nexo-Clips/main/Estudio.png)

## Capturar un juego

1. En Perfiles, pulsa Elegir .exe y selecciona el ejecutable que muestra la ventana del juego. Evita el lanzador. El nuevo perfil copia los ajustes actuales y queda seleccionado.
2. Activa la captura en Estudio. Nexo espera a que aparezca la ventana principal del ejecutable. Puedes usar Alt + Tab y dejarla cubierta por otras ventanas. El perfil seleccionado tiene prioridad sobre la detección automática.
3. Pulsa el atajo de guardar. En Biblioteca, pulsa una miniatura para reproducir el video, avanzar, pausar o ajustar el volumen. Ubicar abre la carpeta del clip.
4. Usa el atajo de activar o detener para liberar el historial. Minimizar Nexo permite dejarlo en la bandeja. La X deja Nexo en la bandeja con las capturas activas. Haz doble clic en el icono para volver o usa el menú secundario y elige Salir para cerrar por completo.

## Estudio, grabaciones y fotos

La barra inferior está disponible en todas las pestañas. Activar clips mantiene un historial en RAM. Guardar clip exporta el tiempo disponible hasta la duración elegida. Ver fotograma muestra una imagen del último segundo completo del historial y se actualiza al pulsar el botón.

- **Grabar** inicia y detiene una grabación continua con Ctrl + Shift + R. La fuente y el audio quedan fijados al empezar. El historial de clips puede funcionar a la vez, con una segunda sesión de codificación. Para reducir carga, desactiva los clips si solo necesitas grabar.
- **Foto de región** con Ctrl + Shift + S congela el escritorio para seleccionar un rectángulo. Arrastra y suelta para guardar un PNG. Esc o clic derecho cancelan. La selección puede incluir otras ventanas, incluso con un perfil de juego seleccionado.
- **Biblioteca** filtra los 100 archivos más recientes de cada categoría. Pulsa una miniatura para abrir la foto o reproducir un video en Nexo.

La grabación usa espacio temporal en la carpeta de medios para el video y el audio sin comprimir. Al detenerla se genera el archivo final. Deja espacio para ambos. Si la finalización falla, el aviso indica la carpeta temporal que contiene los datos disponibles.

En Biblioteca o en los archivos recientes, pulsa la papelera para eliminar una foto, grabación o clip. También puedes usar Eliminar en la vista previa. Se pide confirmación. **El borrado de medios es permanente y no pasa por la Papelera de Windows.** Las copias enviadas a Discord permanecen allí.

En Biblioteca pulsa Editar sobre un video. Arrastra los extremos de la franja ámbar o usa Marcar inicio y Marcar final desde la posición actual. Elige el volumen de salida o Silencio y usa Probar corte. Exportar copia guarda un MP4 local sin modificar el original ni enviarlo a Discord.

## Discord

1. Abre Discord en Nexo y guarda la URL del webhook de un canal donde puedas publicar. Windows cifra el secreto para tu usuario. Evita mostrar o compartir esa URL.
2. Activa por separado las categorías que quieras publicar. Al cambiar de webhook se desactivan las tres. Solo se envían archivos nuevos, incluyendo el audio que hayas activado. Comparte únicamente material que tengas permiso para publicar.
3. Elige Original para enviar sin conversión, o un objetivo de tamaño para comprimir solo las copias que lo superen. La opción inicial de 9 MB utiliza FFmpeg y ffprobe. La conversión usa CPU y puede reducir la resolución y los FPS. Las fotos grandes se convierten a JPEG para el envío.
4. La barra inferior muestra el estado. Si el servidor rechaza el archivo, falla la conexión o el video es demasiado largo para el tamaño seleccionado, se conserva el original local. Desactivar un tipo cancela todos los envíos pendientes. Quitar el webhook no borra mensajes publicados.

## Atajos

En Ajustes > Avanzado, Compatibilidad con juegos añade una comprobación de las teclas asignadas mientras Nexo está en segundo plano. Ajustes > Atajos > Último evento indica si el atajo llegó. Si Windows pierde la captura al cambiar el modo de pantalla, Nexo intenta recuperarla hasta tres veces. En equipos con un monitor también prueba Windows Graphics Capture. Al reconectar se reinicia la duración acumulada. Si un atajo está ocupado, cambia la combinación en Ajustes.

Pulsa cada botón de Ajustes y presiona la tecla que prefieras, sola o acompañada de Ctrl, Shift, Alt o Win. Esc cancela. Windows reserva algunas combinaciones. Una tecla sola puede dejar de funcionar en otras aplicaciones mientras Nexo esté abierto.

Las instalaciones nuevas empiezan con Ctrl + Shift + F8 para guardar y Ctrl + Shift + F9 para activar o detener. Se conservan los atajos anteriores al actualizar.

## Perfiles y privacidad

General usa el monitor y el audio del sistema. Si está activa la detección automática, General detecta la ventana de un juego registrado y la mantiene fija aunque cambies de aplicación. Si abres varios juegos registrados, pasa al que enfoques. Al cerrar el juego, General puede volver al monitor. Activa Solo juegos si quieres que espere sin capturar el escritorio. Para mantener una captura fija en segundo plano, selecciona explícitamente el perfil del juego en Estudio.

Los perfiles de juego usan la ventana principal y el audio del proceso y sus subprocesos. El nivel cero desactiva una fuente. El micrófono se puede activar por separado. Si minimizas un juego o este deja de renderizar, la imagen puede congelarse. Prueba ventana sin bordes si hay problemas de captura. El perfil fijo nunca pasa al monitor al perder la ventana.

Cambiar el perfil activo o sus parámetros, cerrar la ventana del juego y detener la captura descartan el historial temporal. La duración es aproximada porque se conservan fotogramas clave. El retardo opcional incluye los segundos posteriores al atajo en la duración total.

## Ventana manual y duración

Abre Fuente en Estudio. Debajo de los perfiles aparecen las ventanas abiertas, incluso sin perfil. Para buscar por título, pulsa Fijar ventana en Estudio o Perfiles. Busca el título o el nombre del ejecutable y elige la ventana exacta. Esta elección temporal tiene prioridad sobre la detección. Si la cierras, los clips se desactivan. Para volver a la detección usa General con Detección automática en Perfiles. Una grabación manual en curso conserva su fuente inicial.

Duración del clip indica los segundos anteriores que se guardan al pulsar el atajo. Si todavía no hay suficiente video se guarda lo disponible. Esta opción no limita la grabación manual.

## Avisos flotantes

En Ajustes puedes probar los avisos, moverlos a otra esquina, cambiar la duración o desactivar avisos por categoría. Aparecen arriba a la izquierda durante tres segundos de forma predeterminada. El aviso de activación espera al primer fotograma y el de guardado aparece cuando el archivo está listo. Si la ventana del juego no está disponible, aparece un aviso de espera.

En pantalla completa exclusiva el juego puede ocultar los avisos. En ese caso prueba el modo ventana sin bordes.

## Dispositivos del perfil

En Audio elige una entrada de micrófono y sube su nivel por encima de cero para grabar la voz. Con General también puedes elegir los altavoces o auriculares cuya salida se grabará. Elegir una salida aquí no cambia la reproducción predeterminada de Windows. Un perfil de juego siempre toma el sonido del proceso seleccionado.

Puedes usar el dispositivo predeterminado de Windows o elegir uno concreto. Si conectas uno nuevo, pulsa Actualizar lista. Si desconectas el dispositivo seleccionado, vuelve a elegir uno antes de iniciar la captura. Cambiar un dispositivo o nivel durante la captura reinicia el historial.

## Rendimiento

El historial usa RAM. El consumo total incluye memoria adicional de trabajo. Al guardar se usan archivos temporales y se copia el video sin recodificar. NVENC con resolución nativa evita el escalado por CPU. Para reducir carga, prueba el preajuste Rápido o baja los FPS.

Los clips van a Vídeos\Nexo Clips salvo que elijas otra carpeta. Biblioteca muestra los 100 videos MP4, MKV o PNG más recientes. La configuración y el registro de errores se guardan en %LOCALAPPDATA%\NexoClips.

## Compilación

    dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o Programa

La opción --test genera videos sintéticos con audio silencioso en %TEMP%\NexoTests. La opción --integration captura una ventana sintética del propio programa, comprueba atajos en una configuración temporal y reproduce los clips de prueba. La opción --ui-test renderiza las siete vistas en %TEMP%\nexo-page*.png.

La opción --studio-test comprueba grabación, repetición, selección de región, compresión y preparación de adjuntos en memoria sin enviar datos. --ui-test --sample utiliza esas muestras para comprobar la interfaz.
 
La entrada directa es opcional para evitar conflictos con juegos que usan anti-cheat. Si Windows reserva una combinación, elige otra. No se activa sola por un fallo de registro, porque ese fallo también indica que otra aplicación usa el atajo. Las preferencias existentes se respetan.

## Desarrollo
Se recomienda FFmpeg 9.1 full con gfxcapture, ddagrab y ffprobe. Windows 10 versión 2004 o superior para la comprobación de audio por proceso. La disponibilidad efectiva depende de la compilación de Windows y del dispositivo. NVIDIA con NVENC, AMD AMF o Intel QSV requieren controladores compatibles. CPU H.264 funciona sin codificador dedicado.
Para los siete diagnósticos compila con dotnet build -c Release -p:QA=true. La publicación normal los excluye. Ejecuta dotnet test NexoClips.Tests/NexoClips.Tests.csproj.

## Versión 1.3.0

El reproductor se prepara en segundo plano y los ajustes del programa se dividen en General, Atajos, Notificaciones, HUD y Avanzado. El asistente de inicio se puede omitir. En Ajustes puedes revisar el sistema y los avisos, cambiar el indicador o desactivarlo. La actualización automática de la vista previa y el inicio con Windows son opcionales.

Con sonidos opcionales y salida predeterminada, la captura del sistema utiliza el audio por proceso con exclusión de Nexo. En salidas específicas se silencian los avisos mientras se captura. Las pistas separadas conservan ambas fuentes, aunque algunos reproductores solo reproducen una a la vez. El corte rápido mantiene todas las pistas sin ajustar volumen y aproxima el inicio al fotograma clave. En Biblioteca, abre el archivo para enviarlo manualmente a Discord. El envío automático se configura por categoría. El webhook usa el logo de Nexo Clips. Al migrar desde una versión anterior a 1.3.0, vuelve a configurar la URL y los tipos de archivo si deseas compartir contenido. Los límites de tamaño incluyen 19 MB. El registro está en %LOCALAPPDATA%/NexoClips/logs.

## Actualizaciones automáticas

El instalador propone Vídeos/Nexo Clips/Programa en instalaciones nuevas y conserva la ruta existente al actualizar. Los clips se guardan en Vídeos/Nexo Clips salvo que elijas otra carpeta. La versión 1.2.0 necesita una última instalación manual para activar esta función.

La aplicación instalada consulta la última versión estable de GitHub al abrir y cada seis horas. Comprueba la firma ECDSA y el SHA256 del instalador y espera a que no haya clips activos, grabaciones, reproducción, exportaciones o envíos antes de reiniciarse. Puedes ver el estado en Ajustes > General. Si usas clips continuamente, desactívalos cuando quieras aplicar la actualización pendiente.

## Publicación
Ejecuta ./publish.ps1 en PowerShell con .NET SDK, FFmpeg full y ffprobe en PATH. El script espera LICENSE en la raíz de la distribución de FFmpeg. Requiere Inno Setup 6 con el idioma español. Crea el instalador y su SHA256 en dist/. Para firmar se recomienda NEXO_CERT_THUMBPRINT de un certificado instalado en el almacén personal, o NEXO_CERT_PATH y NEXO_CERT_PASSWORD desde secretos de entorno. NEXO_TIMESTAMP_URL es opcional. Sin credenciales, la versión queda sin firmar. No almacenes secretos en el repositorio.


## Licencia

El código de Nexo Clips se publica bajo la [licencia MIT](LICENSE). Las dependencias tienen sus propias [licencias](THIRD-PARTY.md).
Para distribuir actualizaciones, usa PowerShell 7 en la cuenta de publicación con la clave CNG NexoClips.Release.v1. Publica el instalador y sus archivos .sha256 y .sig bajo la etiqueta vX.Y.Z. La firma de actualización es independiente de Authenticode. El repositorio contiene solo la clave pública.
