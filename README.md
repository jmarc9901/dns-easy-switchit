# DNS Easy Switchit

Aplicación de escritorio para Windows hecha en .NET 8 (WPF). Sirve para cambiar el DNS de la PC, probar qué servidores DNS responden más rápido y volver a la configuración anterior o al DNS automático de la red.

## Clonar el repositorio

```bash
git clone https://github.com/jmarc9901/dns-easy-switchit.git
cd dns-easy-switchit
```

## Funciones

- **Configuración por adaptador:** muestra las conexiones activas y el DNS IPv4/IPv6 actual de cada una.
- **Perfiles rápidos:** Cloudflare, Google, Quad9, OpenDNS, AdGuard y DNS.SB, con IPv4 e IPv6.
- **DNS personalizado:** acepta hasta 2 servidores IPv4 y 2 IPv6. Si dejas IPv6 vacío, IPv6 no se cambia.
- **Restaurar:** guarda una copia del DNS anterior antes de cada cambio. Puedes volver a esa copia o usar el DNS automático (DHCP) de Windows.
- **Buscar DNS:** mide la latencia de los perfiles públicos, del DNS actual, de la puerta de enlace y, si lo activas, de los equipos de tu red local (/24). El botón «Usar» aplica el servidor elegido.
- **Reversión automática:** si un cambio falla a medias, intenta restaurar la configuración que había antes.

## Créditos

- **Desarrollador:** Juan Marcos Bravo Medina - JMarc
- **Hecho en Santiago de Cuba**

## Requisitos

- Windows 10 u 11.
- .NET 8 SDK para compilar; .NET 8 Desktop Runtime para ejecutar.
- La app pide permisos de administrador al abrirse (UAC), porque Windows los exige para modificar el DNS.

## Compilar y ejecutar

```bash
dotnet build DnsEasySwitchit.sln -c Release
dotnet run --project src/DnsEasySwitchit/DnsEasySwitchit.csproj -c Release
```

También puedes abrir directamente el ejecutable generado:

```text
src/DnsEasySwitchit/bin/Release/net8.0-windows/DnsEasySwitchit.exe
```

## Uso

1. Acepta el aviso de permisos de administrador.
2. En **Configuración**, elige el adaptador de red.
3. Selecciona un perfil o escribe servidores propios y pulsa **Aplicar DNS**.
4. Para deshacer, usa **Restaurar configuración anterior** o **Usar DNS automático (DHCP)**.
5. En **Buscar DNS**, elige el adaptador de destino y pulsa **Probar servidores**. El botón **Usar** de cada fila aplica ese DNS.

## Copia de seguridad

La copia del DNS anterior se guarda por adaptador en:

```text
%LOCALAPPDATA%\DnsEasySwitchit\backups.json
```

Solo hay una copia por adaptador: siempre corresponde al estado previo al último cambio. Al restaurarla correctamente, la copia se elimina.

## Notas

- Los cambios se aplican con `netsh interface ipv4/ipv6 set dnsservers` y se leen con los cmdlets `NetAdapter` y `DnsClientServerAddress` de PowerShell.
- Solo se muestran adaptadores activos.
- El escaneo de la red local prueba direcciones privadas /24 (máximo 3 subredes) y solo muestra los equipos que contestan como DNS.
- Si la red bloquea el puerto UDP 53, los servidores públicos aparecerán como «Sin respuesta».
