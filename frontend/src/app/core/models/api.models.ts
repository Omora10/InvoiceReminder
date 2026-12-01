// Contratos de la API (src/InvoiceReminder.Api/Endpoints). Deben coincidir con los DTO de C#:
// la API serializa en camelCase y los enums como texto.

export type ReminderType = 'SecondReminderNotice' | 'DeactivationNotice';

export type ReminderOutcome = 'Sent' | 'EmailFailed' | 'Conflict' | 'SentButNotUpdated' | 'Error';

/** Estados que entiende el negocio. La API puede devolver otros valores y se muestran tal cual. */
export const InvoiceStatuses = {
  firstReminder: 'primerrecordatorio',
  secondReminder: 'segundorecordatorio',
  deactivated: 'desactivado',
} as const;

export interface CurrentUser {
  username: string;
}

export interface LoginRequest {
  username: string;
  password: string;
}

export interface LastReminder {
  type: ReminderType;
  fromStatus: string;
  sentAt: string;
}

export interface Invoice {
  id: string;
  invoiceNumber: string;
  customerId: string;
  customerName: string;
  customerEmail: string;
  amount: number;
  currency: string;
  dueDate: string;
  status: string;
  createdAt: string;
  updatedAt: string | null;
  lastReminder: LastReminder | null;
  isDemo: boolean;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface InvoiceFilters {
  customerId?: string;
  status?: string;
  invoiceNumber?: string;
}

export interface CustomerSummary {
  customerId: string;
  customerName: string;
  invoiceCount: number;
}

export interface DashboardSummary {
  invoices: { total: number; firstReminder: number; secondReminder: number; deactivated: number };
  other: number;
  emails: { sent: number; failed: number };
}

export interface ProcessingSummary {
  evaluated: number;
  sent: number;
  emailFailed: number;
  conflicts: number;
  sentButNotUpdated: number;
  errors: number;
}

export interface ProcessingRun {
  id: string;
  startedAt: string;
  finishedAt: string | null;
  summary: ProcessingSummary;
}

export interface HistoryEntry {
  id: string;
  invoiceId: string;
  invoiceNumber: string;
  customerName: string;
  reminderType: ReminderType;
  previousStatus: string;
  newStatus: string | null;
  outcome: ReminderOutcome;
  errorMessage: string | null;
  processedAt: string;
}

export interface RunDetail {
  run: ProcessingRun;
  entries: HistoryEntry[];
}

/** Respuesta de error estándar de ASP.NET Core (RFC 9457). */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
}
