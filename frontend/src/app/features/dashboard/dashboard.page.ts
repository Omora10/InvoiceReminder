import { ChangeDetectionStrategy, Component, effect, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { InvoiceApiService } from '../../core/api/invoice-api.service';
import { AuthService } from '../../core/auth/auth.service';
import { toErrorMessage } from '../../core/http/api-error';
import { CustomerSummary, DashboardSummary } from '../../core/models/api.models';
import { InvoiceTable } from './invoice-table';
import { RunHistory } from './run-history';
import { RunPanel } from './run-panel';
import { SummaryCards } from './summary-cards';

/**
 * Página principal. Coordina a los componentes hijos: cuando termina una ejecución incrementa
 * refreshKey y cada hijo recarga sus datos. Los hijos no se conocen entre sí.
 */
@Component({
  selector: 'app-dashboard-page',
  imports: [SummaryCards, RunPanel, InvoiceTable, RunHistory],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <header class="topbar">
      <strong>Invoice Reminder</strong>
      <span class="topbar__spacer"></span>
      <a href="http://localhost:8025" target="_blank" rel="noopener">Bandeja de correos (Mailpit) ↗</a>
      <span class="muted">{{ auth.currentUser()?.username }}</span>
      <button type="button" class="btn" (click)="logout()">Salir</button>
    </header>

    <main class="content">
      @if (error(); as message) {
        <p class="alert alert--error" role="alert">{{ message }}</p>
      }
      @if (summary(); as data) {
        <app-summary-cards [summary]="data" />
      }
      <app-run-panel (completed)="refresh()" />
      <app-invoice-table [refreshKey]="refreshKey()" [customers]="customers()" />
      <app-run-history [refreshKey]="refreshKey()" />
    </main>
  `,
})
export class DashboardPage {
  private readonly api = inject(InvoiceApiService);
  private readonly router = inject(Router);
  protected readonly auth = inject(AuthService);

  protected readonly refreshKey = signal(0);
  protected readonly summary = signal<DashboardSummary | null>(null);
  protected readonly customers = signal<CustomerSummary[]>([]);
  protected readonly error = signal<string | null>(null);

  constructor() {
    effect(() => {
      this.refreshKey();
      void this.loadOverview();
    });
  }

  refresh(): void {
    this.refreshKey.update((key) => key + 1);
  }

  async logout(): Promise<void> {
    await this.auth.logout();
    await this.router.navigate(['/login']);
  }

  private async loadOverview(): Promise<void> {
    try {
      const [summary, customers] = await Promise.all([
        firstValueFrom(this.api.getSummary()),
        firstValueFrom(this.api.getCustomers()),
      ]);
      this.summary.set(summary);
      this.customers.set(customers);
      this.error.set(null);
    } catch (error) {
      this.error.set(toErrorMessage(error));
    }
  }
}
