import { ChangeDetectionStrategy, Component, inject, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { InvoiceApiService } from '../../core/api/invoice-api.service';
import { toErrorMessage } from '../../core/http/api-error';
import { RunDetail } from '../../core/models/api.models';
import { HistoryEntriesTable } from './history-entries-table';

/** Botón que ejecuta el proceso de recordatorios y muestra el resultado de esa ejecución. */
@Component({
  selector: 'app-run-panel',
  imports: [HistoryEntriesTable],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card">
      <div class="card__head">
        <div>
          <h2>Proceso de recordatorios</h2>
          <p class="muted">
            Revisa las facturas en <code>primerrecordatorio</code> y <code>segundorecordatorio</code>,
            envía el correo correspondiente y, solo si se envió, actualiza el estado.
          </p>
        </div>
        <button type="button" class="btn btn--primary" (click)="run()" [disabled]="running()">
          {{ running() ? 'Ejecutando…' : 'Ejecutar ahora' }}
        </button>
      </div>

      @if (error(); as message) {
        <p class="alert alert--error" role="alert">{{ message }}</p>
      }

      @if (result(); as detail) {
        <div class="run-result">
          <div class="run-result__summary">
            <span>Evaluadas: <strong>{{ detail.run.summary.evaluated }}</strong></span>
            <span>Enviadas: <strong>{{ detail.run.summary.sent }}</strong></span>
            <span>Correo fallido: <strong>{{ detail.run.summary.emailFailed }}</strong></span>
            <span>Conflictos: <strong>{{ detail.run.summary.conflicts }}</strong></span>
            <span>Enviadas sin actualizar: <strong>{{ detail.run.summary.sentButNotUpdated }}</strong></span>
            <span>Errores: <strong>{{ detail.run.summary.errors }}</strong></span>
          </div>
          <app-history-entries-table [entries]="detail.entries" />
        </div>
      }
    </section>
  `,
})
export class RunPanel {
  private readonly api = inject(InvoiceApiService);

  /** Avisa al dashboard para que recargue totales, facturas e historial. */
  readonly completed = output<void>();

  protected readonly running = signal(false);
  protected readonly result = signal<RunDetail | null>(null);
  protected readonly error = signal<string | null>(null);

  async run(): Promise<void> {
    this.running.set(true);
    this.error.set(null);
    try {
      const run = await firstValueFrom(this.api.executeRun());
      this.result.set(await firstValueFrom(this.api.getRunDetail(run.id)));
      this.completed.emit();
    } catch (error) {
      this.error.set(toErrorMessage(error));
    } finally {
      this.running.set(false);
    }
  }
}
