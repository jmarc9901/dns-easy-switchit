# Guía de contribución

Gracias por interesarte en **DNS Easy Switchit**. Este documento describe cómo preparar el entorno, compilar, probar y enviar cambios.

## Código de conducta

Al participar aceptas el [Código de Conducta](CODE_OF_CONDUCT.md). Trata a las personas con respeto.

## Antes de empezar

- Necesitas **Windows 10/11** y el **.NET 8 SDK**.
- El proyecto es una aplicación WPF (`net8.0-windows`); no compila ni ejecuta la UI en Linux/macOS, aunque el código de servicios es mayormente portable.
- La app pide administrador para aplicar DNS, pero las pruebas automatizadas **nunca modifican la configuración**: las pruebas de integración solo leen adaptadores y lanzan consultas DNS.

## Flujo de trabajo

1. Haz un fork del repositorio y clónalo.
2. Crea una rama descriptiva desde `main`:

   ```powershell
   git checkout -b feat/mi-mejora
   # o fix/lo-que-corrijas, docs/algo, test/algo
   ```

3. Haz cambios pequeños y coherentes.
4. Compila y ejecuta las pruebas:

   ```powershell
   dotnet build DnsEasySwitchit.sln -c Release
   dotnet test DnsEasySwitchit.sln -c Release
   ```

5. Confirma con mensajes claros. Recomendamos [Conventional Commits](https://www.conventionalcommits.org/es/v1.0.0/):

   ```text
   feat: añadir soporte para otro proveedor DNS
   fix: evitar duplicar servidores IPv6 en la restauración
   test: cubrir el límite de subredes del escaneo
   docs: actualizar la guía de instalación
   ```

6. Sube tu rama y abre un **pull request** contra `main`, completando la plantilla.

## Pruebas

El proyecto de pruebas está en `tests/DnsEasySwitchit.Tests` y usa xUnit.

- **Pruebas unitarias:** catálogo, validación de direcciones, copias de seguridad y construcción/orden de objetivos del sondeo. Son deterministas y no requieren red.
- **Pruebas de integración** (categoría `Integration`): ejecutan los cmdlets reales de PowerShell y consultas DNS de solo lectura. Pueden depender de la red y del equipo.

```powershell
# Solo pruebas unitarias (las que debe pasar CI de forma estable)
dotnet test DnsEasySwitchit.sln -c Release --filter "Category!=Integration"

# Incluir integración en tu máquina
dotnet test DnsEasySwitchit.sln -c Release
```

Añade pruebas para cualquier lógica nueva o corrección de errores cuando sea posible.

## Estilo de código

- C# con *nullable reference types* habilitado y advertencias como errores en la medida de lo posible.
- Sigue el estilo del código existente: nombres en español para la interfaz y los mensajes al usuario; nombres de tipos y miembros en inglés.
- Los textos visibles para la persona usuaria están en **español**.
- No introduzcas dependencias NuGet innecesarias; la app se mantiene intencionalmente ligera.
- No agregues telemetría, analíticas ni llamadas de red distintas a las consultas DNS iniciadas por el usuario.

## Seguridad

No abras *issues* públicos para vulnerabilidades. Sigue el proceso de [SECURITY.md](SECURITY.md).

## Capturas de pantalla

Las imágenes de `docs/screenshots` se generan con `scripts/capture-screenshots.ps1` mediante UI Automation. El script solo navega por la interfaz y ejecuta la prueba de latencia; **nunca aplica cambios de DNS**. Para regenerarlas:

```powershell
# Desde una PowerShell elevada (la app requiere administrador)
powershell -ExecutionPolicy Bypass -File .\scripts\capture-screenshots.ps1
```

## Revisiones y fusión

- `main` está protegida: los cambios entran mediante pull request con comprobaciones de CI en verde.
- La persona mantenedora puede solicitar ajustes antes de fusionar.
- Las versiones se etiquetan como `vX.Y.Z` y el workflow de release publica los artefactos automáticamente.
