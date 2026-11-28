<p align="center">
  <a href="README.md">English</a> · <b>Español</b>
</p>

<p align="center">
  <img src="docs/logo.png" alt="Golem" width="140" />
</p>

<h1 align="center">GOLEM</h1>
<p align="center"><b>Tu IA local, forjada en piedra.</b><br/>Sólido. Local. Tuyo.</p>

---

Golem es una aplicación de escritorio para chatear con **modelos de IA que se ejecutan en tu propio equipo**.
No depende de un único motor: se conecta a **Ollama** y a cualquier servidor **compatible con la API de OpenAI**,
así que puedes cambiar de motor sin cambiar de programa.

Tus conversaciones no salen de tu máquina, salvo que actives la búsqueda web en una conversación.

## ✨ Funciones

- 🔌 **Varios motores**: Ollama, LM Studio, llama.cpp, LocalAI, vLLM, KoboldCpp, Jan, text-generation-webui…
- 🚀 **Primer arranque guiado**: Golem encuentra tu motor y te ayuda a descargar un primer modelo.
- 🧭 **Selector de motores y modelos**: con un clic ves todos los motores, su estado y sus modelos instalados.
- 🟢 **Indicador de conexión**: siempre sabes si Golem está conectado.
- 📦 **Gestor de modelos de Ollama**: descarga y borra modelos sin tocar la terminal.
- 📎 **Archivos adjuntos**: envía texto, código y PDF al modelo, o simplemente arrástralos.
- 🖼️ **Visión**: enseña imágenes a los modelos que pueden verlas, como `llava`, `gemma3` o `qwen2.5vl`.
- 🎭 **Perfiles**: Programador, Traductor, Profesor, Escritor… cada uno con sus instrucciones y su modelo.
- ⚡ **Respuestas en tiempo real** (streaming) con botón para **detener** la generación.
- 📝 **Respuestas enriquecidas**: Markdown, tablas y bloques de código resaltados con botón de copiar.
- ✏️ **Editar, copiar y regenerar** mensajes, con estadísticas de velocidad en cada respuesta.
- 🔁 **Versiones de respuestas**: regenera cuantas veces quieras y pasa de una respuesta a otra con ‹ ›.
- 💭 **Razonamiento plegable** para modelos que piensan, como DeepSeek-R1 o Qwen3.
- 💬 **Historial de conversaciones** guardado en disco, con buscador, renombrar, duplicar y exportar a Markdown.
- 📌 **Conversaciones fijadas y proyectos**: agrupa conversaciones con instrucciones, modelo, carpeta de trabajo y búsqueda web compartidos.
- 🧠 **Memoria**: Golem recuerda lo importante sobre ti entre conversaciones, y lo puedes revisar cuando quieras.
- 📏 **Control del contexto**: elige el tamaño del contexto, mira cuánto está en uso y compacta las conversaciones largas en un resumen.
- 🛠️ **Trabaja con tus archivos**: asigna una carpeta a una conversación y el modelo podrá buscar, crear, editar, mover y borrar archivos en ella y ejecutar comandos, con tu permiso.
- 🌐 **Búsqueda web**: deja que el modelo busque en internet con DuckDuckGo y lea páginas, conversación a conversación.
- 🎨 **Temas**: Granito, Obsidiana, Mármol, Musgo y Glaciar.
- ⬆️ **Actualización en un clic** desde Ajustes.
- 💾 **Copias de seguridad**: guarda todo en un archivo, restáuralo en otro PC e importa tus chats de ChatGPT u Open WebUI.
- 🗔 **Vive en la bandeja**, con **Pregunta rápida** desde cualquier sitio (`Ctrl+Alt+G`) y un aviso cuando una respuesta está lista.
- 🌍 **Bilingüe**: interfaz en español e inglés, con cambio de idioma al instante.
- ⚙️ **Ajustes**: conexiones ilimitadas, instrucciones del sistema, temperatura y más.
- ⌨️ **Atajos de teclado** para todo lo que haces a menudo.
- 🪨 **Interfaz de piedra y runas**, hecha con Avalonia, para Windows y Linux.

