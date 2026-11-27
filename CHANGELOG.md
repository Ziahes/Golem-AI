# Historial de cambios

Todos los cambios relevantes de Golem se documentan en este archivo.

El formato se basa en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/)
y el proyecto sigue [Versionado Semántico](https://semver.org/lang/es/).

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

[0.1.0]: https://github.com/Ziahes/Golem-AI/releases/tag/v0.1.0
