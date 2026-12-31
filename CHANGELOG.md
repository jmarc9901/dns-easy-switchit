# Changelog

Todos los cambios notables de este proyecto se documentan aquí.

El formato se basa en [Keep a Changelog](https://keepachangelog.com/es/1.1.0/)
y el proyecto sigue [Versionado Semántico](https://semver.org/lang/es/).

## [1.0.0] - 2026-12-31

Primera versión pública estable de **DNS Easy Switchit**.

### Añadido

- Interfaz WPF en español con dos vistas: **Configuración** y **Buscar DNS**.
- Listado de adaptadores de red activos con DNS IPv4/IPv6 actual y modo (DHCP/manual).
- Seis perfiles DNS preconfigurados: Cloudflare, Google, Quad9, OpenDNS, AdGuard y DNS.SB.
- Configuración DNS personalizada (hasta 2 IPv4 y 2 IPv6) con validación en vivo.
- Medición de latencia mediante consultas DNS UDP directas, con escaneo opcional de la red local /24 (máximo 3 subredes).
- Botón **Usar** para aplicar directamente un servidor medido.
- Copia de seguridad del estado DNS previo por adaptador y restauración con un clic.
- Restauración automática (rollback) si un cambio falla a medias.
- Modo **DNS automático (DHCP)** para IPv4 e IPv6.
- Registro de diagnóstico rotativo en `%LOCALAPPDATA%\DnsEasySwitchit\logs\app.log`.
- Control de instancia única y manejo global de excepciones con aviso al usuario.
- Suite de pruebas xUnit con 61 pruebas unitarias y de integración de solo lectura.
- Canal de integración continua y publicación automatizada de releases con artefactos autocontenidos y dependientes del runtime.
- Documentación de contribución, seguridad, código de conducta y plantillas de incidencias y pull requests.

### Seguridad

- Validación estricta de direcciones IP (IPv4 de cuatro octetos, sin formas abreviadas ni ceros a la izquierda ambiguos) antes de invocar a PowerShell/netsh, también en restauraciones desde copias.
- Ejecución de `netsh.exe` y `powershell.exe` mediante rutas absolutas del sistema.
- PowerShell lanzado con `-NoProfile -NonInteractive -ExecutionPolicy Bypass` y `PSModulePath` limitado a los módulos del sistema.
- Construcción de scripts con argumentos como lista y escape de comillas para evitar inyección.
- Copias de seguridad con límite de tamaño (1 MiB), máximo de entradas (256), profundidad JSON limitada y escritura atómica.

[1.0.0]: https://github.com/jmarc9901/dns-easy-switchit/releases/tag/v1.0.0
