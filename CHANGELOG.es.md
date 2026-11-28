<p align="center">
  <a href="CHANGELOG.md">English</a> · <b>Español</b>
</p>

# Historial de cambios

Todos los cambios relevantes de Golem se documentan en este archivo.

El formato se basa en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/)
y el proyecto sigue [Versionado Semántico](https://semver.org/lang/es/).

## [1.0.0] - 2026-11-28

Primera versión estable de Golem.

### Añadido

- **Pantalla de bienvenida** la primera vez: elegir idioma, detectar los motores instalados (con
  enlace para descargar Ollama si no hay ninguno), descargar un primer modelo con barra de progreso
  y conocer lo básico. Se puede volver a abrir desde Ajustes → General.
- **Proyectos**: las carpetas de la barra lateral pasan a ser proyectos con sus propias
  instrucciones, modelo preferido, carpeta de trabajo y búsqueda web, que heredan todas sus
  conversaciones. Clic derecho en la cabecera de un proyecto para empezar una conversación en él o
  abrir sus ajustes.
- **Memoria**: Golem puede recordar datos tuyos entre conversaciones. El modelo los guarda y los
  olvida con herramientas (se ve en el chat con 🧠), y tú puedes revisarlos, editarlos, añadirlos y
  borrarlos en la nueva pestaña Ajustes → Memoria, o desactivarla.
- **Razonamiento plegable** para modelos que piensan (DeepSeek-R1, Qwen3, QwQ…), tanto si escriben
  etiquetas `<think>` como si el motor envía el razonamiento aparte, con el tiempo que han pensado.
- **Versiones de respuestas**: al regenerar se conservan las respuestas anteriores, y ‹ 2/3 › permite
  pasar de una a otra.
- **Copias de seguridad**: guarda conversaciones, ajustes, perfiles, proyectos y memoria en un solo
  archivo y restáuralos más tarde (antes se hace una copia de lo que hay).
- **Importar** conversaciones de ChatGPT (el .zip de la exportación) y de Open WebUI (.json).
- **Icono nuevo**: una cabeza de golem tallada en piedra cuyos ojos y runa toman el color del tema.

### Cambiado

- El razonamiento ya no se copia ni se reenvía al modelo, así que ocupa menos contexto.
- Las carpetas de la barra lateral pasan a llamarse proyectos.

### Corregido

- Los enlaces no se abrían mientras Golem estaba oculto en la bandeja.

## [0.9.0] - 2026-11-28

### Añadido

- **Búsqueda web**: un nuevo botón con un globo junto al cuadro de escritura activa el acceso a
  internet en una conversación. El modelo puede buscar con DuckDuckGo, leer páginas web y
  consultar el tiempo (Open-Meteo), citando sus fuentes. Viene desactivado, así que nada sale de
  tu ordenador salvo que lo actives.
- **Comandos**: con una carpeta de trabajo, el modelo puede ejecutar comandos de PowerShell
  (bash en Linux) en ella, con el mismo ajuste de permiso que los cambios en archivos. Los
  comandos tienen un tiempo máximo y se detienen con el botón Detener.
- **Buscar en archivos**: el modelo puede encontrar texto en los archivos de la carpeta de trabajo.
- **Versión para Linux**: un único ejecutable para Linux x64, con papelera del escritorio y
  actualización en un clic.

### Cambiado

- Cuando un modelo no admite herramientas, Golem lo recuerda durante la sesión y deja de ofrecérselas.
- Se recuerda al modelo que responda en tu idioma aunque los resultados de las herramientas estén en inglés.

## [0.8.0] - 2026-11-28

### Añadido

- **Carpetas de trabajo**: asigna una carpeta a una conversación con el nuevo botón de la
  carpeta junto al cuadro de escritura y el modelo podrá listar, leer, crear, editar, mover,
  renombrar y borrar archivos dentro de ella mediante herramientas (Ollama y servidores
  compatibles con OpenAI). Cada operación aparece en el chat como una tarjeta; los cambios
  muestran una vista previa con los botones Permitir / Rechazar. Lo borrado va a la papelera y
  las rutas fuera de la carpeta siempre se rechazan.
- Nueva sección **Archivos** en Ajustes → Comportamiento para elegir si los cambios en archivos
  necesitan permiso.
- **Actualización en un clic**: cuando hay una versión nueva, Golem la descarga con una barra de
  progreso, la instala (en silencio con el instalador, o cambiando el ejecutable en la versión
  portable) y vuelve a abrirse.
- **Temas**: Granito, Obsidiana, Mármol (claro), Musgo y Glaciar, con vista previa al momento
  desde Ajustes → General.

### Cambiado

- Los modelos que no admiten herramientas lo indican en su respuesta cuando hay una carpeta de
  trabajo.

## [0.7.0] - 2026-11-28

### Añadido

- **Conversaciones fijadas y carpetas**: con clic derecho puedes fijar una conversación arriba o
  moverla a una carpeta. La barra lateral agrupa las conversaciones en Fijadas, carpetas y
  Recientes, y cada grupo se puede plegar (se recuerda entre sesiones).
- **Control de la ventana de contexto**: elige el tamaño del contexto (de 2K a 128K tokens) en
  Ajustes → Comportamiento. Se envía a Ollama como `num_ctx`, y un medidor bajo el cuadro de
  escritura muestra cuánto está en uso.
- **Compactar conversación**: resume la parte antigua de una conversación larga en un resumen
  guardado con un clic, o automáticamente al pasar el porcentaje de contexto que elijas. Los
  mensajes originales siguen visibles, atenuados, pero ya no se envían al modelo.
- **Bandeja del sistema**: al cerrar la ventana, Golem sigue en la bandeja con las opciones
  Abrir, Pregunta rápida y Salir.
- **Pregunta rápida** (`Ctrl+Alt+G`): una ventana pequeña siempre encima para preguntar a Golem
  desde cualquier parte de Windows.
- **Avisos de respuesta**: un aviso discreto cuando termina una respuesta con Golem en segundo
  plano; al pulsarlo se abre la conversación.
- Nueva sección **Sistema** en Ajustes → General para activar o desactivar la bandeja, el atajo
  global y los avisos.
- **Instalador para Windows**: accesos directos en el menú Inicio y, opcionalmente, en el
  escritorio, desinstalación desde Configuración de Windows y opción de arrancar Golem con
  Windows directamente en la bandeja.

### Corregido

- Los mensajes que solo contenían adjuntos no se guardaban.
- La última fila de las pestañas de Ajustes podía quedar cortada al desplazarse.

## [0.6.0] - 2026-11-27

### Añadido

- **Imágenes para modelos con visión**: adjunta imágenes PNG, JPG, WebP, GIF o BMP (hasta 15 MB)
  con el clip, `Ctrl+O` o arrastrándolas. Se envían de forma nativa a Ollama y como partes
  `image_url` a los servidores compatibles con OpenAI, y se ven en miniatura en el chat.
- **Perfiles**: empieza conversaciones como Golem, Programador, Traductor, Profesor o Escritor
  desde la flecha junto a "Nueva conversación". Cada perfil tiene su icono, nombre,
  instrucciones y un modelo preferido opcional, editables en la nueva pestaña Perfiles de Ajustes.
- Icono del perfil junto a cada conversación y en la pantalla de bienvenida.
- **Animación de mensajes**: los mensajes nuevos aparecen con un fundido y un desplazamiento suave.

### Cambiado

- El indicador de conexión pasa del área del chat a la barra lateral, encima de Ajustes.
- Las instrucciones del sistema pasan a formar parte de cada perfil; la pestaña Comportamiento
  mantiene la temperatura.

### Corregido

- No se podía bajar hasta el final de las respuestas largas.

## [0.5.0] - 2026-11-27

### Añadido

- **Gestor de modelos de Ollama**: nueva pestaña Modelos en Ajustes para descargar modelos con
  barra de progreso (cancelable), ver sugerencias populares y borrar los instalados con
  confirmación. También accesible desde el menú del robot con "Gestionar modelos…".
- **Archivos adjuntos**: adjunta archivos de texto, código, JSON, CSV o PDF con el botón del clip,
  `Ctrl+O` o arrastrándolos a la ventana. Su contenido se envía al modelo junto con el mensaje, y
  los archivos muy grandes se recortan para proteger el contexto.
- **Buscar actualizaciones**: Ajustes → General muestra la versión instalada y un botón para
  comprobar si hay versiones nuevas en GitHub.
- **Atajos de teclado**: `Ctrl+N`, `Ctrl+F`, `Ctrl+O`, `Ctrl+,`, `Ctrl+Shift+C` y `Esc`,
  listados en Ajustes → General.

### Cambiado

- El texto de los PDF se extrae con [PdfPig](https://github.com/UglyToad/PdfPig).

## [0.4.0] - 2026-11-27

### Añadido

- **Respuestas con formato Markdown**: títulos, negritas, cursivas, tachado, listas, citas,
  tablas, enlaces, separadores y código en línea.
- **Bloques de código** con resaltado de sintaxis, etiqueta del lenguaje y botón de copiar.
- **Acciones en las respuestas**: copiar una respuesta o regenerar la última.
- **Edición de mensajes**: corriges un mensaje y Golem responde de nuevo desde ese punto.
- **Estadísticas de cada respuesta** (tokens por segundo y tiempo total): exactas con Ollama
  y solicitadas a los servidores compatibles con OpenAI, con una estimación como respaldo.
- **Menú contextual de conversaciones** (clic derecho): renombrar, duplicar, exportar a
  Markdown y borrar.
- **Buscador de conversaciones** por título y por contenido de los mensajes.
- **Confirmación antes de borrar** una conversación con mensajes.
- **Ajustes organizados en pestañas**: General, Conexiones y Comportamiento.

### Cambiado

- El Markdown se interpreta con [Markdig](https://github.com/xoofx/markdig).
- Los motores informan de las estadísticas de generación a través de `IChatProvider`.

## [0.3.0] - 2026-11-27

### Añadido

- **Selector de motores y modelos**: un nuevo botón con forma de robot en la barra de escritura
  abre un menú con todos los motores configurados, su estado en tiempo real y sus modelos
  instalados. Al elegir un modelo se cambia de motor y de modelo con un solo clic.
- **Indicador de conexión** arriba a la derecha que muestra si Golem está conectado,
  conectando o sin conexión, con el motivo del fallo al pasar el ratón.
- Runa ámbar y el texto "Habla con Golem" en la barra de escritura.

### Cambiado

- **Barra de escritura rediseñada**: una cápsula redondeada con los botones de enviar y
  detener, circulares y dentro de ella.
- **Aspecto más suave y fluido**: esquinas redondeadas en burbujas del chat, botones, menús,
  lista de conversaciones y panel de ajustes.
- Se elimina la barra superior: la elección de motor y modelo pasa al menú del robot y el
  chat ocupa toda la altura de la ventana.
- Pantalla de bienvenida más limpia y lema más corto en la barra lateral.

## [0.2.0] - 2026-11-27

### Añadido

- **Interfaz bilingüe** en español e inglés, con selector de idioma en Ajustes y cambio
  al instante, sin reiniciar la aplicación.
- **Detección automática del idioma** del sistema en el primer arranque.
- Nombres legibles y traducidos para los tipos de motor en la pantalla de ajustes.
- **Documentación bilingüe**: `README.md` y `CHANGELOG.md` en inglés, `README.es.md`
  y `CHANGELOG.es.md` en español, enlazados entre sí.
- Sección de descarga en el README con enlace al último release.

### Cambiado

- Los mensajes de error HTTP de los motores ahora son neutros respecto al idioma.
- Las conversaciones sin título muestran su nombre provisional en el idioma activo.

## [0.1.0] - 2026-11-27

Primera versión pública de Golem: un cliente de escritorio para modelos de IA locales,
independiente del motor y centrado en la privacidad.

### Añadido

- **Arquitectura multimotor** basada en la interfaz `IChatProvider`, que permite incorporar
  nuevos motores sin modificar la aplicación.
- **Proveedor para Ollama** mediante su API nativa (`/api/tags`, `/api/chat`).
- **Proveedor compatible con OpenAI** (`/v1/models`, `/v1/chat/completions`), válido para
  LM Studio, llama.cpp, LocalAI, vLLM, KoboldCpp, Jan y text-generation-webui.
- **Respuestas en tiempo real** (streaming) con posibilidad de detener la generación.
- **Detección automática de modelos** instalados en el motor seleccionado, con indicador
  de estado de la conexión.
- **Historial de conversaciones** persistente en disco, con títulos automáticos y borrado.
- **Pantalla de ajustes** para gestionar conexiones ilimitadas, instrucciones del sistema
  y temperatura.
- **Identidad visual "piedra y runa"**: tema oscuro propio, logotipo e icono de la aplicación.
- Guardado atómico de archivos para evitar pérdidas de datos ante cierres inesperados.

### Seguridad

- Se fuerza `Tmds.DBus.Protocol` 0.21.3 para corregir la vulnerabilidad
  [GHSA-xrw6-gwf8-vvr9](https://github.com/advisories/GHSA-xrw6-gwf8-vvr9) heredada de Avalonia.

[1.0.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v1.0.0
[0.9.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.9.0
[0.8.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.8.0
[0.7.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.7.0
[0.6.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.6.0
[0.5.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.5.0
[0.4.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.4.0
[0.3.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.3.0
[0.2.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.2.0
[0.1.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.1.0
