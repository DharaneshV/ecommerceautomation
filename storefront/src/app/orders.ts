import { problemMessage } from './problem';
import { Component, DestroyRef, Injectable, InjectionToken, inject, signal } from '@angular/core';
import { AsyncPipe, DecimalPipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { AbstractControl, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { BehaviorSubject, catchError, of, startWith, switchMap } from 'rxjs';
import { CartService } from './cart';

interface Receipt { id: number; total: number; status: string }
interface Order extends Receipt {
  deliveryAddress: string; payment: { status: string };
  items: { productId: number; name: string; quantity: number; unitPrice: number }[];
}
export const ORDER_PATH = new InjectionToken<string>('Order collection', {
  providedIn: 'root', factory: () => '/orders',
});
@Injectable({ providedIn: 'root' })
export class OrderService {
  private readonly http = inject(HttpClient);
  place(deliveryAddress: string, simulation: string) {
    return this.http.post<Receipt>('/api/orders', { deliveryAddress, simulation });
  }
  readonly path = inject(ORDER_PATH);
  history() { return this.http.get<Receipt[]>('/api' + this.path); }
  detail(id: number) { return this.http.get<Order>('/api' + this.path + '/' + id); }
  cancel(id: number) { return this.http.post<void>('/api' + this.path + '/' + id + '/cancel', {}); }
}
function message(error: HttpErrorResponse) {
  return problemMessage(error, 'Request failed. Check order history before retrying.');
}

@Component({
  imports: [AsyncPipe, DecimalPipe, ReactiveFormsModule, RouterLink],
  template: `<main><h1>Checkout</h1><a routerLink="/cart">Back to cart</a>
    @if (cart.cart | async; as summary) {
      <h2>Order summary</h2><ul>@for (line of summary.items; track line.productId) {
        <li>{{ line.name }} × {{ line.quantity }} · {{ line.subtotal | number:'1.2-2' }}</li>
      }</ul><p>Total {{ summary.total | number:'1.2-2' }}</p>
      <form [formGroup]="form" (ngSubmit)="submit()"><fieldset [disabled]="busy()">
        <label>Delivery address <textarea formControlName="address" autocomplete="street-address"></textarea></label>
        @if (form.controls.address.touched && form.controls.address.invalid) {
          <p role="alert">Enter a delivery address of 8 to 300 characters.</p>
        }
        <label for="simulation">Payment simulation</label><select id="simulation" formControlName="simulation">
          <option value="approve">Approve</option><option value="decline">Decline</option>
        </select><button [disabled]="!summary.items.length">Place order</button>
      </fieldset></form>
    } @else { <button (click)="cart.reload()">Reload summary</button> }
    @if (error()) { <p role="alert">{{ error() }}</p> }</main>`,
})
export class CheckoutPage {
  readonly cart = inject(CartService);
  private readonly orders = inject(OrderService);
  private readonly router = inject(Router);
  private readonly destroy = inject(DestroyRef);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly form = inject(FormBuilder).nonNullable.group({
    address: ['', [Validators.required, (control: AbstractControl<string>) => {
      const size = control.value.trim().length;
      return size < 8 || size > 300 ? { addressLength: true } : null;
    }]], simulation: ['approve', Validators.required],
  });
  submit() {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.busy()) return;
    this.busy.set(true); this.error.set('');
    const values = this.form.getRawValue();
    this.orders.place(values.address.trim(), values.simulation).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: receipt => {
        this.cart.reload();
        void this.router.navigate(['/orders', receipt.id], { queryParams: { placed: 1 } });
      },
      error: err => { this.error.set(message(err)); this.busy.set(false); },
    });
  }
}

@Component({
  imports: [AsyncPipe, DecimalPipe, RouterLink],
  template: `<main><h1>{{ service.path === '/admin/orders' ? 'Manage Orders' : 'Order history' }}</h1>@if (history | async; as orders) {
    <ul>@for (order of orders; track order.id) {
      <li><a [routerLink]="[service.path, order.id]">Order #{{ order.id }}</a> · {{ order.status }} · {{ order.total | number:'1.2-2' }}</li>
    } @empty { <li>No orders yet.</li> }</ul>
  } @else if (error()) { <p role="alert">{{ error() }}</p><button (click)="load()">Retry order history</button>
  } @else { <p role="status">Loading order history…</p> }</main>`,
})
export class OrderHistory {
  readonly service = inject(OrderService);
  private readonly reads = new BehaviorSubject<void>(undefined);
  readonly error = signal('');
  readonly history = this.reads.pipe(switchMap(() => this.service.history().pipe(
    startWith(null), catchError(err => { this.error.set(message(err)); return of(null); }))));
  load() { this.error.set(''); this.reads.next(); }
}

@Component({
  imports: [AsyncPipe, DecimalPipe, RouterLink],
  template: `<main><a [routerLink]="service.path">{{ service.path === '/admin/orders' ? 'Manage Orders' : 'Order history' }}</a>
    @if (detail | async; as order) {
      <h1>Order #{{ order.id }}</h1>@if (placed && order.status === 'Placed') { <p>Order confirmed.</p> }
      <p>Order status: {{ order.status }}</p><p>Payment: {{ order.payment.status }}</p><p>Deliver to: {{ order.deliveryAddress }}</p>
      <ul>@for (item of order.items; track item.productId) {
        <li>{{ item.name }} × {{ item.quantity }} at {{ item.unitPrice | number:'1.2-2' }}</li>
      }</ul><p>Total {{ order.total | number:'1.2-2' }}</p>
      @if (order.status === 'Placed' && order.payment.status === 'Approved') {
        <button [disabled]="busy()" (click)="cancel(order.id)">Cancel order</button>
      }
    } @else if (!error()) { <p role="status">Loading order…</p> }
    @if (error()) { <p role="alert">{{ error() }}</p><button (click)="reload()">Reload order</button> }</main>`,
})
export class OrderDetail {
  private readonly route = inject(ActivatedRoute);
  readonly service = inject(OrderService);
  private readonly destroy = inject(DestroyRef);
  private readonly refresh = new BehaviorSubject<void>(undefined);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly placed = this.route.snapshot.queryParamMap.has('placed');
  readonly detail = this.route.paramMap.pipe(switchMap(params => this.refresh.pipe(
    switchMap(() => this.service.detail(Number(params.get('id'))).pipe(
      catchError(err => { this.error.set(message(err)); return of(null); }))))));
  reload() { this.error.set(''); this.refresh.next(); }
  cancel(id: number) {
    this.busy.set(true); this.error.set('');
    this.service.cancel(id).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: () => { this.refresh.next(); this.busy.set(false); },
      error: err => { this.error.set(message(err)); this.busy.set(false); },
    });
  }
}
