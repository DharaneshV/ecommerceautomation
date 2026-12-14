import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Auth } from './auth';
import { routes } from './app.routes';

it('uses the guarded admin collection for order details and refreshes after cancellation', async () => {
  TestBed.configureTestingModule({ providers: [provideRouter(routes), provideHttpClient(),
    provideHttpClientTesting(), { provide: Auth, useValue: { session: () => ({ role: 'Admin' }) } }] });
  const harness = await RouterTestingHarness.create('/admin/orders/2');
  const http = TestBed.inject(HttpTestingController);
  const path = '/api/admin/orders/2';
  const order = { id: 2, total: 3, status: 'Placed', payment: { status: 'Approved' }, items: [] };
  http.expectOne(path).flush(order);
  harness.detectChanges();
  harness.routeNativeElement!.querySelector('button')!.click();
  http.expectOne({ method: 'POST', url: path + '/cancel' }).flush(null);
  http.expectOne(path).flush({ ...order, status: 'Cancelled', payment: { status: 'Reversed' } });
  harness.detectChanges();
  expect(harness.routeNativeElement!.textContent).toContain('Payment: Reversed');
  expect(harness.routeNativeElement!.querySelector('button')).toBeNull();
  http.verify();
});
