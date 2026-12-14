import { problemMessage } from './problem';
import { Component, DestroyRef, Injectable, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

interface Stock { productId: number; name: string; available: number; reorderLevel: number; state: string; updatedUtc: string }
interface Report {
  sales: number; orders: number; products: number; customers: number;
  statuses: { status: string; count: number }[];
  productsSold: { productId: number; name: string; units: number; sales: number }[];
  alerts: Stock[];
}
@Injectable({ providedIn: 'root' })
export class AdminApi {
  private readonly http = inject(HttpClient);
  inventory() { return this.http.get<Stock[]>('/api/admin/inventory'); }
  report() { return this.http.get<Report>('/api/admin/dashboard'); }
  adjust(id: number, delta: number) { return this.http.post<void>(`/api/admin/inventory/${id}/adjust`, { delta }); }
  threshold(id: number, reorderLevel: number) { return this.http.put<void>(`/api/admin/inventory/${id}/threshold`, { reorderLevel }); }
}

@Component({
  template: `<main><h1>Inventory</h1>@if (error()) { <p role="alert">{{ error() }}</p> }
    <button (click)="load()" [disabled]="busy()">Refresh inventory</button>
    @for (row of rows(); track row.productId) {
      <section><h2>{{ row.name }}</h2><p>Available: {{ row.available }} · {{ row.state }} · Reorder level: {{ row.reorderLevel }}</p>
        <p>Last updated: {{ row.updatedUtc }}</p>
        <form (submit)="$event.preventDefault(); save(row.productId, delta.valueAsNumber, false)">
          <label>Stock adjustment <input #delta type="number" step="1" required></label>
          <button [disabled]="busy()">Apply adjustment</button></form>
        <form (submit)="$event.preventDefault(); save(row.productId, level.valueAsNumber, true)">
          <label>Reorder level <input #level type="number" step="1" min="0" required [value]="row.reorderLevel"></label>
          <button [disabled]="busy()">Save reorder level</button></form>
      </section>
    }</main>`,
})
export class InventoryPage {
  private readonly api = inject(AdminApi);
  private readonly destroy = inject(DestroyRef);
  readonly rows = signal<Stock[]>([]);
  readonly error = signal('');
  readonly busy = signal(false);
  constructor() { this.load(); }
  load() {
    this.busy.set(true); this.error.set('');
    this.api.inventory().pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: rows => { this.rows.set(rows); this.busy.set(false); }, error: err => this.fail(err),
    });
  }
  save(id: number, value: number, threshold: boolean) {
    if (!Number.isInteger(value) || (threshold ? value < 0 : value === 0)) {
      this.error.set(threshold ? 'Enter a nonnegative whole number.' : 'Enter a nonzero whole number.'); return;
    }
    this.busy.set(true);
    const request = threshold ? this.api.threshold(id, value) : this.api.adjust(id, value);
    request.pipe(takeUntilDestroyed(this.destroy)).subscribe({ next: () => this.load(), error: err => this.fail(err) });
  }
  private fail(err: HttpErrorResponse) {
    this.busy.set(false); this.error.set(problemMessage(err, 'Inventory request failed.'));
  }
}

@Component({
  imports: [DecimalPipe],
  template: `<main><h1>Admin dashboard</h1><button (click)="load()" [disabled]="busy()">Refresh dashboard</button>
    @if (failed()) { <p role="alert">Could not load the dashboard.</p> }
    @if (report(); as r) {
      <p>Sales: {{ r.sales | number:'1.2-2' }}</p><p>Orders: {{ r.orders }}</p><p>Products: {{ r.products }}</p><p>Customers: {{ r.customers }}</p>
      <h2>Order status</h2><ul>@for (s of r.statuses; track s.status) { <li>{{ s.status }}: {{ s.count }}</li> }</ul>
      <h2>Product sales</h2><ul>@for (p of r.productsSold; track p.productId) {
        <li>{{ p.name }} · {{ p.units }} units · {{ p.sales | number:'1.2-2' }}</li> }</ul>
      <h2>Stock alerts</h2><ul>@for (p of r.alerts; track p.productId) {
        <li>{{ p.name }} · {{ p.state }} · Available: {{ p.available }} · Reorder level: {{ p.reorderLevel }}</li> }</ul>
    }</main>`,
})
export class DashboardPage {
  private readonly api = inject(AdminApi);
  private readonly destroy = inject(DestroyRef);
  readonly report = signal<Report | null>(null);
  readonly failed = signal(false);
  readonly busy = signal(false);
  constructor() { this.load(); }
  load() {
    this.busy.set(true); this.failed.set(false);
    this.api.report().pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: r => { this.report.set(r); this.busy.set(false); },
      error: () => { this.failed.set(true); this.busy.set(false); },
    });
  }
}
