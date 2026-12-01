import { Pipe, PipeTransform } from '@angular/core';
import { InvoiceStatuses, ReminderOutcome, ReminderType } from '../core/models/api.models';

/** Tono visual de una etiqueta; cada uno tiene su estilo en styles.css (.badge--tone). */
export type BadgeTone = 'info' | 'warn' | 'danger' | 'success' | 'neutral';

export interface Label {
  text: string;
  tone: BadgeTone;
}

const STATUS_LABELS: Record<string, Label> = {
  [InvoiceStatuses.firstReminder]: { text: 'Primer recordatorio', tone: 'info' },
  [InvoiceStatuses.secondReminder]: { text: 'Segundo recordatorio', tone: 'warn' },
  [InvoiceStatuses.deactivated]: { text: 'Desactivado', tone: 'danger' },
};

const OUTCOME_LABELS: Record<ReminderOutcome, Label> = {
  Sent: { text: 'Enviado', tone: 'success' },
  EmailFailed: { text: 'Correo fallido', tone: 'danger' },
  Conflict: { text: 'Conflicto', tone: 'warn' },
  SentButNotUpdated: { text: 'Enviado sin actualizar', tone: 'warn' },
  Error: { text: 'Error', tone: 'danger' },
};

const REMINDER_LABELS: Record<ReminderType, string> = {
  SecondReminderNotice: 'Aviso de 2.º recordatorio',
  DeactivationNotice: 'Aviso de desactivación',
};

/** Estados desconocidos se muestran con su valor original para no ocultar datos. */
export function statusLabel(status: string): Label {
  return STATUS_LABELS[status] ?? { text: status || '(sin estado)', tone: 'neutral' };
}

export function outcomeLabel(outcome: ReminderOutcome): Label {
  return OUTCOME_LABELS[outcome] ?? { text: outcome, tone: 'neutral' };
}

@Pipe({ name: 'reminderType' })
export class ReminderTypePipe implements PipeTransform {
  transform(type: ReminderType): string {
    return REMINDER_LABELS[type] ?? type;
  }
}
