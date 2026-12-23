<div align="center">

# ⚡ SSHminator

**Gestor moderno, oscuro y 100% portable de conexiones SSH, SFTP, RDP y CMD para Windows, con consola desplegable estilo Guake.**

[![Build Portable Windows Executable](https://github.com/fchena85/sshminator/actions/workflows/build-windows.yml/badge.svg)](https://github.com/fchena85/sshminator/actions/workflows/build-windows.yml)
[![CodeQL Security Scan](https://github.com/fchena85/sshminator/actions/workflows/codeql.yml/badge.svg)](https://github.com/fchena85/sshminator/actions/workflows/codeql.yml)
![Platform](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0078D6?logo=windows&logoColor=white)
![Runtime](https://img.shields.io/badge/.NET-8.0%20Self--Contained-512BD4?logo=dotnet&logoColor=white)
[![License: MIT](https://img.shields.io/badge/License-MIT-10B981.svg)](LICENSE)

</div>

---

## ✨ Vista previa

> *Todas las capturas utilizan direcciones IP de documentación (RFC 5737) y datos ficticios.*

### Panel principal y organización por carpetas (estilo Guake)
![Dashboard principal](docs/images/dashboard.jpg)

### Consola SSH dividida con SFTP integrado y resaltado de sintaxis
![Vista dividida SSH y SFTP](docs/images/ssh-sftp-split.jpg)

### Visor integrado de certificados X.509 (`.pem`, `.crt`, `.cer`)
![Visor de certificados](docs/images/certificate-viewer.jpg)

---

## 🚀 Características principales

| Área | Funcionalidades |
| :--- | :--- |
| **🖥️ Modo Guake desplegable** | Se oculta y despliega suavemente desde el borde superior del monitor activo con un atajo global configurable (**`F12`** por defecto, `Ctrl+~`, `Ctrl+T`, etc.). Soporta ocultamiento automático al perder el foco, botón **Fijar**, altura hasta **100%**, ancho, opacidad y bandeja del sistema. |
| **📁 Carpetas y búsqueda** | Carpetas y subcarpetas anidadas con colores distintivos, contador de equipos, ordenamiento **A → Z / Z → A** y búsqueda instantánea por nombre, IP/hostname, usuario, protocolo o carpeta. |
| **🔐 SSH interactivo + Colores** | Terminal real basada en **xterm.js** + **SSH.NET** (sin binarios externos). Resaltado automático de sintaxis en tiempo real para equipos sin color ANSI (switches Cisco IOS, interfaces `Gi`/`Te`/`Po`, estados `connected`/`notconnect`/`disabled`, IPs y logs). |
| **📂 SFTP en panel dividido** | Clic derecho sobre cualquier pestaña SSH → **Conectar por SFTP**: divide la vista con SSH a la izquierda y SFTP a la derecha. Permite subir/descargar con **barra y porcentaje de progreso**, editar archivos en línea (`Ctrl+S`), crear/renombrar/eliminar carpetas y abrir certificados `.pem`/`.crt`/`.cer` en el **Visor de certificados** (*General* y *Detalles*). |
| **🪟 RDP embebido en pestañas** | Escritorio remoto nativo de Windows (`mstscax` ActiveX) directamente en pestañas, con *Smart Sizing*, portapapeles compartido, pantalla completa y apertura rápida en `mstsc.exe` cuando se requiera. |
| **⌘ CMD con batch y 2° plano** | Consolas locales `cmd.exe` sobre **Windows ConPTY** con comandos prefijados al iniciar, botón para re-ejecutar, y opción de **ocultar la pestaña en segundo plano** (con indicador para restaurarla en cualquier momento). |
| **🎨 Temas y fuentes** | 9 paletas incluidas (**Midnight Slate**, **Git Dark**, **Git Light**, **Tango**, **Dracula**, **One Dark**, **Monokai**, **Solarized Dark**, **Nord**) y presets de fuentes monoespaciadas (`Cascadia Code`, `Consolas`, `JetBrains Mono`, `Fira Code`, etc.) aplicados en vivo. |
| **🔑 Credenciales flexibles** | Guardá contraseñas cifradas con **Windows DPAPI** por usuario, o dejá usuario y password vacíos para que te los solicite al momento de conectar. |
| **🎒 100% Portable** | Ejecutable único autocontenido (`SSHminator.exe`): no requiere instalación ni tener .NET instalado. Guarda todo en `./data/` junto al ejecutable (incluye exportar/importar JSON). |

---

## 📥 Descarga rápida (Portable Windows x64)

1. Abrí la pestaña [**Actions → Build Portable Windows Executable**](https://github.com/fchena85/sshminator/actions/workflows/build-windows.yml) (o la sección **Releases** cuando haya etiquetas `v*`).
2. Entrá en la ejecución más reciente con estado verde (`✓`).
3. Descargá **`SSHminator-win-x64-portable`** (ZIP con `SSHminator.exe`, carpeta `data/` y guía rápida) o **`SSHminator-exe`**.
4. Descomprimí y ejecutá `SSHminator.exe`.

> **Requisitos en Windows:** Windows 10 o Windows 11 (x64). En Windows 11 **Microsoft Edge WebView2 Runtime** viene preinstalado; en Windows 10 instalá *WebView2 Runtime (Evergreen)* si aún no lo tenés.

---

## ⌨️ Atajos y trucos útiles

- **`F12`** (configurable en **⚙ Config**): Mostrar / ocultar la consola desplegable tipo Guake.
- **Resaltar texto en SSH/CMD**: Copia automáticamente al portapapeles de Windows (estilo PuTTY / Linux X11).
- **Clic derecho en SSH/CMD**: Pega directamente desde el portapapeles.
- **Clic derecho en una pestaña**:
  - En **SSH**: `Conectar por SFTP (panel dividido)`, `Abrir otra instancia`, `Cerrar pestaña`.
  - En **CMD**: `Ocultar en segundo plano`, `Abrir otra instancia`, `Cerrar pestaña`.
- **Clic derecho en una carpeta**: Crear conexión SSH, RDP, CMD o subcarpeta directamente dentro de ella.

---

## 🛠️ Compilar desde el código fuente

```powershell
# Clonar el repositorio
git clone https://github.com/fchena85/sshminator.git
cd sshminator

# Ejecutar pruebas unitarias del núcleo (Windows o Linux)
dotnet test tests/SSHminator.Core.Tests/SSHminator.Core.Tests.csproj -c Release

# Publicar ejecutable portable de Windows x64 (desde Windows)
dotnet publish src/SSHminator.App/SSHminator.App.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o publish/SSHminator-win-x64-portable
```

---

## 🔒 Seguridad y Windows SmartScreen

Consultá [SECURITY.md](SECURITY.md) para ver el modelo de seguridad completo y cómo reportar vulnerabilidades de forma responsable.

Si al ejecutar `SSHminator.exe` recién descargado aparece **"Windows protegió su PC" (SmartScreen)**:
- **Uso local inmediato**: hacé clic en **Más información → Ejecutar de todas formas**, o desbloquealo antes de abrirlo desde PowerShell con `Unblock-File .\SSHminator.exe`.
- **Firma automática en CI**: el workflow [`.github/workflows/build-windows.yml`](.github/workflows/build-windows.yml) soporta firma Authenticode con `signtool.exe` (SHA-256 + timestamp) configurando los Secrets `WINDOWS_CERT_PFX_BASE64` y `WINDOWS_CERT_PASSWORD`.

---

## 🤝 Contribuir y licencia

Las contribuciones son bienvenidas — revisá [CONTRIBUTING.md](CONTRIBUTING.md).  
Distribuido bajo licencia **MIT** ([LICENSE](LICENSE)).
