# SSHminator

Administrador moderno, oscuro y **100% portable** de conexiones **SSH** y **RDP** para Windows, con consola desplegable desde arriba al estilo **Guake** de Linux.

## Características principales

- **Interfaz moderna oscura** inspirada en Termius / Windows Terminal con paleta Midnight Slate, acentos cian y esmeralda, y badges visuales por protocolo (`SSH` / `RDP`).
- **Carpetas y subcarpetas**: organizá tus equipos por cliente, entorno o red, con contadores de servidores, colores distintivos y menú contextual completo (agregar SSH/RDP dentro de una carpeta, crear subcarpetas, editar, duplicar, eliminar).
- **Búsqueda instantánea** por nombre, IP/hostname, usuario, protocolo o carpeta.
- **Conexiones SSH y RDP completas**:
  - Pregunta nombre, carpeta, tipo (`SSH` o `RDP`), IP/hostname, puerto (por defecto `22` / `3389`), usuario, password y notas.
  - Para **SSH**: selector de versión (**SSH-2 recomendado** / **SSH-1 legado** con aviso de protocolo obsoleto). Terminal interactiva real basada en **xterm.js** (colores ANSI, `vim`, `htop`, copiar/pegar con clic derecho o `Ctrl+Shift+C`/`V`, redimensionamiento dinámico PTY) usando **SSH.NET** sin dependencias externas.
  - Para **RDP**: escritorio remoto **embebido en pestañas** nativo de Windows (`mstscax` ActiveX vía `AxHost` con fallback automático entre versiones 10/9/8/7), ajuste inteligente de pantalla (*Smart Sizing*), pantalla completa y botón para abrir en `mstsc.exe` externo cuando lo necesites.
- **Múltiples sesiones simultáneas**: abrí varios servidores SSH y RDP al mismo tiempo (incluso varias instancias del mismo equipo). Todas las sesiones permanecen vivas e instantáneas al cambiar de pestaña.
- **Modo Guake desplegable**:
  - Se oculta y despliega suavemente desde el borde superior del monitor donde está el cursor.
  - Atajo global configurable (**`F12`** por defecto; también podés usar `Ctrl+~`, `Alt+Space`, etc.).
  - Opción de **ocultar automáticamente al perder el foco** y botón **Fijar** para mantenerla visible.
  - Control de altura, ancho, opacidad y barra inferior para ocultar rápidamente.
  - Vive en la **bandeja del sistema** (clic derecho para mostrar/ocultar, nueva conexión, configuración o salir).
- **100% Portable**:
  - Ejecutable autocontenido de un solo archivo (`SSHminator.exe`): no requiere instalación ni tener .NET instalado.
  - Guarda carpetas, servidores y configuración en la subcarpeta `./data/` junto al ejecutable (si la carpeta es de solo lectura, usa `%LOCALAPPDATA%\SSHminator` como respaldo).
  - Cifrado de contraseñas con **Windows DPAPI** por usuario (activable/desactivable en Configuración) y **exportación/importación JSON**.

## Descargar el ejecutable portable

Cada vez que se sube un cambio a `main`, **GitHub Actions** compila automáticamente la versión portable de Windows x64:

1. Ir a la pestaña **Actions** en este repositorio.
2. Abrir la ejecución más reciente de **Build Portable Windows Executable**.
3. Descargar el artefacto **`SSHminator-win-x64-portable`** (incluye `SSHminator.exe`, carpeta `data/` y guía rápida) o **`SSHminator-exe`**.

> **Requisitos en Windows:** Windows 10 o Windows 11 (x64). En Windows 11 **Microsoft Edge WebView2 Runtime** ya viene preinstalado; en Windows 10 instalá *WebView2 Runtime (Evergreen)* si aún no lo tenés.

## Compilar desde el código fuente

```powershell
# Ejecutar pruebas unitarias del núcleo (Linux o Windows)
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

## Estructura del proyecto

- `src/SSHminator.Core`: Modelos, validación, gestión de árbol de carpetas, almacenamiento JSON atómico, abstracción de cifrado y motor `SshSession` (`SSH.NET`).
- `src/SSHminator.App`: Aplicación nativa de Windows (`.NET 8` WPF + WinForms Host para bandeja y RDP embebido + WebView2 con `xterm.js` offline embebido + controlador Guake + atajo global Win32).
- `tests/SSHminator.Core.Tests`: Pruebas unitarias xUnit.
- `.github/workflows/build-windows.yml`: Pipeline de integración continua y publicación portable.

## Firma digital y Windows SmartScreen

Si al ejecutar `SSHminator.exe` recién descargado aparece **"Windows protegió su PC" (SmartScreen)**, es porque el binario aún no está firmado con un certificado de firma de código (*Code Signing*) confiable para tu equipo:

- **Uso inmediato en tu PC**: hacé clic en **Más información → Ejecutar de todas formas**, o desbloqueá el archivo antes de ejecutarlo con clic derecho → **Propiedades → Desbloquear**, o desde PowerShell:
  ```powershell
  Unblock-File .\SSHminator.exe
  ```
- **Firma automática en GitHub Actions**: el workflow [`.github/workflows/build-windows.yml`](.github/workflows/build-windows.yml) firma automáticamente `SSHminator.exe` con `signtool.exe` (SHA-256 + timestamp) si configurás estos dos *Secrets* en **Settings → Secrets and variables → Actions**:
  - `WINDOWS_CERT_PFX_BASE64`: certificado `.pfx` (de una CA pública, **SignPath.io**, **Certum Open Source**, o la **CA interna de Active Directory** de tu empresa) codificado en Base64 (`[Convert]::ToBase64String([IO.File]::ReadAllBytes("cert.pfx"))`).
  - `WINDOWS_CERT_PASSWORD`: contraseña del `.pfx`.

## Nota de seguridad

- **SSH-1**: está obsoleto e inseguro. `SSH.NET` y `OpenSSH` modernos negocian únicamente **SSH-2**; podés seleccionar SSH-1 en el perfil para conservarlo como referencia heredada con un aviso explícito.
- **DPAPI**: por defecto las contraseñas se cifran con Windows DPAPI (`CurrentUser`). Si movés la carpeta portable a otra PC o usuario de Windows, la aplicación te avisará de forma segura para que vuelvas a ingresarlas.
