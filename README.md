# Invoice Reminder

Proceso que revisa las facturas de los clientes en MongoDB, envía un correo de recordatorio según su
estado y, una vez enviado, actualiza el estado. Incluye un dashboard en Angular con login para ver el
resumen de todas las facturas y ejecutar el proceso.

**Stack:** .NET 10 LTS (C#) · ASP.NET Core · MongoDB 8 · MailKit (SMTP) · Angular 22 · xUnit + Moq · Vitest · Docker Compose

---

## 1. Requisitos funcionales y cómo se cumplen

| Requisito | Implementación |
|---|---|
| Conectarse a MongoDB y extraer las facturas | `MongoInvoiceRepository` ([Infrastructure](src/InvoiceReminder.Infrastructure/Persistence/Invoices/MongoInvoiceRepository.cs)) |
| Revisar si el estado es `primerrecordatorio` o `segundorecordatorio` | `ReminderPolicy.ActionableStatuses` y `ReminderPolicy.Decide` ([Domain](src/InvoiceReminder.Domain/ReminderPolicy.cs)) |
| `primerrecordatorio` → correo "pasa a segundo recordatorio" | `ReminderType.SecondReminderNotice` + [ReminderEmailComposer](src/InvoiceReminder.Application/Reminders/ReminderEmailComposer.cs) |
| `segundorecordatorio` → correo "va a ser desactivado" | `ReminderType.DeactivationNotice` |
| Una vez enviado el correo, actualizar el estado | [ReminderProcessor](src/InvoiceReminder.Application/Reminders/ReminderProcessor.cs): la transición solo ocurre si el envío tuvo éxito |
| Funcionar con 3 clientes diferentes | Datos de ejemplo con 3 clientes y 8 facturas ([scripts/seed-demo.js](scripts/seed-demo.js)) |
| Resumen de todas las facturas en una interfaz gráfica | Dashboard Angular ([frontend/](frontend/)): totales por estado, listado con filtros y paginación, historial |

## 2. Arquitectura

Clean Architecture: las dependencias apuntan hacia adentro. El dominio no conoce MongoDB, SMTP ni HTTP.

```mermaid
flowchart LR
    UI["Angular<br/>frontend/"] -->|HTTP + cookie| API
    subgraph Backend [.NET 10]
      API["Api<br/>endpoints, login, DI"] --> APP["Application<br/>ReminderProcessor, interfaces"]
      API --> INF["Infrastructure<br/>MongoDB, SMTP"]
      INF --> APP
      APP --> DOM["Domain<br/>Invoice, ReminderPolicy"]
    end
    INF --> MONGO[(MongoDB)]
    INF --> SMTP[[Servidor SMTP<br/>Mailpit en local]]
```

| Proyecto | Responsabilidad | Depende de |
|---|---|---|
| `InvoiceReminder.Domain` | Entidades y reglas puras: estados, transiciones (`ReminderPolicy`), resultados | nada |
| `InvoiceReminder.Application` | Caso de uso `ReminderProcessor`, composición del correo e **interfaces** (`IInvoiceRepository`, `IEmailSender`…) | Domain |
| `InvoiceReminder.Infrastructure` | Implementaciones: repositorios MongoDB y `SmtpEmailSender` (MailKit) | Application |
| `InvoiceReminder.Api` | Composition root: inyección de dependencias, login, endpoints REST; sirve el Angular compilado | Application, Infrastructure |
| `frontend/` | SPA Angular: login, dashboard | API REST |

### Flujo del proceso de recordatorios

Para cada factura candidata, de forma aislada (un fallo no detiene a las demás):

```mermaid
sequenceDiagram
    participant P as ReminderProcessor
    participant DB as MongoDB
    participant M as SMTP
    P->>DB: TryAcquireLease (atómico: estado esperado y sin lease vigente)
    alt otro proceso la tiene
        P->>DB: historial: Conflict (no se envía correo)
    else lease tomado
        P->>M: enviar correo según el estado
        alt envío falla
            P->>DB: ReleaseLease → historial: EmailFailed (estado sin cambio)
        else envío OK
            P->>DB: TryTransition (atómico: cambia estado, guarda lastReminder, libera lease)
            P->>DB: historial: Sent
        end
    end
```

### Decisiones de diseño

- **El estado cambia solo después de enviar el correo.** Si el envío falla, la factura sigue igual y se
  reintenta en la próxima ejecución. Si fallara al revés (cambiar el estado y no enviar), el cliente
  quedaría sin aviso.
- **Concurrencia con lease atómico.** Si dos ejecuciones corren a la vez, cada factura la procesa una
  sola, con un `updateOne` condicional sin transacciones. El vencimiento usa el reloj del servidor de
  MongoDB. Detalle en [docs/persistencia-mongodb.md](docs/persistencia-mongodb.md).
- **Sin correos duplicados por configuración.** La API no arranca si la duración del lease no supera el
  timeout de SMTP + 30 s.
- **Lectura tolerante.** Un documento con datos defectuosos se omite con un warning, sin romper la
  lectura de los demás.
- **Historial auditable.** Cada ejecución (`processing_runs`) y el resultado por factura
  (`reminder_history`) quedan registrados, sin duplicar el correo del cliente.

### SOLID en el código

| Principio | Dónde se ve |
|---|---|
| **S** — responsabilidad única | `ReminderPolicy` decide, `ReminderEmailComposer` arma el correo, `ReminderProcessor` orquesta, los repositorios persisten. En Angular, cada componente del dashboard hace una sola cosa. |
| **O** — abierto/cerrado | Otro proveedor de correo o de base de datos es otra implementación de `IEmailSender` / `IInvoiceRepository`, sin tocar el caso de uso. |
| **L** — sustitución de Liskov | Las pruebas sustituyen los repositorios y el SMTP por dobles (Moq) y el proceso se comporta igual. |
| **I** — segregación de interfaces | `IInvoiceRepository`, `IReminderHistoryRepository`, `IUserRepository` e `IEmailSender` están separadas por responsabilidad. |
| **D** — inversión de dependencias | Application define las interfaces; Infrastructure las implementa; la Api las conecta con inyección de dependencias ([Program.cs](src/InvoiceReminder.Api/Program.cs), [DependencyInjection.cs](src/InvoiceReminder.Infrastructure/DependencyInjection.cs)). |

## 3. Seguridad y validaciones

- **Login** con usuarios en MongoDB. La contraseña se guarda con hash PBKDF2 (`PasswordHasher` de
  ASP.NET Core Identity), nunca en texto plano.
- **Sesión** en una cookie `HttpOnly` y `SameSite=Strict`: JavaScript no puede leerla y protege contra CSRF.
- **Fuerza bruta:** máximo 5 intentos de login por minuto por IP (responde 429). El mensaje es el
  mismo para usuario inexistente y contraseña incorrecta.
- **Validación en ambos lados.** Login y filtros se validan en Angular, para dar respuesta inmediata, y
  en la API, que nunca confía en el cliente. Los errores siguen el formato `ProblemDetails`.
- **Secretos fuera del repositorio.** Las credenciales viven en `.env`, que no se versiona; `.env.example`
  documenta las variables.
- Angular escapa por defecto todo lo que muestra (protege contra XSS) y el correo HTML codifica los
  datos del cliente.

## 4. Cómo ejecutarlo

### Requisitos

- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) (LTS; también compila con un SDK más nuevo, ver [global.json](global.json))
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- [Node.js 22+](https://nodejs.org/) (para compilar el frontend)
- Visual Studio 2026 o VS Code con C# Dev Kit (la solución es [InvoiceReminder.slnx](InvoiceReminder.slnx))

> Se eligió **.NET 10 por ser la versión LTS** (soporte de 3 años), la recomendada para producción.

### Pasos (PowerShell, desde la raíz del repositorio)

```powershell
# 1. Configuración local: copia el ejemplo y cambia TODAS las contraseñas
Copy-Item .env.example .env

# 2. MongoDB, Mailpit (SMTP de pruebas) y mongo-express (visor de la base de datos)
docker compose --profile ui up -d --wait

# 3. Datos de ejemplo: 3 clientes y 8 facturas en distintos estados
.\scripts\seed-demo.ps1

# 4. Compilar el frontend Angular (queda dentro de la API)
cd frontend; npm ci; npm run build; cd ..

# 5. Arrancar la API + dashboard
.\scripts\run-api.ps1
```

**Desde Visual Studio:** abre `InvoiceReminder.slnx`, elige `InvoiceReminder.Api` como proyecto de inicio y
pulsa **F5** (después de los pasos 1 a 4). En desarrollo la API lee las credenciales del `.env` por sí
misma ([DevelopmentDotEnv.cs](src/InvoiceReminder.Api/Configuration/DevelopmentDotEnv.cs)), así que no
hay que configurar nada más. Las variables de entorno, si existen, tienen prioridad sobre el `.env`.

| Servicio | URL | Para qué |
|---|---|---|
| **Dashboard** | <http://localhost:5080> | Entrar con `ADMIN_USERNAME` / `ADMIN_PASSWORD` del `.env` |
| Mailpit | <http://localhost:8025> | Ver los correos enviados |
| mongo-express | <http://localhost:8081> | Ver los documentos en MongoDB (`MONGO_EXPRESS_*` del `.env`) |

El usuario administrador se crea automáticamente la primera vez que arranca la API, solo si no hay usuarios.

### Probar el ejercicio

1. Entra al dashboard: verás 8 facturas de 3 clientes.
2. Pulsa **"Ejecutar ahora"**:
   - las facturas en `primerrecordatorio` pasan a `segundorecordatorio`;
   - las facturas en `segundorecordatorio` pasan a `desactivado`.
3. Abre Mailpit y revisa los correos recibidos.
4. Revisa los casos especiales:
   - FAC-1004 aparece como **Conflicto** porque otro proceso la tiene bloqueada (lease);
   - FAC-1007 tiene un estado desconocido y el proceso la ignora;
   - FAC-1008 tiene datos defectuosos y se omite sin romper nada.
5. Para ver un fallo de envío, detén el SMTP con `docker compose stop mailpit` y ejecuta el proceso.
   Las facturas quedan **sin cambiar de estado** y el historial muestra "Correo fallido". Vuelve a
   levantarlo con `docker compose start mailpit`.
6. Para volver a los datos iniciales, ejecuta `.\scripts\seed-demo.ps1`.

**Desarrollo del frontend con recarga en vivo:** con la API corriendo, ejecuta
`cd frontend; npm start` y abre <http://localhost:4200>. El proxy envía `/api` a la API.

### Problemas frecuentes

| Síntoma | Causa | Solución |
|---|---|---|
| "MongoDB rechazó el usuario o la contraseña" | `MONGO_ROOT_PASSWORD` solo se aplica la primera vez que Docker crea el volumen. Se cambió después, o se usa otra copia del repositorio con otro `.env`. | Usar la contraseña con la que se creó el volumen, o recrearlo: `docker compose down -v` (borra los datos) y `docker compose up -d --wait` |
| "No se pudo conectar a MongoDB" | Docker Desktop cerrado o contenedores detenidos | Abrir Docker Desktop y ejecutar `docker compose up -d --wait` |
| La página de <http://localhost:5080> sale en blanco o con 404 | Falta compilar el frontend | `cd frontend; npm ci; npm run build` y reiniciar la API |
| `localhost:5080` no responde | La API no está corriendo, o se usó `https://` | Arrancarla (paso 5 o F5) y usar `http://` |
| "Usuario o contraseña incorrectos" | El admin se crea solo la primera vez; cambiar `ADMIN_PASSWORD` después no lo modifica | Entrar con la contraseña original, o borrar el usuario de la colección `users` y reiniciar la API |

## 5. Pruebas

```powershell
# Backend: unitarias + integración contra MongoDB real (las de integración se omiten si no defines la variable)
$env:INVOICEREMINDER_TEST_MONGODB = "mongodb://<usuario>:<clave>@localhost:27017/?authSource=admin"
dotnet test InvoiceReminder.slnx -c Release

# Frontend
cd frontend; npm test -- --watch=false
```

| Proyecto | Qué cubre | Pruebas |
|---|---|---|
| `tests/InvoiceReminder.Tests` | `ReminderProcessor`: envío, conflicto, fallo de correo, fallo al actualizar, aislamiento entre facturas; correo con datos codificados | 9 |
| `tests/InvoiceReminder.Api.Tests` | Validaciones del login, regla lease > timeout SMTP, lectura del `.env` y mensajes de error al arrancar | 22 |
| `tests/InvoiceReminder.Infrastructure.Tests` | Repositorios MongoDB, lease y concurrencia, índices, usuarios, mapeo de documentos | 57 |
| `frontend` (Vitest) | Validaciones del formulario de login, guards de ruta (navegando con el router real), `AuthService`, etiquetas y mensajes de error | 16 |

> En Windows con *Smart App Control* activo, la compilación Debug de las pruebas puede bloquearse;
> usa `-c Release` como en el comando de arriba.

## 6. Estructura

```
├── src/
│   ├── InvoiceReminder.Domain/          Reglas de negocio puras
│   ├── InvoiceReminder.Application/     Caso de uso + interfaces
│   ├── InvoiceReminder.Infrastructure/  MongoDB y SMTP
│   └── InvoiceReminder.Api/             API REST, login, DI
├── frontend/                            Angular 22 (core/, shared/, features/)
├── tests/                               xUnit (unitarias e integración)
├── scripts/                             Arranque de la API y datos de ejemplo
├── docs/                                Detalle de persistencia y concurrencia
└── docker-compose.yml                   MongoDB, Mailpit, mongo-express
```

## 7. Progreso y próximos pasos

**Completado**

- [x] Dominio y reglas de transición de estados
- [x] Persistencia en MongoDB con control de concurrencia (lease) e historial
- [x] Envío de correos por SMTP con timeout y manejo de fallos
- [x] Proceso de recordatorios completo, con resultado auditable por factura
- [x] API REST con login, validaciones y límite de intentos
- [x] Dashboard Angular: resumen, facturas con filtros y paginación, ejecución e historial
- [x] Pruebas unitarias y de integración (backend y frontend)

**Mejoras identificadas (fuera del alcance del enunciado)**

- **Intervalo mínimo entre recordatorios.** Hoy, dos ejecuciones seguidas llevan una factura de
  `primerrecordatorio` a `desactivado` en minutos. Conviene exigir N días desde `lastReminder.sentAt`.
- **Ejecución programada** (por ejemplo, diaria) con un `BackgroundService` o un job externo, además del botón manual.
- **Gestión de usuarios y roles** desde el dashboard (hoy solo existe el administrador inicial).
- **HTTPS y despliegue.** En un servidor real la cookie debe viajar solo por HTTPS.
- **Plantillas de correo** editables y con la marca de la empresa.
