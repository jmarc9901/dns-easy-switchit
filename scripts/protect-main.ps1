<#
.SYNOPSIS
    Aplica la política de protección de la rama principal en GitHub.

.DESCRIPTION
    Configura protección de rama en main:
      - Exige que la comprobación de CI (Compilar, probar y empaquetar) esté en verde.
      - Exige pull request (0 aprobaciones para un mantenedor en solitario).
      - Exige tener las conversaciones resueltas.
      - Prohíbe forzar pushes y borrar la rama.
      - Los administradores pueden omitir las reglas en una emergencia
        (enforce_admins = false).

    Requiere GitHub CLI autenticado con permiso de administración del repo.
    En repos privados esta API requiere GitHub Pro; en repos públicos es gratuita.

.PARAMETER Repository
    Repo con formato dueno/nombre. Por defecto el de este proyecto.

.EXAMPLE
    pwsh -File scripts/protect-main.ps1
#>
[CmdletBinding()]
param(
    [string]$Repository = "jmarc9901/dns-easy-switchit",
    [string]$Branch = "main",
    [string]$CiContext = "Compilar, probar y empaquetar (Windows)"
)

$ErrorActionPreference = "Stop"

$body = [ordered]@{
    required_status_checks = [ordered]@{
        strict   = $true
        contexts = @($CiContext)
    }
    enforce_admins = $false
    required_pull_request_reviews = [ordered]@{
        dismiss_stale_reviews           = $true
        require_code_owner_reviews      = $false
        required_approving_review_count = 0
    }
    restrictions                    = $null
    required_conversation_resolution = $true
    allow_force_pushes              = $false
    allow_deletions                 = $false
} | ConvertTo-Json -Depth 8

$tempFile = Join-Path $env:TEMP ("branch-protection-{0}.json" -f [guid]::NewGuid().ToString("N"))
try {
    # UTF-8 sin BOM: la API de GitHub rechaza un BOM al inicio del JSON.
    [System.IO.File]::WriteAllText(
        $tempFile,
        $body,
        (New-Object System.Text.UTF8Encoding($false)))

    Write-Host "Aplicando protección a $Repository/$Branch ..."
    gh api -X PUT "repos/$Repository/branches/$Branch/protection" --input $tempFile

    if ($LASTEXITCODE -ne 0) {
        throw "gh api terminó con código $LASTEXITCODE. Si el repo es privado, la protección de ramas requiere GitHub Pro (o hazlo público)."
    }

    Write-Host "Protección aplicada correctamente." -ForegroundColor Green

    Write-Host "Activando reporte privado de vulnerabilidades..."
    '{"enabled":true}' | gh api -X PUT "repos/$Repository/private-vulnerability-reporting" --input - | Out-Null

    Write-Host "Estado actual:"
    gh api "repos/$Repository/branches/$Branch/protection" `
        --jq '{required_checks: .required_status_checks.contexts, strict: .required_status_checks.strict, pr_required: (.required_pull_request_reviews != null), force_push: .allow_force_pushes.enabled, deletions: .allow_deletions.enabled, conversation_resolution: .required_conversation_resolution.enabled}'
}
finally {
    Remove-Item -Path $tempFile -ErrorAction SilentlyContinue
}
