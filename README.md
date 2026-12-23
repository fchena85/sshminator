<div align="center">

# ⚡ SSHminator

**Gestor moderno, oscuro y 100% portable de conexiones SSH, SFTP, RDP y Shell/CMD para Windows, Linux y macOS, con modo desplegable estilo Guake.**

[![Build Portable Windows Executable](https://github.com/fchena85/sshminator/actions/workflows/build-windows.yml/badge.svg)](https://github.com/fchena85/sshminator/actions/workflows/build-windows.yml)
[![Build Cross-Platform (Linux & macOS)](https://github.com/fchena85/sshminator/actions/workflows/build-crossplatform.yml/badge.svg)](https://github.com/fchena85/sshminator/actions/workflows/build-crossplatform.yml)
[![CodeQL Security Scan](https://github.com/fchena85/sshminator/actions/workflows/codeql.yml/badge.svg)](https://github.com/fchena85/sshminator/actions/workflows/codeql.yml)

![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0078D6?logo=windows&logoColor=white)
![Linux](https://img.shields.io/badge/Linux-x64-FCC624?logo=linux&logoColor=black)
![macOS](https://img.shields.io/badge/macOS-Apple%20Silicon%20%26%20Intel-000000?logo=apple&logoColor=white)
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
| **🖥️ Modo Guake y bandeja** | Se oculta y despliega desde la bandeja del sistema o botón superior (**`F12`** global configurable en Windows). Soporta altura, ancho, opacidad y botón **Fijar**. |
| **📁 Carpetas, orden y Drag & Drop** | Carpetas y subcarpetas anidadas, ordenamiento **A → Z / Z → A**, **arrastrar y soltar (Drag & Drop)** para mover carpetas o conexiones, y búsqueda instantánea. |
| **🔐 SSH interactivo + Colores** | Basado en **SSH.NET** (sin binarios externos). Resaltado automático de sintaxis en tiempo real para equipos sin color ANSI (Cisco IOS, interfaces `Gi`/`Te`/`Po`, estados, IPs y logs). Copia automática al seleccionar texto y pegado con clic derecho. |
| **📂 SFTP en panel dividido** | Clic derecho sobre cualquier pestaña SSH → **Conectar por SFTP**: divide la vista con SSH a la izquierda y SFTP a la derecha. Subida/descarga con **barra y porcentaje de progreso**, editor remoto (`Ctrl+S`), crear/renombrar/eliminar carpetas y visor de certificados `.pem`/`.crt`/`.cer`. |
| **🪟 RDP multiplataforma** | **Windows**: embebido en pestañas (`mstscax` ActiveX) con *Smart Sizing* y portapapeles. **Linux**: `xfreerdp3`, `xfreerdp`, `remmina` o `rdesktop`. **macOS**: `xfreerdp` o apertura `.rdp` con *Windows App*. |
| **⌘ CMD / Shell local en 2° plano** | **Windows**: `cmd.exe` (ConPTY) con comandos batch iniciales. **Linux/macOS**: `zsh`/`bash` interactivo con comandos iniciales. Permite **ocultar la pestaña en segundo plano** y restaurarla en cualquier momento. |
| **🎨 Temas y fuentes** | 9 paletas incluidas (**Midnight Slate**, **Git Dark**, **Git Light**, **Tango**, **Dracula**, **One Dark**, **Monokai**, **Solarized Dark**, **Nord**) y fuentes monoespaciadas configurables en vivo. |
| **🔑 Credenciales flexibles** | Dejá usuario y contraseña vacíos para que te los pida al conectar, o guardalos en `./data/` (cifrado DPAPI en Windows). |
| **🎒 100% Portable** | Paquetes autocontenidos para **Windows**, **Linux** y **macOS**: no requieren tener .NET instalado. |

---

## 📥 Descarga para Windows, Linux y macOS

Descargá la versión correspondiente a tu sistema operativo desde la sección [**Releases**](https://github.com/fchena85/sshminator/releases):

| Sistema Operativo | Archivo | Cómo ejecutar |
| :--- | :--- | :--- |
| **Windows 10 / 11 (x64)** | `SSHminator-win-x64-portable.zip` o `SSHminator.exe` | Descomprimir y ejecutar `SSHminator.exe` *(requiere WebView2 Runtime en Windows 10)*. |
| **Linux (x64)** | `SSHminator-linux-x64-portable.tar.gz` | `tar -xzf SSHminator-linux-x64-portable.tar.gz && chmod +x SSHminator && ./SSHminator` |
| **macOS Apple Silicon (`arm64`)** | `SSHminator-macos-arm64-portable.tar.gz` | `tar -xzf SSHminator-macos-arm64-portable.tar.gz && xattr -dr com.apple.quarantine SSHminator.app && open SSHminator.app` |
| **macOS Intel (`x64`)** | `SSHminator-macos-x64-portable.tar.gz` | `tar -xzf SSHminator-macos-x64-portable.tar.gz && xattr -dr com.apple.quarantine SSHminator.app && open SSHminator.app` |

---

## ⌨️ Atajos y trucos útiles

- **`F12`** *(Windows, configurable en ⚙ Config)*: Mostrar / ocultar la consola desplegable tipo Guake.
- **Resaltar texto en SSH/CMD/Shell**: Copia automáticamente al portapapeles.
- **Clic derecho en la terminal**: Pega directamente desde el portapapeles.
- **Clic derecho en una pestaña**:
  - En **SSH**: `Conectar por SFTP (panel dividido)`, `Cerrar pestaña`.
  - En **CMD / Shell**: `Ocultar en segundo plano`, `Cerrar pestaña`.
- **Arrastrar y soltar (Drag & Drop)**: Arrastrá cualquier carpeta o conexión para moverla dentro de otra carpeta o a la raíz.

---

## 🛠️ Compilar desde el código fuente

```bash
# Clonar el repositorio
git clone https://github.com/fchena85/sshminator.git
cd sshminator

# Ejecutar pruebas unitarias del núcleo (Windows, Linux o macOS)
dotnet test tests/SSHminator.Core.Tests/SSHminator.Core.Tests.csproj -c Release

# Windows x64 portable (desde Windows)
dotnet publish src/SSHminator.App/SSHminator.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/win-x64

# Linux x64 portable
dotnet publish src/SSHminator.Desktop/SSHminator.Desktop.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/linux-x64

# macOS Apple Silicon (arm64) o Intel (x64)
dotnet publish src/SSHminator.Desktop/SSHminator.Desktop.csproj -c Release -r osx-arm64 --self-contained true -o publish/osx-arm64
dotnet publish src/SSHminator.Desktop/SSHminator.Desktop.csproj -c Release -r osx-x64 --self-contained true -o publish/osx-x64
```

---

## 🔒 Seguridad y Windows SmartScreen

Consultá [SECURITY.md](SECURITY.md) para ver el modelo de seguridad completo y cómo reportar vulnerabilidades de forma responsable.

Si al ejecutar `SSHminator.exe` recién descargado aparece **"Windows protegió su PC" (SmartScreen)**:
- **Uso local inmediato**: hacé clic en **Más información → Ejecutar de todas formas**, o desbloquealo antes de abrirlo desde PowerShell con `Unblock-File .\SSHminator.exe`.
- **Firma automática en CI**: [`.github/workflows/build-windows.yml`](.github/workflows/build-windows.yml) soporta firma Authenticode (`WINDOWS_CERT_PFX_BASE64` y `WINDOWS_CERT_PASSWORD`).

---

## 💡 Sugerencias, mejoras y licencia

Este repositorio está publicado únicamente para **lectura y descarga**. **No se aceptan Pull Requests ni envíos de código externo.**

Si querés pedir o recomendar una mejora o reportar un error, podés hacerlo únicamente creando un Issue:
- 💡 [**Pedir o recomendar una mejora**](https://github.com/fchena85/sshminator/issues/new?template=feature_request.yml)
- 🐞 [**Reportar un error**](https://github.com/fchena85/sshminator/issues/new?template=bug_report.yml)

Revisá [CONTRIBUTING.md](CONTRIBUTING.md) para más detalles.  
Distribuido bajo licencia **MIT** ([LICENSE](LICENSE)).
