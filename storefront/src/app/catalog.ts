import { problemMessage } from './problem';
import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { forkJoin } from 'rxjs';
import { CatalogApi, Category, Product, Resource } from './catalog-api';

@Component({
  imports: [FormsModule, DecimalPipe],
  templateUrl: './catalog.html',
})
export class CatalogPage {
  private readonly api = inject(CatalogApi);
  readonly resource: Resource = inject(ActivatedRoute).snapshot.data['resource'];
  readonly isProduct = this.resource === 'products';
  readonly label = this.isProduct ? 'product' : 'category';
  readonly categories = signal<Category[]>([]);
  readonly products = signal<Product[]>([]);
  readonly error = signal('');
  readonly busy = signal(false);
  editing: number | null = null;
  pendingDelete: Category | null = null;
  name = '';
  price: number | null = null;
  categoryId: number | null = null;

  constructor() { this.refresh(); }

  refresh() {
    this.busy.set(true);
    const request = this.isProduct
      ? forkJoin({ categories: this.api.categories(), products: this.api.products() })
      : forkJoin({ categories: this.api.categories() });
    request.subscribe({
      next: result => {
        this.categories.set(result.categories);
        if ('products' in result) this.products.set(result.products as Product[]);
        this.busy.set(false);
      },
      error: error => this.fail(error),
    });
  }

  categoryName(id: number) { return this.categories().find(c => c.id === id)?.name; }

  edit(item: Category, product?: Product) {
    this.clear();
    this.editing = item.id;
    this.name = item.name;
    this.price = product?.price ?? null;
    this.categoryId = product?.categoryId ?? null;
  }

  clear() {
    this.editing = null;
    this.pendingDelete = null;
    this.name = '';
    this.price = this.categoryId = null;
    this.error.set('');
  }

  save() {
    const name = this.name.trim();
    if (!name) { this.error.set('Enter a name.'); return; }
    if (this.isProduct && (this.price === null || this.categoryId === null)) return;
    const input = this.isProduct ? { name, price: this.price!, categoryId: this.categoryId! } : { name };
    this.busy.set(true);
    this.api.save(this.resource, this.editing, input).subscribe({
      next: () => { this.clear(); this.refresh(); },
      error: error => this.fail(error),
    });
  }

  remove(item: Category) {
    this.busy.set(true);
    this.api.remove(this.resource, item.id).subscribe({
      next: () => { this.clear(); this.refresh(); },
      error: error => { this.pendingDelete = null; this.fail(error); },
    });
  }

  private fail(error: HttpErrorResponse) {
    this.error.set(problemMessage(error, error.status === 404 ? 'This item no longer exists.' : 'Catalog request failed. Refresh and try again.'));
    this.busy.set(false);
  }
}
