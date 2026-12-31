<#
.SYNOPSIS
    Captura capturas de pantalla reales de DNS Easy Switchit mediante UI Automation.

.DESCRIPTION
    Inicia el ejecutable Release, espera a que la ventana cargue los adaptadores,
    captura la pestaña de Configuración, cambia a «Buscar DNS», ejecuta las pruebas
    de latencia y captura esa pestaña. No aplica ni modifica ninguna configuración DNS:
    solo interactúa con la navegación y el botón de prueba.

    Pensado para ejecutarse elevado (el manifiesto de la app pide administrador):
        Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-File','scripts\capture-screenshots.ps1'

    Genera un archivo capture-result.json en la carpeta de capturas con el resultado.
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$OutputDir = ""
)

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
if (-not $OutputDir) {
    $OutputDir = Join-Path $repoRoot "docs\screenshots"
}
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$logPath = Join-Path $OutputDir "capture.log"
$markerPath = Join-Path $OutputDir "capture-result.json"
Start-Transcript -Path $logPath -Force | Out-Null

$result = [ordered]@{
    ok          = $false
    startedAt   = (Get-Date).ToString("o")
    configImage = $null
    searchImage = $null
    error       = $null
}

function Write-Marker {
    param($Result)
    $Result.finishedAt = (Get-Date).ToString("o")
    $Result | ConvertTo-Json -Depth 4 | Set-Content -Path $markerPath -Encoding UTF8
}

