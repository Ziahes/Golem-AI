<p align="center">
  <b>English</b> · <a href="CHANGELOG.es.md">Español</a>
</p>

# Changelog

All notable changes to Golem are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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

[0.2.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.2.0
[0.1.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.1.0
