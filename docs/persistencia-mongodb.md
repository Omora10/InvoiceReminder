# Persistencia en MongoDB (Fase 3)

La capa `InvoiceReminder.Infrastructure` implementa `IInvoiceRepository` e `IReminderHistoryRepository`
(definidos en Application) sobre MongoDB. Domain y Application no conocen MongoDB.

## 1. Levantar MongoDB en local

Requisito: Docker Desktop en marcha.

```powershell
Copy-Item .env.example .env   # y cambia MONGO_ROOT_PASSWORD
docker compose up -d --wait
docker compose ps             # debe mostrar "healthy"
```

- Imagen `mongo:8.0`, volumen `invoice-reminder_mongodb-data` (los datos sobreviven a `docker compose down`).
- El puerto solo se publica en `127.0.0.1`, no en la red.
- El usuario administrador se crea **solo la primera vez** que se crea el volumen. Si cambias la
  contraseña en `.env` después, borra el volumen (`docker compose down -v`, **elimina los datos**).
- `.env` está en `.gitignore`; `.env.example` sí se versiona.

Detener: `docker compose down` (conserva datos) · `docker compose down -v` (borra datos).

### Visor web y datos de demostración (opcional)

```powershell
docker compose --profile ui up -d --wait   # MongoDB + mongo-express
.\scripts\seed-demo.ps1                    # carga facturas, una ejecución y su historial de demo
```

Abre <http://localhost:8081> con `MONGO_EXPRESS_USERNAME` / `MONGO_EXPRESS_PASSWORD` del `.env`.
El script es repetible: borra y recrea solo los datos de demo (`isDemo: true` y `_id` que empieza
por `demo-`). Detener el visor: `docker compose --profile ui down`.

## 2. Configuración de la aplicación

Sección `MongoDb` (clase `MongoDbOptions`):

| Clave | Dónde se define | Ejemplo |
|---|---|---|
| `MongoDb:ConnectionString` | **Solo** variable de entorno `MongoDb__ConnectionString` (contiene credenciales) | `mongodb://invoice_admin:<clave>@localhost:27017/?authSource=admin` |
| `MongoDb:DatabaseName` | `src/InvoiceReminder.Api/appsettings.json` | `invoice_reminder` |

Ambas son obligatorias: si falta una, la aplicación falla al arrancar con un mensaje que indica cuál.

```powershell
$env:MongoDb__ConnectionString = "mongodb://invoice_admin:<clave>@localhost:27017/?authSource=admin"
```

## 3. Registro en el contenedor de dependencias

```csharp
builder.Services.AddMongoPersistence(builder.Configuration);
```

Registra como singleton: `IMongoClient`, `IMongoDatabase`, `IInvoiceRepository`,
`IReminderHistoryRepository`, `MongoIndexInitializer` y `TimeProvider.System` (si no hay otro registrado).

Los índices se crean llamando una vez al arrancar:

```csharp
await app.Services.GetRequiredService<MongoIndexInitializer>().EnsureIndexesAsync(cancellationToken);
```

> `Program.cs` todavía no hace estas dos llamadas: según el plan del proyecto, el cableado de la API
> (DI, controladores, etc.) se agrega en la Fase 6.

## 4. Colecciones y documentos

### `invoices`

| Campo | Tipo BSON | Notas |
|---|---|---|
| `_id` | string u ObjectId | Se expone como texto; las búsquedas por id aceptan ambos tipos |
| `customerId`, `customerName`, `customerEmail`, `invoiceNumber`, `currency` | string | Ausentes se leen como `""` |
| `amount` | decimal128 (también admite int, long, double o string numérico) | Obligatorio |
| `dueDate`, `createdAt` | date (UTC) | Obligatorios |
| `updatedAt` | date (UTC) | Opcional; se actualiza en cada transición |
| `status` | string | Se conserva tal cual, aunque no sea un estado conocido |
| `isDemo` | bool | Opcional (`false`) |
| `lastReminder` | `{ type, fromStatus, sentAt }` | `type` como texto (`SecondReminderNotice` / `DeactivationNotice`) |
| `lease` | `{ runId, expiresAt }` | Detalle de persistencia; ausente = factura libre |

**Lectura tolerante:** un documento con datos defectuosos (por ejemplo, `amount` no numérico o sin
`dueDate`) se omite y se registra un warning con su `_id` y el campo problemático (nunca su valor),
sin impedir leer las demás facturas.

### `processing_runs`

`_id` (id de la ejecución), `startedAt`, `finishedAt` (null mientras no termina) y `summary`
(`evaluated`, `sent`, `emailFailed`, `conflicts`, `sentButNotUpdated`, `errors`).

### `reminder_history`

