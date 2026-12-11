import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { of } from 'rxjs';
import { CartService } from './cart';
import { CheckoutPage } from './orders';

describe('checkout', () => {
  it('renders the server summary, validates the address and retains the form on a decline', () => {
    const summary = { total: 6.5, items: [{ productId: 1, name: 'Notebook', quantity: 2, subtotal: 6.5 }] };
    TestBed.configureTestingModule({ imports: [CheckoutPage], providers: [provideRouter([]), provideHttpClient(),
      provideHttpClientTesting(), { provide: CartService, useValue: { cart: of(summary) } }] });
    const fixture = TestBed.createComponent(CheckoutPage);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    expect(page.textContent).toContain('Notebook × 2');
    expect(page.textContent).toContain('Total 6.50');
    page.querySelector('button')!.click();
    fixture.detectChanges();
    expect(page.querySelector('[role=alert]')?.textContent).toContain('8 to 300');
    http.expectNone('/api/orders');
    fixture.componentInstance.form.setValue({ address: ' 10 Market Street ', simulation: 'decline' });
    page.querySelector('button')!.click();
    const request = http.expectOne({ method: 'POST', url: '/api/orders' });
    expect(request.request.body).toEqual({ deliveryAddress: '10 Market Street', simulation: 'decline' });
    request.flush('Simulated payment declined.', { status: 422, statusText: 'Declined' });
    fixture.detectChanges();
    expect(page.textContent).toContain('Simulated payment declined.');
    expect(page.textContent).toContain('Total 6.50');
    expect(fixture.componentInstance.busy()).toBe(false);
    http.verify();
  });
});
