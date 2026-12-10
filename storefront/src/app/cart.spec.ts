import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Auth } from './auth';
import { CartPage, CartService } from './cart';

describe('shopping cart', () => {
  it('shares server totals and keeps the last valid cart after a rejected edit', async () => {
    TestBed.configureTestingModule({ imports: [CartPage], providers: [provideRouter([]), provideHttpClient(),
      provideHttpClientTesting(), { provide: Auth, useValue: { session: signal({ role: 'Customer' }) } }] });
    const fixture = TestBed.createComponent(CartPage);
    const http = TestBed.inject(HttpTestingController);
    const service = TestBed.inject(CartService);
    const shared = service.cart.subscribe();
    fixture.detectChanges();
    await fixture.whenStable();
    const cart = { items: [{ productId: 3, name: 'Pen', quantity: 2, price: 1.25, stock: 2, subtotal: 2.5 }], total: 2.5 };
    http.expectOne('/api/cart').flush(cart);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Total 2.50');
    fixture.nativeElement.querySelector('input').value = '3';
    fixture.nativeElement.querySelector('li button').click();
    const edit = http.expectOne({ method: 'PUT', url: '/api/cart/items/3' });
    expect(edit.request.body).toEqual({ quantity: 3 });
    edit.flush('Quantity exceeds available stock.', { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role=alert]').textContent).toContain('stock');
    expect(fixture.nativeElement.textContent).toContain('Subtotal 2.50');
    service.add(3).subscribe();
    const add = http.expectOne({ method: 'POST', url: '/api/cart/items/3' });
    expect(add.request.body).toEqual({ quantity: 1 });
    add.flush(cart);
    http.expectOne('/api/cart').flush(cart);
    fixture.nativeElement.querySelectorAll('li button')[1].click();
    http.expectOne({ method: 'DELETE', url: '/api/cart/items/3' }).flush({ items: [], total: 0 });
    http.expectOne('/api/cart').flush({ items: [], total: 0 });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Your cart is empty.');
    shared.unsubscribe();
    http.verify();
  });
});
