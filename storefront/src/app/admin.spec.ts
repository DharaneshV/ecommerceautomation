import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { DashboardPage, InventoryPage } from './admin';

describe('admin views', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] }));
  it('retains stock on a rejected adjustment and reloads after success', () => {
    const fixture = TestBed.createComponent(InventoryPage);
    const http = TestBed.inject(HttpTestingController);
    const row = { productId: 1, name: 'Pen', available: 1, reorderLevel: 1, state: 'Low' };
    http.expectOne('/api/admin/inventory').flush([row]); fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    const input = page.querySelector('input')!;
    input.value = '-2'; page.querySelector('form button')!.dispatchEvent(new MouseEvent('click'));
    const request = http.expectOne({ method: 'POST', url: '/api/admin/inventory/1/adjust' });
    expect(request.request.body).toEqual({ delta: -2 });
    request.flush('Insufficient stock.', { status: 409, statusText: 'Conflict' }); fixture.detectChanges();
    expect(page.textContent).toContain('Available: 1');
    expect(page.querySelector('[role=alert]')?.textContent).toContain('Insufficient');
    fixture.componentInstance.save(1, 3, true);
    const change = http.expectOne({ method: 'PUT', url: '/api/admin/inventory/1/threshold' });
    expect(change.request.body).toEqual({ reorderLevel: 3 }); change.flush(null);
    http.expectOne('/api/admin/inventory').flush([{ ...row, reorderLevel: 3 }]); fixture.detectChanges();
    expect(page.textContent).toContain('Reorder level: 3'); http.verify();
  });
  it('renders dashboard totals and grouped reports', () => {
    const fixture = TestBed.createComponent(DashboardPage);
    TestBed.inject(HttpTestingController).expectOne('/api/admin/dashboard').flush({
      sales: 4.5, orders: 2, products: 1, customers: 3, statuses: [{ status: 'Placed', count: 1 }],
      productsSold: [{ productId: 1, name: 'Pen', units: 2, sales: 4.5 }], alerts: [],
    });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Sales: 4.50');
    expect(fixture.nativeElement.textContent).toContain('Placed: 1');
    expect(fixture.nativeElement.textContent).toContain('Pen · 2 units');
  });
});
