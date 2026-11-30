<p align="center">
  <b>English</b> · <a href="README.es.md">Español</a>
</p>

<p align="center">
  <img src="docs/logo.png" alt="Golem" width="140" />
</p>

<h1 align="center">GOLEM</h1>
<p align="center"><b>Your local AI, forged in stone.</b><br/>Solid. Local. Yours.</p>


https://github.com/user-attachments/assets/bd93455f-fc1d-4839-8f00-3b6716b52039

---

Golem is a desktop app for chatting with **AI models that run on your own machine**.
It is not tied to a single engine: it connects to **Ollama** and to any server with an **OpenAI-compatible API**,
so you can switch engines without switching apps.

Your conversations never leave your computer, unless you turn on web search in a conversation.

## ✨ Features

- 🔌 **Multiple engines**: Ollama, LM Studio, llama.cpp, LocalAI, vLLM, KoboldCpp, Jan, text-generation-webui…
- 🚀 **Guided first run**: Golem finds your engine and helps you download a first model.
- 🧭 **Engine and model picker**: one click shows every engine, its status and its installed models.
- 🟢 **Connection indicator**: always know whether Golem is connected.
- 📦 **Ollama model manager**: download and remove models without touching the terminal.
- 📎 **File attachments**: send text, code and PDF files to the model, or just drag them in.
- 🖼️ **Vision**: show images to models that can see, like `llava`, `gemma3` or `qwen2.5vl`.
- 🎭 **Profiles**: Programmer, Translator, Teacher, Writer… each with its own instructions and model.
- ⚡ **Real-time responses** (streaming) with a button to **stop** generation.
- 📝 **Rich responses**: Markdown, tables and syntax-highlighted code blocks with a copy button.
- ✏️ **Edit, copy and regenerate** messages, with speed stats for every answer.
- 🔁 **Answer versions**: regenerate as often as you like and switch between answers with ‹ ›.
- 💭 **Collapsible reasoning** for thinking models like DeepSeek-R1 or Qwen3.
- 💬 **Conversation history** saved to disk, with search, rename, duplicate and Markdown export.
- 📌 **Pinned conversations and projects**: group conversations with shared instructions, model, workspace folder and web search.
- 🧠 **Memory**: Golem remembers what matters about you between conversations, and you can review it any time.
- 📏 **Context control**: choose the context size, see how much is used and compact long conversations into a summary.
- 🛠️ **Works with your files**: give a conversation a folder and the model can search, create, edit, move and delete files in it and run commands, with your approval.
- 🌐 **Web search**: let the model search the internet with DuckDuckGo and read pages, one conversation at a time.
- 🎨 **Themes**: Granite, Obsidian, Marble, Moss and Glacier.
- ⬆️ **One-click updates** from Settings.
- 💾 **Backups**: save everything to one file, restore it on another PC, and import your chats from ChatGPT or Open WebUI.
- 🗔 **Lives in the tray**, with **Quick ask** from anywhere (`Ctrl+Alt+G`) and a notice when an answer is ready.
- 🌍 **Bilingual**: English and Spanish interface, switchable instantly.
- ⚙️ **Settings**: unlimited connections, system instructions, temperature and more.
- ⌨️ **Keyboard shortcuts** for everything you do often.
- 🪨 **Stone-and-rune interface**, built with Avalonia, for Windows and Linux.

## 📥 Download

Get it from the [Releases](https://github.com/Ziahes/Golem-AI/releases/latest) page. No .NET installation required.

- **Installer** (`Golem-Setup-…-win-x64.exe`): adds Golem to the Start menu, can create a desktop shortcut,
  can start it with Windows and can be uninstalled from Windows Settings.
- **Portable** (`Golem-…-win-x64.exe`): a single file you can run from anywhere.
- **Linux** (`Golem-…-linux-x64`): a single file. Make it executable with `chmod +x Golem-*-linux-x64` and run it.

## 🔌 Supported engines

| Engine | Type in Golem | Default URL |
|---|---|---|
| [Ollama](https://ollama.com) | Ollama | `http://localhost:11434` |
| [LM Studio](https://lmstudio.ai) | OpenAI-compatible | `http://localhost:1234/v1` |
| [llama.cpp server](https://github.com/ggml-org/llama.cpp) | OpenAI-compatible | `http://localhost:8080/v1` |
| [LocalAI](https://localai.io) | OpenAI-compatible | `http://localhost:8080/v1` |
| [vLLM](https://github.com/vllm-project/vllm) | OpenAI-compatible | `http://localhost:8000/v1` |
| [KoboldCpp](https://github.com/LostRuins/koboldcpp) | OpenAI-compatible | `http://localhost:5001/v1` |
| [Jan](https://jan.ai) | OpenAI-compatible | `http://localhost:1337/v1` |

> For OpenAI-compatible engines, the URL **must end in `/v1`**.

## 🛠️ Build from source

Requirements: [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/Ziahes/Golem-AI.git
cd Golem-AI
dotnet run --project src/Golem.App
```

You can also open `Golem-AI.sln` in Visual Studio 2022/2026 or Rider.

To build a self-contained Windows executable:

```bash
dotnet publish src/Golem.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish/win-x64
```

To build the installer, publish first and then compile the script with [Inno Setup 6](https://jrsoftware.org/isinfo.php):

```bash
ISCC.exe installer/golem.iss
```

## 📁 Project structure

```
Golem-AI/
├─ src/
│  ├─ Golem.Core/          UI-free logic: models, engines and storage
│  │  ├─ Models/
│  │  ├─ Providers/        IChatProvider, Ollama, OpenAI-compatible
│  │  └─ Services/         Storage, tools (files, web, memory), backups and import
│  └─ Golem.App/           Avalonia app (MVVM)
│     ├─ Localization/     English and Spanish texts
│     ├─ ViewModels/
│     ├─ Views/
│     ├─ Themes/           "Stone and rune" style
│     └─ Assets/
├─ installer/             Windows installer script (Inno Setup)
└─ docs/
```

- **Adding a new engine**: implement `IChatProvider` and register it in `ProviderFactory`.
- **Adding or fixing texts**: edit `src/Golem.App/Localization/Strings.cs` (same key in both languages).

## 💾 Where data is stored

- Windows: `%APPDATA%\Golem-AI\`
- Linux: `~/.config/Golem-AI/`
- macOS: `~/Library/Application Support/Golem-AI/`

Inside you will find `settings.json`, `memory.json` and the `conversations/` folder. **Settings → General → Data** saves it all to a single file.

## ☕ Support

Golem is free and open source. If it's useful to you and you'd like to support its development, you can buy me a coffee:

[![Support Golem on Ko-fi](https://img.shields.io/badge/Ko--fi-Support%20Golem-FF5E5B?logo=ko-fi&logoColor=white&style=for-the-badge)](https://ko-fi.com/ziahes)

## 📜 License

[MIT](LICENSE) · [Changelog](CHANGELOG.md)