try {
    Add-Type -AssemblyName UIAutomationClient
    Add-Type -AssemblyName UIAutomationTypes
    Add-Type -AssemblyName System.Drawing

    Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class NativeCapture {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT rect, int size);
}
"@
    [NativeCapture]::SetProcessDPIAware() | Out-Null

    $exePath = Join-Path $repoRoot "src\DnsEasySwitchit\bin\$Configuration\net8.0-windows\DnsEasySwitchit.exe"
    if (-not (Test-Path $exePath)) {
        throw "No se encontró el ejecutable: $exePath. Compila en $Configuration primero."
    }

    Write-Host "Iniciando $exePath"
    $process = Start-Process -FilePath $exePath -PassThru

    $deadline = (Get-Date).AddSeconds(60)
    $window = $null
    while ((Get-Date) -lt $deadline) {
        $process.Refresh()
        if ($process.MainWindowHandle -ne [IntPtr]::Zero) {
            $window = [System.Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
            if ($window) { break }
        }
        Start-Sleep -Milliseconds 500
    }

    if (-not $window) {
        throw "La ventana principal no apareció en 60 segundos."
    }

    Write-Host "Ventana encontrada: $($window.Current.Name)"

    function Find-Element {
        param(
            [Parameter(Mandatory = $true)] $Root,
            [Parameter(Mandatory = $true)] [string] $AutomationId,
            [int] $TimeoutMs = 20000
        )

        $condition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::AutomationIdProperty,
            $AutomationId)

        $end = (Get-Date).AddMilliseconds($TimeoutMs)
        while ((Get-Date) -lt $end) {
            $element = $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
            if ($element) { return $element }
            Start-Sleep -Milliseconds 300
        }
        return $null
    }

    function Wait-ForListItems {
        param([Parameter(Mandatory = $true)] $List, [int] $TimeoutMs = 30000)

        $itemCondition = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::ListItem)

        $end = (Get-Date).AddMilliseconds($TimeoutMs)
        while ((Get-Date) -lt $end) {
            $items = $List.FindAll([System.Windows.Automation.TreeScope]::Descendants, $itemCondition)
            if ($items.Count -gt 0) { return $items.Count }
            Start-Sleep -Milliseconds 400
        }
        return 0
    }

    function Get-CaptureRectangle {
        param(
            [Parameter(Mandatory = $true)] $Element,
            [Parameter(Mandatory = $true)] [IntPtr] $HWnd
        )

        # DWMWA_EXTENDED_FRAME_BOUNDS = 9: el marco visible real, sin los bordes
        # invisibles de redimensionado de Windows 11 que dejan ver ventanas detrás.
        $frame = New-Object NativeCapture+RECT
        $frameSize = [System.Runtime.InteropServices.Marshal]::SizeOf($frame)
        $hr = [NativeCapture]::DwmGetWindowAttribute($HWnd, 9, [ref]$frame, $frameSize)

        if ($hr -eq 0 -and $frame.Right -gt $frame.Left -and $frame.Bottom -gt $frame.Top) {
            return [pscustomobject]@{
                X      = $frame.Left
                Y      = $frame.Top
                Width  = $frame.Right - $frame.Left
                Height = $frame.Bottom - $frame.Top
            }
        }

        $rect = $Element.Current.BoundingRectangle
        return [pscustomobject]@{
            X      = [int][Math]::Round($rect.X)
            Y      = [int][Math]::Round($rect.Y)
            Width  = [int][Math]::Ceiling($rect.Width)
            Height = [int][Math]::Ceiling($rect.Height)
        }
    }

    function Capture-Element {
        param(
            [Parameter(Mandatory = $true)] $Element,
            [Parameter(Mandatory = $true)] [IntPtr] $HWnd,
            [Parameter(Mandatory = $true)] [string] $Path
        )

        $rect = Get-CaptureRectangle -Element $Element -HWnd $HWnd
        $width = [int]$rect.Width
        $height = [int]$rect.Height

        if ($width -le 0 -or $height -le 0) {
            throw "El rectángulo de la ventana no es válido ($width x $height)."
        }

        $bitmap = New-Object System.Drawing.Bitmap $width, $height
        try {
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try {
                $graphics.CopyFromScreen(
                    [int]$rect.X,
                    [int]$rect.Y,
                    0, 0,
                    (New-Object System.Drawing.Size $width, $height))
            }
            finally {
                $graphics.Dispose()
            }
            $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally {
            $bitmap.Dispose()
        }

        Write-Host "Captura guardada: $Path ($width x $height en $($rect.X),$($rect.Y))"
    }

    # Asegura primer plano y estado normal.
    $windowPattern = $null
    if ($window.TryGetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern, [ref]$windowPattern)) {
        if ($windowPattern.Current.WindowVisualState -ne [System.Windows.Automation.WindowVisualState]::Normal) {
            $windowPattern.SetWindowVisualState([System.Windows.Automation.WindowVisualState]::Normal)
        }
    }
    [NativeCapture]::ShowWindow($process.MainWindowHandle, 9) | Out-Null  # SW_RESTORE
    [NativeCapture]::SetForegroundWindow($process.MainWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 800

    # 1) Pestaña Configuración: esperar adaptadores y cerrar cualquier aviso.
    $adaptersList = Find-Element -Root $window -AutomationId "AdaptersList"
    if (-not $adaptersList) { throw "No se encontró la lista de adaptadores." }
    $count = Wait-ForListItems -List $adaptersList
    Write-Host "Adaptadores detectados en la UI: $count"
    Start-Sleep -Seconds 2

    $closeButton = Find-Element -Root $window -AutomationId "InfoCloseButton" -TimeoutMs 1500
    if ($closeButton) {
        try {
            $invoke = $closeButton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
            $invoke.Invoke()
            Start-Sleep -Milliseconds 500
        }
        catch {
            Write-Host "No se pudo cerrar el aviso: $($_.Exception.Message)"
        }
    }

    # Elegir el perfil Cloudflare (solo rellena los campos; no aplica nada) para
    # que la captura muestre el flujo principal con datos de ejemplo.
    $cloudflare = Find-Element -Root $window -AutomationId "PresetCloudflare" -TimeoutMs 5000
    if ($cloudflare) {
        try {
            $presetSelect = $cloudflare.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
            $presetSelect.Select()
            Start-Sleep -Milliseconds 700
        }
        catch {
            Write-Host "No se pudo seleccionar el perfil Cloudflare: $($_.Exception.Message)"
        }
    }

    [NativeCapture]::SetForegroundWindow($process.MainWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 600

    $configPath = Join-Path $OutputDir "configuracion.png"
    Capture-Element -Element $window -HWnd $process.MainWindowHandle -Path $configPath
    $result.configImage = $configPath

    # 2) Pestaña Buscar DNS.
    $navSearch = Find-Element -Root $window -AutomationId "NavSearch"
    if (-not $navSearch) { throw "No se encontró la pestaña Buscar DNS." }
    $selectPattern = $navSearch.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
    $selectPattern.Select()
    Start-Sleep -Seconds 1

    # Desactivar el escaneo /24 para una captura rápida y determinista.
    $scanCheck = Find-Element -Root $window -AutomationId "SearchScanCheck"
    if ($scanCheck) {
        $toggle = $scanCheck.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
        if ($toggle.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On) {
            $toggle.Toggle()
            Start-Sleep -Milliseconds 400
        }
    }

    $searchButton = Find-Element -Root $window -AutomationId "SearchButton"
    if (-not $searchButton) { throw "No se encontró el botón Probar servidores." }

    $dataItemCondition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::DataItem)

    $rows = 0
    $badge = ""

    # Reintenta la prueba si una ráfaga de red transitoria deja todas las fuentes
    # como «Sin respuesta»; así la captura refleja el funcionamiento real.
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        Write-Host "Prueba de DNS (intento $attempt)..."

        # El botón puede quedar deshabilitado si el intento anterior aún termina.
        $preDeadline = (Get-Date).AddSeconds(30)
        while ((Get-Date) -lt $preDeadline -and -not $searchButton.Current.IsEnabled) {
            Start-Sleep -Milliseconds 400
        }

        $searchInvoke = $searchButton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
        $searchInvoke.Invoke()

        # La tabla está colapsada hasta que llegan los resultados: hay que
        # buscarla (y sus filas) dentro del bucle de espera.
        $rows = 0
        $searchDeadline = (Get-Date).AddSeconds(120)
        while ((Get-Date) -lt $searchDeadline) {
            $grid = Find-Element -Root $window -AutomationId "SearchGrid" -TimeoutMs 1000
            if ($grid) {
                $rowElements = $grid.FindAll([System.Windows.Automation.TreeScope]::Descendants, $dataItemCondition)
                $rows = $rowElements.Count
                if ($rows -ge 6) { break }
            }
            Start-Sleep -Milliseconds 700
        }

        # Esperar a que el botón vuelva a estar habilitado (fin del sondeo).
        $buttonDeadline = (Get-Date).AddSeconds(30)
        while ((Get-Date) -lt $buttonDeadline -and -not $searchButton.Current.IsEnabled) {
            Start-Sleep -Milliseconds 500
        }
        Start-Sleep -Seconds 2

        $badgeElement = Find-Element -Root $window -AutomationId "ResultCountText" -TimeoutMs 3000
        if ($badgeElement) {
            $badge = $badgeElement.Current.Name
        }
        Write-Host "Intento $attempt -> filas: $rows; distintivo: '$badge'"

        if ($rows -ge 1 -and $badge -notmatch '^\s*0\s+de\s') {
            break
        }

        if ($attempt -lt 3) { Start-Sleep -Seconds 2 }
    }

    if ($rows -lt 1) { throw "La prueba de DNS no produjo resultados a tiempo." }

    [NativeCapture]::SetForegroundWindow($process.MainWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 600

    $searchPath = Join-Path $OutputDir "buscar-dns.png"
    Capture-Element -Element $window -HWnd $process.MainWindowHandle -Path $searchPath
    $result.searchImage = $searchPath
    $result.ok = $true
}
catch {
    $result.error = $_.Exception.Message
    Write-Host "ERROR: $($_.Exception.Message)"
    Write-Host $_.ScriptStackTrace
}
finally {
    if ($process -and -not $process.HasExited) {
        try {
            $process.CloseMainWindow() | Out-Null
            if (-not $process.WaitForExit(5000)) {
                $process.Kill($true)
            }
        }
        catch {
            try { $process.Kill($true) } catch { }
        }
    }

    Write-Marker -Result $result
    Stop-Transcript | Out-Null
}

if (-not $result.ok) { exit 1 }
exit 0
