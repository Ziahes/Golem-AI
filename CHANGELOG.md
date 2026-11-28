<p align="center">
  <b>English</b> · <a href="CHANGELOG.es.md">Español</a>
</p>

# Changelog

All notable changes to Golem are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-11-28

Golem's first stable release.

### Added

- **Welcome screen** on first run: choose the language, detect installed engines (with a link to
  download Ollama if none is found), download a first model with progress, and learn the basics.
  It can be reopened from Settings → General.
- **Projects**: sidebar folders become projects with their own instructions, preferred model,
  workspace folder and web search, inherited by all their conversations. Right-click a project
  header to start a conversation in it or open its settings.
- **Memory**: Golem can remember facts about you between conversations. The model saves and forgets
  them through tools (shown in the chat with 🧠), and you can review, edit, add and delete them in the
  new Settings → Memory tab, or turn memory off.
- **Collapsible reasoning** for thinking models (DeepSeek-R1, Qwen3, QwQ…), whether they write
  `<think>` tags or the engine sends the reasoning separately, with the time spent thinking.
- **Answer versions**: regenerating keeps the previous answers, and ‹ 2/3 › switches between them.
- **Backups**: save conversations, settings, profiles, projects and memory to a single file and
  restore them later (a safety copy of the current data is made first).
- **Import** conversations from ChatGPT (export .zip) and Open WebUI (.json).
- **New icon**: a carved stone golem head whose eyes and rune follow the theme color.

### Changed

- Reasoning is no longer copied or sent back to the model, saving context.
- Sidebar folders are now called projects.

### Fixed

- Links could not open while Golem was running hidden in the tray.

## [0.9.0] - 2026-11-28

### Added

- **Web search**: a new globe button next to the message box turns on internet access for a
  conversation. The model can search with DuckDuckGo, read web pages and check the weather
  (Open-Meteo), citing its sources. It is off by default, so nothing leaves your computer
  unless you turn it on.
- **Commands**: with a workspace folder, the model can run PowerShell commands (bash on Linux)
  in it, following the same approval setting as file changes. Commands have a time limit and
  stop with the Stop button.
- **Search in files**: the model can find text across the files of the workspace.
- **Linux version**: a single-file Linux x64 build, with desktop recycle bin support and
  one-click updates.

### Changed

- When a model doesn't support tools, Golem remembers it for the session and stops offering them.
- The model is reminded to reply in your language even when tool results are in English.

## [0.8.0] - 2026-11-28

### Added

- **Workspace folders**: give a conversation a folder with the new folder button next to the
  message box, and the model can list, read, create, edit, move, rename and delete files inside
  it through tool calling (Ollama and OpenAI-compatible servers). Every operation appears in the
  chat as a card; changes show a preview with Allow / Reject buttons. Deleted files go to the
  recycle bin, and paths outside the folder are always refused.
- New **Files** section in Settings → Behavior to choose whether file changes need approval.
- **One-click updates**: when a new version is available, Golem downloads it with a progress bar,
  installs it (silently with the installer, or by swapping the executable in the portable
  version) and reopens itself.
- **Themes**: Granite, Obsidian, Marble (light), Moss and Glacier, previewed live from
  Settings → General.

### Changed

- Models that don't support tools now say so in their reply when a workspace folder is set.

## [0.7.0] - 2026-11-28

### Added

- **Pinned conversations and folders**: right-click a conversation to pin it to the top or move
  it to a folder. The sidebar groups conversations into Pinned, folders and Recent, and each
  group can be collapsed (remembered between sessions).
- **Context window control**: choose the context size (2K to 128K tokens) in Settings → Behavior.
  It is sent to Ollama as `num_ctx`, and a meter under the message box shows how much is in use.
- **Compact conversation**: summarize the older part of a long conversation into a saved summary
  with one click, or automatically when the context passes a chosen percentage. The original
  messages stay visible, dimmed, but are no longer sent to the model.
- **System tray**: closing the window keeps Golem running in the tray, with Open, Quick ask and
  Exit options.
- **Quick ask** (`Ctrl+Alt+G`): a small always-on-top window to ask Golem from anywhere in Windows.
- **Reply notifications**: a discreet notice when an answer finishes while Golem is in the
  background; clicking it opens the conversation.
- New **System** section in Settings → General to turn the tray, the global shortcut and
  notifications on or off.
- **Windows installer**: Start menu and optional desktop shortcuts, uninstall from Windows
  Settings, and an option to start Golem with Windows directly in the tray.

### Fixed

- Messages that only contained attachments were not saved.
- The last row of the Settings tabs could be cut off when scrolling.

## [0.6.0] - 2026-11-27

### Added

- **Image support for vision models**: attach PNG, JPG, WebP, GIF or BMP images (up to 15 MB)
  with the paperclip, `Ctrl+O` or drag and drop. Images are sent natively to Ollama and as
  `image_url` parts to OpenAI-compatible servers, and shown as thumbnails in the chat.
