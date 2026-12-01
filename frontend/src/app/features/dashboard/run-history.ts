import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { InvoiceApiService } from '../../core/api/invoice-api.service';
import { toErrorMessage } from '../../core/http/api-error';
import { ProcessingRun, RunDetail } from '../../core/models/api.models';
import { HistoryEntriesTable } from './history-entries-table';

/** Últimas ejecuciones del proceso y el detalle por factura de la que se seleccione. */
@Component({
  selector: 'app-run-history',
  imports: [DatePipe, HistoryEntriesTable],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card">
      <div class="card__head"><h2>Historial de ejecuciones</h2></div>

      @if (error(); as message) {
        <p class="alert alert--error" role="alert">{{ message }}</p>
      }

      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Inicio</th><th>Duración</th><th class="num">Evaluadas</th><th class="num">Enviadas</th>
              <th class="num">Fallidas</th><th class="num">Conflictos</th><th class="num">Errores</th><th></th>
            </tr>
          </thead>
          <tbody>
            @for (run of runs(); track run.id) {
              <tr [class.is-selected]="selected()?.run?.id === run.id">
                <td>{{ run.startedAt | date: 'short' }}</td>
                <td>{{ duration(run) }}</td>
                <td class="num">{{ run.summary.evaluated }}</td>
                <td class="num">{{ run.summary.sent + run.summary.sentButNotUpdated }}</td>
                <td class="num">{{ run.summary.emailFailed }}</td>
                <td class="num">{{ run.summary.conflicts }}</td>
                <td class="num">{{ run.summary.errors }}</td>
                <td><button type="button" class="btn btn--link" (click)="select(run.id)">Ver detalle</button></td>
              </tr>
            } @empty {
              <tr><td colspan="8" class="empty">Todavía no hay ejecuciones.</td></tr>
            }
          </tbody>
        </table>
      </div>

      @if (selected(); as detail) {
        <div class="run-result">
          <h3>Ejecución del {{ detail.run.startedAt | date: 'medium' }}</h3>
          <app-history-entries-table [entries]="detail.entries" />
        </div>
      }
    </section>
  `,
})
export class RunHistory {
  private readonly api = inject(InvoiceApiService);

  readonly refreshKey = input(0);

  protected readonly runs = signal<ProcessingRun[]>([]);
  protected readonly selected = signal<RunDetail | null>(null);
  protected readonly error = signal<string | null>(null);

  constructor() {
    effect(() => {
      this.refreshKey();
      void this.load();
    });
  }

  async select(runId: string): Promise<void> {
    try {
      this.selected.set(await firstValueFrom(this.api.getRunDetail(runId)));
    } catch (error) {
      this.error.set(toErrorMessage(error));
    }
  }

  protected duration(run: ProcessingRun): string {
    if (!run.finishedAt) {
      return 'en curso o interrumpida';
    }
    const seconds = (Date.parse(run.finishedAt) - Date.parse(run.startedAt)) / 1000;
    return `${seconds.toFixed(1)} s`;
  }

  private async load(): Promise<void> {
    this.error.set(null);
    try {
      this.runs.set(await firstValueFrom(this.api.getRecentRuns()));
    } catch (error) {
      this.error.set(toErrorMessage(error));
    }
  }
}
