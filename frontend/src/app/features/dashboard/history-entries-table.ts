import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { HistoryEntry } from '../../core/models/api.models';
import { OutcomeBadge, StatusBadge } from '../../shared/badge';
import { ReminderTypePipe } from '../../shared/labels';

/** Resultado de cada factura en una ejecución. Se reutiliza en el panel de ejecución y en el historial. */
@Component({
  selector: 'app-history-entries-table',
  imports: [DatePipe, StatusBadge, OutcomeBadge, ReminderTypePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="table-wrap">
      <table>
        <thead>
          <tr>
            <th>Factura</th><th>Cliente</th><th>Correo enviado</th><th>Estado anterior</th>
            <th>Estado nuevo</th><th>Resultado</th><th>Detalle</th><th>Hora</th>
          </tr>
        </thead>
        <tbody>
          @for (entry of entries(); track entry.id) {
            <tr>
              <td>{{ entry.invoiceNumber }}</td>
              <td>{{ entry.customerName }}</td>
              <td>{{ entry.reminderType | reminderType }}</td>
              <td><app-status-badge [status]="entry.previousStatus" /></td>
              <td>
                @if (entry.newStatus) { <app-status-badge [status]="entry.newStatus" /> }
                @else { <span class="muted">sin cambio</span> }
              </td>
              <td><app-outcome-badge [outcome]="entry.outcome" /></td>
              <td class="cell--wrap muted">{{ entry.errorMessage }}</td>
              <td>{{ entry.processedAt | date: 'mediumTime' }}</td>
            </tr>
          } @empty {
            <tr><td colspan="8" class="empty">No había facturas pendientes de recordatorio.</td></tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class HistoryEntriesTable {
  readonly entries = input.required<HistoryEntry[]>();
}
