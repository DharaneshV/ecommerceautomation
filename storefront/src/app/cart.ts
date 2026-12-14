import { problemMessage } from './problem';
import { Component, Injectable, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { AsyncPipe, DecimalPipe } from '@angular/common';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { DestroyRef } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Observable, Subject, catchError, of, shareReplay, startWith, switchMap, tap } from 'rxjs';
import { Auth } from './auth';

export interface CartLine { productId: number; name: string; price: number; stock: number; quantity: number; subtotal: number }
export interface CartView { items: CartLine[]; total: number }

@Injectable({ providedIn: 'root' })
export class CartService {
  private readonly http = inject(HttpClient);
  private readonly refresh = new Subject<void>();
  readonly cart = toObservable(inject(Auth).session).pipe(switchMap(session =>
    session?.role === 'Customer' ? this.refresh.pipe(startWith(undefined), switchMap(() =>
      this.http.get<CartView>('/api/cart').pipe(catchError(() => of(null)))), startWith(null)) : of(null)
  ), shareReplay({ bufferSize: 1, refCount: true }));
  reload() { this.refresh.next(); }
  add(id: number) { return this.changed(this.http.post<CartView>('/api/cart/items/' + id, { quantity: 1 })); }
  update(id: number, quantity: number) {
    return this.changed(this.http.put<CartView>('/api/cart/items/' + id, { quantity }));
  }
  remove(id: number) { return this.changed(this.http.delete<CartView>('/api/cart/items/' + id)); }
  private changed(request: Observable<CartView>) { return request.pipe(tap(() => this.reload())); }
}

@Component({
  imports: [AsyncPipe, DecimalPipe, RouterLink],
  template: `<main><h1>Shopping cart</h1><a routerLink="/shop">Continue shopping</a>
    @if (error()) { <p role="alert">{{ error() }}</p> }
    @if (service.cart | async; as cart) {
      <ul>@for (line of cart.items; track line.productId) {
        <li><strong>{{ line.name }}</strong><span>Unit price {{ line.price | number:'1.2-2' }}</span>
          <label>Quantity <input #qty type="number" min="1" step="1" [value]="line.quantity"></label>
          <button [disabled]="busy()" (click)="change(service.update(line.productId, qty.valueAsNumber))">Update</button>
          <button [disabled]="busy()" (click)="change(service.remove(line.productId))">Remove</button>
          <span>Subtotal {{ line.subtotal | number:'1.2-2' }}</span></li>
      } @empty { <li>Your cart is empty.</li> }</ul><p>Total {{ cart.total | number:'1.2-2' }}</p>
      @if (cart.items.length) { <a routerLink="/checkout">Checkout</a> }
    } @else { <button (click)="service.reload()">Reload cart</button> }</main>`,
})
export class CartPage {
  readonly service = inject(CartService);
  private readonly destroy = inject(DestroyRef);
  readonly busy = signal(false);
  readonly error = signal('');
  change(request: Observable<CartView>) {
    this.busy.set(true); this.error.set('');
    request.pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: () => this.busy.set(false),
      error: (e: HttpErrorResponse) => {
        this.error.set(problemMessage(e, 'Could not update the cart.'));
        this.busy.set(false);
      },
    });
  }
}
