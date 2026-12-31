<div align="center">

<img src="src/DnsEasySwitchit/Assets/app.ico" alt="DNS Easy Switchit" width="96" height="96" />

# DNS Easy Switchit

### Controla, mide y restaura el DNS de tu PC en Windows, sin consola y sin sorpresas.

[![Release](https://img.shields.io/github/v/release/jmarc9901/dns-easy-switchit?display_name=tag&label=release&color=2ea44f)](https://github.com/jmarc9901/dns-easy-switchit/releases/latest)
[![CI](https://github.com/jmarc9901/dns-easy-switchit/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/jmarc9901/dns-easy-switchit/actions/workflows/ci.yml)
[![Licencia: MIT](https://img.shields.io/github/license/jmarc9901/dns-easy-switchit?color=blue)](LICENSE)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=.net&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white)](https://www.microsoft.com/windows)
[![Descargas](https://img.shields.io/github/downloads/jmarc9901/dns-easy-switchit/total?label=descargas)](https://github.com/jmarc9901/dns-easy-switchit/releases)

[**Descargar la última versión**](https://github.com/jmarc9901/dns-easy-switchit/releases/latest) ·
[Ver capturas](#capturas) ·
[Guía de uso](#uso) ·
[Compilar desde el código](#compilar-y-probar) ·
[Contribuir](CONTRIBUTING.md)

</div>

---

**DNS Easy Switchit** es una aplicación de escritorio gratuita y de código abierto para Windows que te permite cambiar los servidores DNS de cada adaptador de red, comparar la latencia real de los DNS públicos y de tu red local, y volver siempre a tu configuración anterior o al DNS automático (DHCP) con un clic.

Toda la operación es **local, transparente y reversible**: no envía datos a ningún servidor propio, guarda una copia del DNS antes de cada cambio e intenta revertirlo automáticamente si algo falla a medias.

## Capturas

| Configuración por adaptador | Búsqueda y medición de latencia |
|:---:|:---:|
| [![Configuración](docs/screenshots/configuracion.png)](docs/screenshots/configuracion.png) | [![Buscar DNS](docs/screenshots/buscar-dns.png)](docs/screenshots/buscar-dns.png) |

## Funciones

- **Configuración por adaptador:** muestra las conexiones de red activas y el DNS IPv4/IPv6 actual de cada una, con su modo (DHCP o manual).
- **Perfiles rápidos:** Cloudflare, Google, Quad9, OpenDNS, AdGuard y DNS.SB, con sus direcciones IPv4 e IPv6.
- **DNS personalizado:** acepta hasta 2 servidores IPv4 y 2 IPv6 con validación estricta de formato. Si dejas IPv6 vacío, esa familia no se toca.
- **Medición de latencia real:** envía consultas DNS UDP y mide el tiempo de respuesta de los perfiles públicos, del DNS actual, de la puerta de enlace y, opcionalmente, de los equipos de tu red local (/24). Ordena los resultados por menor latencia y permite aplicar cualquiera con el botón **Usar**.
- **Copia de seguridad y restauración:** guarda el estado DNS previo por adaptador en `%LOCALAPPDATA%\DnsEasySwitchit\backups.json`. Puedes restaurar esa copia o volver al DNS automático (DHCP).
- **Reversión automática:** si un cambio falla después de haber modificado parte de la configuración, la app intenta restaurar el estado anterior.
- **Registro de diagnóstico:** guarda errores y eventos en `%LOCALAPPDATA%\DnsEasySwitchit\logs\app.log` para facilitar el soporte.
- **Sin telemetría ni servicios en la nube:** la app no se comunica con ningún servidor del autor; las únicas consultas DNS son las que tú inicias con el botón de prueba.

## Descarga e instalación

Entra en la [página de releases](https://github.com/jmarc9901/dns-easy-switchit/releases/latest) y elige uno de los archivos:

| Archivo | Para quién es | Requisito |
|---|---|---|
| `DnsEasySwitchit-<versión>-win-x64.zip` | **Recomendado.** Ejecutable único autocontenido, no necesita instalar .NET. | Windows 10/11 x64 |
| `DnsEasySwitchit-<versión>-win-x64-framework-dependent.zip` | Paquete ligero para quien ya tiene el **.NET 8 Desktop Runtime**. | [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) |
| `DnsEasySwitchit-<versión>-checksums.txt` | Hashes SHA-256 para verificar la descarga. | — |

### Pasos

1. Descarga el `.zip` y verifica su hash (opcional pero recomendado):

   ```powershell
   Get-FileHash .\DnsEasySwitchit-1.0.0-win-x64.zip -Algorithm SHA256
   ```

   Compara el resultado con el archivo `...-checksums.txt`.
2. Extrae el contenido en una carpeta de tu elección.
3. Ejecuta `DnsEasySwitchit.exe` y acepta el aviso de **Control de cuentas de usuario (UAC)**.

> **Aviso de SmartScreen:** al no contar con un certificado de código de pago, Windows puede mostrar «Windows protegió tu PC». Es normal en software open source nuevo. Pulsa **Más información → Ejecutar de todos modos**. Puedes revisar y compilar el código tú mismo siguiendo las instrucciones más abajo.

La app **requiere permisos de administrador** porque Windows solo permite modificar la configuración DNS a procesos elevados.

## Uso

1. Acepta el aviso de UAC al abrir la aplicación.
2. En la pestaña **Configuración**, elige el adaptador de red.
3. Selecciona un perfil rápido o escribe tus propios servidores y pulsa **Aplicar DNS**.
4. Para deshacer un cambio, usa **Restaurar configuración anterior** o **Usar DNS automático (DHCP)**.
5. En la pestaña **Buscar DNS**, elige el adaptador de destino, activa o no el escaneo local y pulsa **Probar servidores**. El botón **Usar** de cada fila aplica ese DNS.

### Copia de seguridad

La copia del DNS anterior se guarda por adaptador en:

```text
%LOCALAPPDATA%\DnsEasySwitchit\backups.json
```

Solo existe una copia por adaptador: corresponde al estado previo al último cambio. Al restaurarla correctamente, la copia se elimina. El archivo está limitado en tamaño y número de entradas, y se escribe de forma atómica (archivo temporal + reemplazo).

## Seguridad

- Las direcciones DNS se **validan y normalizan antes de llegar a PowerShell/netsh**, incluidas las restauraciones desde copias, lo que evita inyección de comandos y direcciones ambiguas.
- El ejecutable de `netsh.exe` y `powershell.exe` se invoca por **ruta absoluta del sistema** y el proceso de PowerShell se lanza con `-NoProfile -NonInteractive -ExecutionPolicy Bypass` y un `PSModulePath` limitado a los módulos del sistema.
- Los argumentos se pasan como lista (sin concatenar cadenas de shell) y las comillas se escapan.
- La app no almacena contraseñas ni credenciales.

Para reportar una vulnerabilidad, consulta [SECURITY.md](SECURITY.md).

## Compilar y probar

Requisitos: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) y Windows 10/11.

```powershell
# Compilar en Release
dotnet build DnsEasySwitchit.sln -c Release

# Ejecutar la app
dotnet run --project src/DnsEasySwitchit/DnsEasySwitchit.csproj -c Release

# Ejecutar todas las pruebas (unitarias + integración de solo lectura)
dotnet test DnsEasySwitchit.sln -c Release

# Solo pruebas unitarias deterministas (las que ejecuta CI)
dotnet test DnsEasySwitchit.sln -c Release --filter "Category!=Integration"
```

Las pruebas de integración leen adaptadores reales y lanzan consultas DNS de solo lectura; **nunca modifican la configuración**.

### Publicar tus propios binarios

```powershell
# Autocontenido, un solo exe (~70 MB)
dotnet publish src/DnsEasySwitchit/DnsEasySwitchit.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o artifacts/selfcontained

# Dependiente del runtime instalado (peso mínimo)
dotnet publish src/DnsEasySwitchit/DnsEasySwitchit.csproj -c Release `
  --self-contained false -o artifacts/framework-dependent
```

## Estructura del proyecto

```text
dns-easy-switchit/
├─ src/DnsEasySwitchit/          # Aplicación WPF (.NET 8)
│  ├─ Models/                    # Modelos de datos y DTO
│  ├─ Services/                  # DNS, sondeo, copias, registro y PowerShell
│  ├─ Themes/                    # Estilos XAML
│  ├─ Assets/                    # Icono
│  ├─ MainWindow.xaml(.cs)       # Interfaz y lógica de interacción
│  └─ App.xaml(.cs)              # Arranque, instancia única y errores globales
├─ tests/DnsEasySwitchit.Tests/  # Pruebas xUnit (unitarias e integración)
├─ scripts/                      # Automatización de capturas de pantalla
├─ docs/screenshots/             # Capturas del producto
└─ .github/                      # CI, release, plantillas y dependabot
```

## Cómo contribuir

Las contribuciones son bienvenidas. Lee [CONTRIBUTING.md](CONTRIBUTING.md) para conocer el flujo de ramas, el estilo de código y el proceso de pull requests. Al participar aceptas el [Código de Conducta](CODE_OF_CONDUCT.md).

## Changelog

Consulta los cambios de cada versión en [CHANGELOG.md](CHANGELOG.md) y en la sección de [releases](https://github.com/jmarc9901/dns-easy-switchit/releases).

## Créditos

- **Desarrollador:** Juan Marcos Bravo Medina — **JMarc**
- **Hecho en Santiago de Cuba** 🇨🇺
- Licencia [MIT](LICENSE).
