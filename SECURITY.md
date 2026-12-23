# Política de Seguridad / Security Policy

## Versiones soportadas

| Versión | Soporte de seguridad |
| ------- | -------------------- |
| `main` (última compilación) | :white_check_mark: Activo |
| Versiones anteriores | :x: Sin soporte |

## Cómo reportar una vulnerabilidad

Por favor, **no abras un issue público** para reportar vulnerabilidades de seguridad.

1. Usá la pestaña **Security → Advisories → Report a vulnerability** en este repositorio de GitHub para enviar un reporte privado.
2. Incluí una descripción clara, pasos para reproducir el problema y el impacto potencial.
3. Responderemos dentro de las 72 horas para coordinar la corrección y divulgación responsable.

## Modelo de seguridad de la aplicación

- **Almacenamiento de credenciales**: por defecto, las contraseñas guardadas se cifran con **Windows DPAPI** (`DataProtectionScope.CurrentUser` + entropía de aplicación) antes de escribirse en `./data/connections.json`. Si el usuario desactiva DPAPI en Configuración para portabilidad entre equipos, las contraseñas se codifican en Base64 (`plain:`), lo cual **no** constituye cifrado fuerte.
- **Credenciales opcionales**: es posible guardar perfiles SSH/RDP sin usuario ni contraseña y proveerlos de forma efímera al momento de conectar.
- **SSH-1**: el selector de SSH-1 se conserva únicamente como referencia de perfiles heredados con advertencia explícita; `SSH.NET` negocia exclusivamente **SSH-2**.
- **Visor de certificados**: analiza certificados X.509 localmente en memoria sin instalarlos en el almacén de confianza de Windows.
- **Modo portable (`./data/`)**: los archivos `connections.json`, `settings.json` y `error.log` están excluidos en `.gitignore` para evitar que se publiquen datos personales accidentalmente.
