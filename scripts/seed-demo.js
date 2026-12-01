// Datos de demostracion para ver el sistema en mongo-express. Se ejecuta con scripts/seed-demo.ps1.
// Es idempotente: borra los datos de demo anteriores (facturas con isDemo: true, su historial y
// las ejecuciones que las procesaron) y los vuelve a crear.
// Los datos reales que haya en la base no se tocan.

const now = new Date();
const days = (n) => new Date(now.getTime() + n * 24 * 60 * 60 * 1000);
const minutes = (n) => new Date(now.getTime() + n * 60 * 1000);

// Ejecuciones que procesaron facturas de demo (las crea la aplicación al pulsar "Ejecutar ahora"):
// se borran junto con su historial para que la demo empiece desde cero.
const demoRunIds = [...new Set(
  db.reminder_history.find({ invoiceId: /^demo-/ }, { runId: 1 }).toArray().map((entry) => entry.runId),
)];

db.invoices.deleteMany({ isDemo: true });
db.reminder_history.deleteMany({ $or: [{ _id: /^demo-/ }, { invoiceId: /^demo-/ }] });
db.processing_runs.deleteMany({ $or: [{ _id: /^demo-/ }, { _id: { $in: demoRunIds } }] });

const customers = {
  c1: { customerId: "demo-cli-001", customerName: "Ferreteria El Tornillo", customerEmail: "pagos@eltornillo.example" },
  c2: { customerId: "demo-cli-002", customerName: "Panaderia La Espiga", customerEmail: "contabilidad@laespiga.example" },
  c3: { customerId: "demo-cli-003", customerName: "Taller Mecanico Ruedas", customerEmail: "admin@ruedas.example" },
};

const invoice = (id, number, customer, amount, dueInDays, status, extra = {}) => ({
  _id: id,
  ...customer,
  invoiceNumber: number,
  amount: NumberDecimal(amount),
  currency: "COP",
  dueDate: days(dueInDays),
  status,
  createdAt: days(dueInDays - 30),
  isDemo: true,
  ...extra,
});

db.invoices.insertMany([
  // Candidatas: el proceso de recordatorios (Fase 5) las tomaria.
  invoice("demo-inv-001", "FAC-1001", customers.c1, "450000.00", -5, "primerrecordatorio"),
  invoice("demo-inv-002", "FAC-1002", customers.c2, "1200000.00", -12, "primerrecordatorio"),
  invoice("demo-inv-003", "FAC-1003", customers.c3, "89900.50", -20, "segundorecordatorio", {
    lastReminder: { type: "SecondReminderNotice", fromStatus: "primerrecordatorio", sentAt: days(-3) },
    updatedAt: days(-3),
  }),

  // Candidata con un lease vigente: otra ejecucion la esta procesando y nadie mas puede tomarla.
  invoice("demo-inv-004", "FAC-1004", customers.c1, "300000.00", -8, "primerrecordatorio", {
    lease: { runId: "demo-run-en-curso", expiresAt: minutes(5) },
  }),

  // Ya procesadas en la ejecucion demo-run-001 (ver reminder_history).
  invoice("demo-inv-005", "FAC-1005", customers.c2, "75000.00", -15, "segundorecordatorio", {
    lastReminder: { type: "SecondReminderNotice", fromStatus: "primerrecordatorio", sentAt: days(-1) },
    updatedAt: days(-1),
  }),
  invoice("demo-inv-006", "FAC-1006", customers.c3, "2500000.00", -40, "desactivado", {
    lastReminder: { type: "DeactivationNotice", fromStatus: "segundorecordatorio", sentAt: days(-1) },
    updatedAt: days(-1),
  }),

  // Estado desconocido: se conserva tal cual y el proceso la ignora.
  invoice("demo-inv-007", "FAC-1007", customers.c1, "150000.00", 10, "pagada"),

  // Documento defectuoso (amount no numerico): la lectura lo omite con un warning,
  // pero cuenta en los totales por estado.
  invoice("demo-inv-008", "FAC-1008", customers.c2, "0", -3, "primerrecordatorio", { amount: "no-es-un-numero" }),
]);

db.processing_runs.insertOne({
  _id: "demo-run-001",
  startedAt: minutes(-24 * 60),
  finishedAt: minutes(-24 * 60 + 1),
  summary: { evaluated: 3, sent: 2, emailFailed: 1, conflicts: 0, sentButNotUpdated: 0, errors: 0 },
});

const entry = (id, inv, customer, number, reminderType, previousStatus, newStatus, outcome, errorMessage) => ({
  _id: id,
  runId: "demo-run-001",
  invoiceId: inv,
  invoiceNumber: number,
  customerId: customer.customerId,
  customerName: customer.customerName,
  reminderType,
  previousStatus,
  newStatus,
  outcome,
  errorMessage,
  processedAt: minutes(-24 * 60 + 1),
});

db.reminder_history.insertMany([
  entry("demo-his-001", "demo-inv-005", customers.c2, "FAC-1005", "SecondReminderNotice",
    "primerrecordatorio", "segundorecordatorio", "Sent", null),
  entry("demo-his-002", "demo-inv-006", customers.c3, "FAC-1006", "DeactivationNotice",
    "segundorecordatorio", "desactivado", "Sent", null),
  entry("demo-his-003", "demo-inv-002", customers.c2, "FAC-1002", "SecondReminderNotice",
    "primerrecordatorio", null, "EmailFailed", "Timeout al conectar con el servidor SMTP"),
]);

print(`Base de datos: ${db.getName()}`);
print(`invoices (demo):         ${db.invoices.countDocuments({ isDemo: true })}`);
print(`processing_runs (demo):  ${db.processing_runs.countDocuments({ _id: /^demo-/ })}`);
print(`reminder_history (demo): ${db.reminder_history.countDocuments({ _id: /^demo-/ })}`);
