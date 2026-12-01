import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { DashboardSummary } from '../../core/models/api.models';

/** Tarjetas con los totales de facturas por estado y de correos. Solo presenta datos. */
@Component({
  selector: 'app-summary-cards',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="stats" aria-label="Resumen">
      @for (tile of tiles(); track tile.label) {
        <div class="stat">
          <div class="stat__label">{{ tile.label }}</div>
          <div class="stat__value">{{ tile.value }}</div>
        </div>
      }
    </section>
  `,
})
export class SummaryCards {
  readonly summary = input.required<DashboardSummary>();

  protected readonly tiles = computed(() => {
    const { invoices, other, emails } = this.summary();
    return [
      { label: 'Facturas', value: invoices.total },
      { label: 'Primer recordatorio', value: invoices.firstReminder },
      { label: 'Segundo recordatorio', value: invoices.secondReminder },
      { label: 'Desactivadas', value: invoices.deactivated },
      { label: 'Otros estados', value: other },
      { label: 'Correos enviados', value: emails.sent },
      { label: 'Correos fallidos', value: emails.failed },
    ];
  });
}
