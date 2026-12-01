# Arranca la API (y el dashboard Angular compilado en http://localhost:5080).
# Equivale a pulsar F5 en Visual Studio: la API lee las credenciales del archivo .env en desarrollo
# (ver src/InvoiceReminder.Api/Configuration/DevelopmentDotEnv.cs).
# Requiere: docker compose up -d --wait   (MongoDB y Mailpit en marcha)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

if (-not (Test-Path (Join-Path $root ".env"))) {
    throw "Falta el archivo .env. Copia .env.example como .env y completa los valores."
}
if (-not (Test-Path (Join-Path $root "src/InvoiceReminder.Api/wwwroot/index.html"))) {
    Write-Warning "La interfaz Angular no está compilada. Ejecuta: cd frontend; npm ci; npm run build"
}

Write-Host "Dashboard: http://localhost:5080  |  Correos: http://localhost:8025" -ForegroundColor Cyan
dotnet run --project (Join-Path $root "src/InvoiceReminder.Api") --launch-profile http
