# Política de seguridad

## Versiones compatibles

Solo la última versión estable de la rama `1.x` recibe correcciones de seguridad.

| Versión | Compatible |
|---|---|
| 1.0.x   | ✅ Sí |
| < 1.0   | ❌ No (versiones de desarrollo) |

## Cómo reportar una vulnerabilidad

**No abras un issue público** para reportar un problema de seguridad.

Usa una de estas vías:

1. **Reporte privado de GitHub (recomendado):** en la pestaña **Security → Advisories → Report a vulnerability** del repositorio.
2. **Correo:** escribe a `jmarc1499@gmail.com` con el asunto `[DNS Easy Switchit][Seguridad]`.

Incluye, si puedes:

- Una descripción del problema y su impacto.
- Pasos para reproducirlo.
- La versión de la aplicación y la versión de Windows.
- Una prueba de concepto o capturas (sin datos personales o de red sensibles).

### Tiempos de respuesta esperados

- Acuse de recibo: en un plazo aproximado de **72 horas**.
- Evaluación inicial y severidad: en aproximadamente **7 días**.
- Corrección y publicación de una versión parche: según la complejidad, normalmente antes de **30 días** para problemas críticos.

Te pedimos dar un margen razonable para investigar y corregir antes de revelar públicamente cualquier detalle.

## Qué hace la aplicación (y qué no)

- Modifica la configuración DNS mediante `netsh` y cmdlets de PowerShell, siempre con elevación UAC y con una copia previa.
- Ejecuta consultas DNS UDP solo cuando el usuario pulsa **Probar servidores**.
- No recopila ni envía datos de navegación, contraseñas o identificadores del equipo a servidores del autor.
- Guarda localmente, en `%LOCALAPPDATA%\DnsEasySwitchit`, la copia DNS (`backups.json`) y el registro de diagnóstico (`logs\app.log`).

## Medidas de seguridad implementadas

- Validación estricta de direcciones IP antes de construir y ejecutar scripts.
- Rutas absolutas del sistema para `netsh.exe` y `powershell.exe`.
- PowerShell con `-NoProfile -NonInteractive` y `PSModulePath` restringido a módulos del sistema.
- Escape de comillas y paso de argumentos como lista para evitar inyección de comandos.
- Copias de seguridad con límites de tamaño, entradas y profundidad JSON, y escritura atómica.
- Manejo global de excepciones y registro local de errores.

## Verificación de descargas

Cada release publica un archivo `...-checksums.txt` con hashes SHA-256. Verifica el archivo descargado con:

```powershell
Get-FileHash .\DnsEasySwitchit-1.0.0-win-x64.zip -Algorithm SHA256
```