`_id`, `runId`, `invoiceId`, `invoiceNumber`, `customerId`, `customerName`, `reminderType`,
`previousStatus`, `newStatus`, `outcome`, `errorMessage`, `processedAt`. Los enums se guardan como
texto. No incluye el correo del cliente.

## 5. Concurrencia: lease y transición

Todas son una única operación `updateOne` con filtro condicional, atómica por documento. No hay
lectura previa (no es leer-modificar-escribir) ni transacciones, así que funciona con un MongoDB
standalone.

| Operación | Filtro | Cambio |
|---|---|---|
| `TryAcquireLeaseAsync` | `_id` + `status == esperado` + (sin lease **o** `lease.runId == runId` **o** `lease.expiresAt <= $$NOW`) | `lease = { runId, expiresAt = $$NOW + duración }` |
| `TryTransitionAsync` | `_id` + `status == esperado` + `lease.runId == runId` | `status`, `lastReminder`, `updatedAt` y elimina `lease` |
| `ReleaseLeaseAsync` | `_id` + `lease.runId == runId` | Elimina `lease`; el estado no cambia |

Si dos procesos compiten por la misma factura, MongoDB aplica la primera actualización y la segunda
ya no cumple el filtro, así que devuelve `false`. La misma ejecución puede renovar su propio lease.

**Reloj:** el vencimiento del lease se evalúa y se calcula con la hora del servidor de MongoDB
(`$$NOW`, en una actualización con pipeline), no con la del proceso. Así, procesos en máquinas con
relojes desfasados no pueden robarse un lease vigente. `updatedAt` sí usa `TimeProvider`.

**Lease malformado:** un `lease` sin `expiresAt`, o con un `expiresAt` que no es fecha, se considera
vencido y puede recuperarse; la factura no queda bloqueada.

### Restricción para las fases de envío y procesamiento

La transición exige estado esperado y `runId`, no que el lease siga vigente (así lo define el
contrato). Si el lease vence mientras el correo se está enviando, otra ejecución puede recuperarlo:
la transición de la primera fallará, pero el correo ya habrá salido y la segunda lo enviará de nuevo.

**La duración del lease debe ser mayor que el tiempo máximo de un envío SMTP (incluido su timeout),
con margen.** Esto debe garantizarse al configurar el envío (Fase 4) y el procesamiento (Fase 5).

## 6. Índices

| Colección | Índice | Para qué |
|---|---|---|
| `invoices` | `status_dueDate` `{ status: 1, dueDate: 1 }` | Facturas candidatas y filtro por estado, ordenados por vencimiento |
| `invoices` | `customerId_dueDate` `{ customerId: 1, dueDate: 1 }` | Filtro por cliente |
| `processing_runs` | `startedAt_desc` `{ startedAt: -1 }` | Ejecuciones recientes |
| `reminder_history` | `runId_processedAt` `{ runId: 1, processedAt: 1 }` | Resultados de una ejecución en orden |
| `reminder_history` | `outcome` `{ outcome: 1 }` | Totales de correos contados desde el índice |

Lease, transición y búsqueda por id usan el índice `_id` que MongoDB crea siempre. La búsqueda por
número de factura es "contiene" sin distinguir mayúsculas, que no puede usar un índice normal;
no se agregó uno porque no aportaría.

## 7. Decisiones aceptadas en la auditoría de la Fase 3

1. **Facturas que no se pueden construir se omiten.** Un documento sin `amount`, `dueDate` o
   `createdAt` válidos no se convierte en `Invoice` (no se inventan valores): se omite y se registra
   un warning. Consecuencia conocida: no aparece en el historial ni en los resultados de la búsqueda,
   pero sí cuenta en `TotalCount` y en `GetStatusCountsAsync`.
2. **`EmailCounts` sigue el contrato literalmente.** Cuenta como enviados solo `Sent` y
   `SentButNotUpdated`. Un correo que salió pero terminó como `Conflict` (la transición chocó con un
   cambio de otro proceso) no se cuenta como enviado.

## 8. Pruebas

`tests/InvoiceReminder.Infrastructure.Tests`:

- Mapeo de documentos y registro de dependencias: se ejecutan siempre, sin MongoDB.
- Integración (repositorios, lease, concurrencia, índices): solo si existe la variable
  `INVOICEREMINDER_TEST_MONGODB`; si no, aparecen como omitidas. Cada prueba usa una base de datos
  temporal `invoice_reminder_tests_<guid>` que se elimina al terminar.

```powershell
docker compose up -d --wait
$env:INVOICEREMINDER_TEST_MONGODB = "mongodb://invoice_admin:<clave>@localhost:27017/?authSource=admin"
dotnet test InvoiceReminder.slnx -c Release
```
