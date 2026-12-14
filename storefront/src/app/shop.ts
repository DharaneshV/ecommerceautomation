import { problemMessage } from './problem';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Auth } from './auth';
import { CartService } from './cart';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { AsyncPipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { BehaviorSubject, catchError, of, switchMap } from 'rxjs';
import { CatalogApi, Product } from './catalog-api';

interface Results { total: number; items: Product[] }
@Component({
  imports: [FormsModule, AsyncPipe, DecimalPipe, RouterLink],
  template: `<main><h1>Shop products</h1>
    <form ngNativeValidate (ngSubmit)="load(1)"><fieldset><legend>Find products</legend>
      <label>Keyword <input name="keyword" [(ngModel)]="keyword"></label>
      <label for="filter-category">Category</label><select id="filter-category" name="category" [(ngModel)]="category">
        <option value="">All categories</option>@for (c of categories | async; track c.id) { <option [value]="c.id">{{ c.name }}</option> }
      </select>
      <label>Minimum price <input type="number" min="0" step=".01" name="min" [(ngModel)]="min"></label>
      <label>Maximum price <input type="number" min="0" step=".01" name="max" [(ngModel)]="max"></label>
      <label for="sort">Sort by</label><select id="sort" name="sort" [(ngModel)]="sort">
        <option value="name">Name A–Z</option><option value="name-desc">Name Z–A</option>
        <option value="price">Lowest price</option><option value="price-desc">Highest price</option>
      </select><button>Search</button></fieldset></form>
    @if (results | async; as result) {
      @if (result.total < 0) { <p role="alert">Search failed. Check the price range and try again.</p> }
      @else { <p>{{ result.total }} products</p><ul>@for (item of result.items; track item.id) {
        <li><a [routerLink]="['/shop', item.id]">{{ item.name }}</a> · {{ item.price | number:'1.2-2' }}</li>
      } @empty { <li>No products available.</li> }</ul>
      <button [disabled]="page === 1" (click)="turn(page - 1)">Previous</button>
      <span> Page {{ page }} </span><button [disabled]="page * 12 >= result.total" (click)="turn(page + 1)">Next</button> }
    }</main>`,
})
export class Shop {
  private readonly http = inject(HttpClient);
  readonly categories = inject(CatalogApi).categories();
  keyword = ''; category = ''; sort = 'name';
  min: number | null = null; max: number | null = null;
  page = 1;
  private readonly query = new BehaviorSubject<Record<string, string>>({ page: '1', sort: 'name' });
  readonly results = this.query.pipe(switchMap(params => this.http.get<Results>('/api/browse', { params })
    .pipe(catchError(() => of({ total: -1, items: [] })))));
  load(page: number) {
    this.page = page;
    const params: Record<string, string> = { page: String(page), sort: this.sort };
    if (this.keyword.trim()) params['keyword'] = this.keyword.trim();
    if (this.category) params['categoryId'] = this.category;
    if (this.min !== null) params['minPrice'] = String(this.min);
    if (this.max !== null) params['maxPrice'] = String(this.max);
    this.query.next(params);
  }
  turn(page: number) { this.page = page; this.query.next({ ...this.query.value, page: String(page) }); }
}

@Component({
  imports: [AsyncPipe, DecimalPipe, RouterLink],
  template: `<main><a routerLink="/shop">Back to shop</a>
    @if (product | async; as item) {
      @if (item.id) { <h1>{{ item.name }}</h1><p>Price {{ item.price | number:'1.2-2' }}</p><p>Available stock: {{ item.stock }}</p>
        @if (auth.session()?.role === 'Customer') {
          <button [disabled]="busy() || item.stock < 1" (click)="add(item.id)">Add to cart</button>
          <a routerLink="/cart">View cart</a><p role="status">{{ message() }}</p>
        } }
      @else { <p role="alert">Product unavailable.</p> }
    }</main>`,
})
export class ProductDetails {
  readonly auth = inject(Auth);
  private readonly cart = inject(CartService);
  private readonly destroy = inject(DestroyRef);
  readonly message = signal('');
  readonly busy = signal(false);
  add(id: number) {
    this.busy.set(true);
    this.cart.add(id).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: () => { this.message.set('Added to cart.'); this.busy.set(false); },
      error: e => { this.message.set(problemMessage(e, 'Could not add item.')); this.busy.set(false); },
    });
  }
  private readonly http = inject(HttpClient);
  readonly product = inject(ActivatedRoute).paramMap.pipe(switchMap(params =>
    this.http.get<Product & { stock: number }>('/api/products/' + encodeURIComponent(params.get('id') ?? ''))
      .pipe(catchError(() => of({ id: 0, name: '', price: 0, stock: 0 })))));
}
