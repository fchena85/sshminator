# Guía de Contribución

¡Gracias por tu interés en contribuir al proyecto!

## Requisitos de desarrollo

- **.NET 8 SDK** (`8.0.x`)
- **Windows 10 / 11 (x64)** para compilar y probar la interfaz WPF/WinForms (`SSHminator.App`).
- Linux o Windows para compilar y ejecutar las pruebas del núcleo (`SSHminator.Core` y `SSHminator.Core.Tests`).

## Flujo recomendado

1. Hacé un **Fork** del repositorio y creá una rama descriptiva (`feat/mi-mejora` o `fix/mi-correccion`).
2. Ejecutá las pruebas unitarias antes de abrir un Pull Request:
   ```bash
   dotnet test tests/SSHminator.Core.Tests/SSHminator.Core.Tests.csproj -c Release
   ```
3. Si agregás lógica independiente de la UI (modelos, validadores, parsing, SFTP, SSH), ubicala en `src/SSHminator.Core` con pruebas unitarias en `tests/SSHminator.Core.Tests`.
4. Nunca incluyas archivos de `data/`, IPs reales, contraseñas ni certificados privados en tus commits.
