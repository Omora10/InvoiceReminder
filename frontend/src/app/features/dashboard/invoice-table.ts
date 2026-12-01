import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { InvoiceApiService } from '../../core/api/invoice-api.service';
import { toErrorMessage } from '../../core/http/api-error';
import { CustomerSummary, Invoice, InvoiceFilters, InvoiceStatuses } from '../../core/models/api.models';
import { StatusBadge } from '../../shared/badge';
import { ReminderTypePipe } from '../../shared/labels';

/** Reglas compartidas con la API (DashboardEndpoints). */
export const InvoiceFilterRules = {
  invoiceNumberMaxLength: 30,
  invoiceNumberPattern: /^[A-Za-z0-9-]*$/,
  pageSize: 10,
} as const;

/** Listado paginado de todas las facturas con filtros por cliente, estado y número. */
@Component({
  selector: 'app-invoice-table',
  imports: [ReactiveFormsModule, CurrencyPipe, DatePipe, StatusBadge, ReminderTypePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './invoice-table.html',
})
export class InvoiceTable {
  private readonly api = inject(InvoiceApiService);

  /** Cambia cada vez que el dashboard pide recargar (por ejemplo, tras una ejecución). */
  readonly refreshKey = input(0);
  readonly customers = input<CustomerSummary[]>([]);

  protected readonly rules = InvoiceFilterRules;
  protected readonly statuses = Object.values(InvoiceStatuses);
  protected readonly invoices = signal<Invoice[]>([]);
  protected readonly page = signal(1);
  protected readonly totalPages = signal(0);
  protected readonly totalCount = signal(0);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly filters = signal<InvoiceFilters>({});

  protected readonly form = inject(FormBuilder).nonNullable.group({
    customerId: [''],
    status: [''],
    invoiceNumber: ['', [Validators.maxLength(InvoiceFilterRules.invoiceNumberMaxLength), Validators.pattern(InvoiceFilterRules.invoiceNumberPattern)]],
  });

  constructor() {
    // Se recarga cuando cambian la página, los filtros aplicados o la señal de refresco.
    effect(() => {
      this.refreshKey();
      void this.load(this.filters(), this.page());
    });
  }

  applyFilters(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const { customerId, status, invoiceNumber } = this.form.getRawValue();
    this.filters.set({ customerId, status, invoiceNumber: invoiceNumber.trim() });
    this.page.set(1);
  }

  clearFilters(): void {
    this.form.reset();
    this.filters.set({});
    this.page.set(1);
  }

  goTo(page: number): void {
    if (page >= 1 && page <= this.totalPages()) {
      this.page.set(page);
    }
  }

  private async load(filters: InvoiceFilters, page: number): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const result = await firstValueFrom(this.api.searchInvoices(filters, page, InvoiceFilterRules.pageSize));
      this.invoices.set(result.items);
      this.totalPages.set(result.totalPages);
      this.totalCount.set(result.totalCount);
    } catch (error) {
      this.error.set(toErrorMessage(error));
    } finally {
      this.loading.set(false);
    }
  }
}
