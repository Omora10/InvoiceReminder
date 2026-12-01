# Carga los datos de demostración de scripts/seed-demo.js en MongoDB (contenedor de docker-compose).
# Uso: .\scripts\seed-demo.ps1            (base de datos invoice_reminder)
#      .\scripts\seed-demo.ps1 -Database otra_base
# Las credenciales se toman de las variables del propio contenedor; no se escriben aquí.
param(
    [string]$Database = "invoice_reminder"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    docker compose cp "scripts/seed-demo.js" "mongodb:/tmp/seed-demo.js"
    if ($LASTEXITCODE -ne 0) { throw "No se pudo copiar el script. ¿Está corriendo MongoDB? (docker compose up -d --wait)" }

    docker compose exec -T mongodb sh -c "mongosh --quiet -u `$MONGO_INITDB_ROOT_USERNAME -p `$MONGO_INITDB_ROOT_PASSWORD --authenticationDatabase admin $Database /tmp/seed-demo.js"
    if ($LASTEXITCODE -ne 0) { throw "mongosh terminó con error." }
}
finally {
    Pop-Location
}
