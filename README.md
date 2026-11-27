<p align="center">
  <img src="docs/logo.png" alt="Golem" width="140" />
</p>

<h1 align="center">GOLEM</h1>
<p align="center"><b>Tu IA local, forjada en piedra.</b><br/>Sólido. Local. Tuyo.</p>

---

Golem es una aplicación de escritorio para chatear con **modelos de IA que se ejecutan en tu propio equipo**.
No depende de un único motor: se conecta a **Ollama** y a cualquier servidor **compatible con la API de OpenAI**,
así que puedes cambiar de motor sin cambiar de programa.

Tus conversaciones no salen de tu máquina.

## ✨ Funciones (v0.1)

- 🔌 **Varios motores**: Ollama, LM Studio, llama.cpp, LocalAI, vLLM, KoboldCpp, Jan, text-generation-webui…
- 🧠 **Selector de modelos**: lista automáticamente los modelos instalados en el motor elegido.
- ⚡ **Respuestas en tiempo real** (streaming) con botón para **detener** la generación.
- 💬 **Historial de conversaciones** guardado en disco, con títulos automáticos.
- ⚙️ **Ajustes**: conexiones ilimitadas, instrucciones del sistema y temperatura.
- 🪨 **Interfaz oscura** de piedra y runas, hecha con Avalonia.

## 🔌 Motores compatibles

| Motor | Tipo en Golem | URL por defecto |
|---|---|---|
| [Ollama](https://ollama.com) | `Ollama` | `http://localhost:11434` |
| [LM Studio](https://lmstudio.ai) | `OpenAiCompatible` | `http://localhost:1234/v1` |
| [llama.cpp server](https://github.com/ggml-org/llama.cpp) | `OpenAiCompatible` | `http://localhost:8080/v1` |
| [LocalAI](https://localai.io) | `OpenAiCompatible` | `http://localhost:8080/v1` |
| [vLLM](https://github.com/vllm-project/vllm) | `OpenAiCompatible` | `http://localhost:8000/v1` |
| [KoboldCpp](https://github.com/LostRuins/koboldcpp) | `OpenAiCompatible` | `http://localhost:5001/v1` |
| [Jan](https://jan.ai) | `OpenAiCompatible` | `http://localhost:1337/v1` |

> Para los motores compatibles con OpenAI, la URL **debe terminar en `/v1`**.

## 🛠️ Compilar y ejecutar

Requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/Ziahes/Golem-AI.git
cd Golem-AI
dotnet run --project src/Golem.App
```

También puedes abrir `Golem-AI.sln` con Visual Studio 2022/2026 o Rider.

Para generar un ejecutable:

```bash
dotnet publish src/Golem.App -c Release -r win-x64 --self-contained false -o publish
```

## 📁 Estructura

```
Golem-AI/
├─ src/
│  ├─ Golem.Core/          Lógica sin interfaz: modelos, motores y guardado
│  │  ├─ Models/
│  │  ├─ Providers/        IChatProvider, Ollama, compatible con OpenAI
│  │  └─ Services/         Ajustes y conversaciones en JSON
│  └─ Golem.App/           Aplicación Avalonia (MVVM)
│     ├─ ViewModels/
│     ├─ Views/
│     ├─ Themes/           Estilo "piedra y runa"
│     └─ Assets/
└─ docs/
```

**Añadir un motor nuevo** es tan sencillo como implementar `IChatProvider` y registrarlo en `ProviderFactory`.

## 💾 Dónde se guardan los datos

- Windows: `%APPDATA%\Golem-AI\`
- Linux: `~/.config/Golem-AI/`
- macOS: `~/Library/Application Support/Golem-AI/`

Dentro encontrarás `settings.json` y la carpeta `conversations/`.

## 📜 Licencia

[MIT](LICENSE)