## 📥 Descarga

Descárgalo desde la página de [Releases](https://github.com/Ziahes/Golem-AI/releases/latest). No necesita instalar .NET.

- **Instalador** (`Golem-Setup-…-win-x64.exe`): añade Golem al menú Inicio, puede crear un acceso directo en el escritorio,
  arrancarlo con Windows y desinstalarse desde Configuración de Windows.
- **Portable** (`Golem-…-win-x64.exe`): un único archivo que puedes ejecutar desde cualquier sitio.
- **Linux** (`Golem-…-linux-x64`): un único archivo. Dale permiso de ejecución con `chmod +x Golem-*-linux-x64` y ábrelo.

## 🔌 Motores compatibles

| Motor | Tipo en Golem | URL por defecto |
|---|---|---|
| [Ollama](https://ollama.com) | Ollama | `http://localhost:11434` |
| [LM Studio](https://lmstudio.ai) | Compatible con OpenAI | `http://localhost:1234/v1` |
| [llama.cpp server](https://github.com/ggml-org/llama.cpp) | Compatible con OpenAI | `http://localhost:8080/v1` |
| [LocalAI](https://localai.io) | Compatible con OpenAI | `http://localhost:8080/v1` |
| [vLLM](https://github.com/vllm-project/vllm) | Compatible con OpenAI | `http://localhost:8000/v1` |
| [KoboldCpp](https://github.com/LostRuins/koboldcpp) | Compatible con OpenAI | `http://localhost:5001/v1` |
| [Jan](https://jan.ai) | Compatible con OpenAI | `http://localhost:1337/v1` |

> Para los motores compatibles con OpenAI, la URL **debe terminar en `/v1`**.

## 🛠️ Compilar desde el código

Requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/Ziahes/Golem-AI.git
cd Golem-AI
dotnet run --project src/Golem.App
```

También puedes abrir `Golem-AI.sln` con Visual Studio 2022/2026 o Rider.

Para generar un ejecutable autónomo de Windows:

```bash
dotnet publish src/Golem.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish/win-x64
```

Para crear el instalador, publica primero y después compila el script con [Inno Setup 6](https://jrsoftware.org/isinfo.php):

```bash
ISCC.exe installer/golem.iss
```

## 📁 Estructura

```
Golem-AI/
├─ src/
│  ├─ Golem.Core/          Lógica sin interfaz: modelos, motores y guardado
│  │  ├─ Models/
│  │  ├─ Providers/        IChatProvider, Ollama, compatible con OpenAI
│  │  └─ Services/         Datos, herramientas (archivos, web, memoria), copias e importación
│  └─ Golem.App/           Aplicación Avalonia (MVVM)
│     ├─ Localization/     Textos en español e inglés
│     ├─ ViewModels/
│     ├─ Views/
│     ├─ Themes/           Estilo "piedra y runa"
│     └─ Assets/
├─ installer/             Script del instalador de Windows (Inno Setup)
└─ docs/
```

- **Añadir un motor nuevo**: implementa `IChatProvider` y regístralo en `ProviderFactory`.
- **Añadir o corregir textos**: edita `src/Golem.App/Localization/Strings.cs` (misma clave en los dos idiomas).

## 💾 Dónde se guardan los datos

- Windows: `%APPDATA%\Golem-AI\`
- Linux: `~/.config/Golem-AI/`
- macOS: `~/Library/Application Support/Golem-AI/`

Dentro encontrarás `settings.json`, `memory.json` y la carpeta `conversations/`. Con **Ajustes → General → Datos** puedes guardarlo todo en un solo archivo.

## ☕ Apoyar el proyecto

Golem es gratuito y de código abierto. Si te resulta útil y quieres apoyar su desarrollo, puedes invitarme a un café:

[![Apoya Golem en Ko-fi](https://img.shields.io/badge/Ko--fi-Apoya%20Golem-FF5E5B?logo=ko-fi&logoColor=white&style=for-the-badge)](https://ko-fi.com/ziahes)

## 📜 Licencia

[MIT](LICENSE) · [Historial de cambios](CHANGELOG.es.md)
