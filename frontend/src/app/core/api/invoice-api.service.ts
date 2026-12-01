import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  CustomerSummary,
  DashboardSummary,
  Invoice,
  InvoiceFilters,
  PagedResult,
  ProcessingRun,
  RunDetail,
} from '../models/api.models';

/** Acceso a la API de facturas y ejecuciones. Los componentes no conocen las URLs. */
@Injectable({ providedIn: 'root' })
export class InvoiceApiService {
  private readonly http = inject(HttpClient);

  getSummary(): Observable<DashboardSummary> {
    return this.http.get<DashboardSummary>('/api/summary');
  }

  getCustomers(): Observable<CustomerSummary[]> {
    return this.http.get<CustomerSummary[]>('/api/customers');
  }

  searchInvoices(filters: InvoiceFilters, page: number, pageSize: number): Observable<PagedResult<Invoice>> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    for (const [key, value] of Object.entries(filters)) {
      if (value) {
        params = params.set(key, value);
      }
    }
    return this.http.get<PagedResult<Invoice>>('/api/invoices', { params });
  }

  getRecentRuns(limit = 10): Observable<ProcessingRun[]> {
    return this.http.get<ProcessingRun[]>('/api/runs', { params: { limit } });
  }

  getRunDetail(runId: string): Observable<RunDetail> {
    return this.http.get<RunDetail>(`/api/runs/${encodeURIComponent(runId)}`);
  }

  /** Ejecuta el proceso de recordatorios y devuelve el resumen de la ejecución. */
  executeRun(): Observable<ProcessingRun> {
    return this.http.post<ProcessingRun>('/api/runs', null);
  }
}