- **Profiles**: start conversations as Golem, Programmer, Translator, Teacher or Writer from the
  arrow next to "New conversation". Each profile has its own icon, name, instructions and an
  optional preferred model, editable in the new Profiles tab in Settings.
- Profile icon shown next to each conversation and on the welcome screen.
- **Message animation**: new messages fade and slide in smoothly.

### Changed

- The connection indicator moved from the chat area to the sidebar, above Settings.
- System instructions now belong to each profile; the Behavior tab keeps the temperature.

### Fixed

- The end of long responses could not be reached by scrolling.

## [0.5.0] - 2026-11-27

### Added

- **Ollama model manager**: a new Models tab in Settings to download models with a progress
  bar (cancellable), browse popular suggestions and delete installed models after confirmation.
  Also reachable from the robot menu via "Manage models…".
- **File attachments**: attach text, code, JSON, CSV or PDF files with the paperclip button,
  `Ctrl+O` or by dragging them onto the window. Their content is sent to the model along with
  the message, and large files are truncated to protect the context.
- **Update checker**: Settings → General shows the installed version and a "Check for updates"
  button that looks for new releases on GitHub.
- **Keyboard shortcuts**: `Ctrl+N`, `Ctrl+F`, `Ctrl+O`, `Ctrl+,`, `Ctrl+Shift+C` and `Esc`,
  listed in Settings → General.

### Changed

- PDF text is extracted with [PdfPig](https://github.com/UglyToad/PdfPig).

## [0.4.0] - 2026-11-27

### Added

- **Markdown rendering** for Golem's responses: headings, bold, italics, strikethrough,
  lists, quotes, tables, links, separators and inline code.
- **Code blocks** with syntax highlighting, a language label and a one-click copy button.
- **Response actions**: copy a response or regenerate the last one.
- **Edit your messages**: fix a message and Golem answers again from that point.
- **Response stats** under each answer (tokens per second and total time), exact with
  Ollama and requested from OpenAI-compatible servers, with an estimate as fallback.
- **Conversation context menu** (right click): rename, duplicate, export to Markdown and delete.
- **Conversation search** across titles and message content.
- **Delete confirmation** before removing a conversation that has messages.
- **Settings tabs**: General, Connections and Behavior.

### Changed

- Markdown is parsed with [Markdig](https://github.com/xoofx/markdig).
- Engines now report generation statistics through `IChatProvider`.

## [0.3.0] - 2026-11-27

### Added

- **Engine and model picker**: a new robot button in the message bar opens a menu with every
  configured engine, its live status and its installed models. Picking a model switches
  engine and model in one click.
- **Connection indicator** in the top-right corner showing whether Golem is connected,
  connecting or offline, with the failure reason on hover.
- Amber rune and a "Talk to Golem" placeholder in the message bar.

### Changed

- **Redesigned message bar**: a rounded capsule with circular send and stop buttons inside.
- **Softer, more fluid look**: rounded corners on chat bubbles, buttons, menus, the
  conversation list and the settings panel.
- Removed the top bar; engine and model selection now live in the robot menu, giving the
  chat the full height of the window.
- Cleaner welcome screen and a shorter tagline in the sidebar.

## [0.2.0] - 2026-11-27

### Added

- **Bilingual interface** in English and Spanish, with a language selector in Settings
  that switches instantly, without restarting the app.
- **Automatic detection** of the system language on first launch.
- Readable, translated names for engine types in the settings screen.
- **Bilingual documentation**: `README.md` and `CHANGELOG.md` in English, `README.es.md`
  and `CHANGELOG.es.md` in Spanish, linked to each other.
- Download section in the README linking to the latest release.

### Changed

- HTTP error messages from engines are now language-neutral.
- Untitled conversations show their placeholder name in the active language.

## [0.1.0] - 2026-11-27

First public release of Golem: an engine-agnostic, privacy-focused desktop client
for local AI models.

### Added

- **Multi-engine architecture** based on the `IChatProvider` interface, so new engines
  can be added without changing the app.
- **Ollama provider** using its native API (`/api/tags`, `/api/chat`).
- **OpenAI-compatible provider** (`/v1/models`, `/v1/chat/completions`), working with
  LM Studio, llama.cpp, LocalAI, vLLM, KoboldCpp, Jan and text-generation-webui.
- **Real-time responses** (streaming) with the ability to stop generation.
- **Automatic detection** of the models installed on the selected engine, with a
  connection status indicator.
- **Persistent conversation history** on disk, with automatic titles and deletion.
- **Settings screen** to manage unlimited connections, system instructions and temperature.
- **"Stone and rune" visual identity**: custom dark theme, logo and app icon.
- Atomic file writes to prevent data loss on unexpected shutdowns.

### Security

- `Tmds.DBus.Protocol` is pinned to 0.21.3 to fix vulnerability
  [GHSA-xrw6-gwf8-vvr9](https://github.com/advisories/GHSA-xrw6-gwf8-vvr9) inherited from Avalonia.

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
