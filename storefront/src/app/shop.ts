import { Component, inject } from '@angular/core';
import { AsyncPipe, DecimalPipe } from '@angular/common';
import { CatalogApi } from './catalog-api';

@Component({
  imports: [AsyncPipe, DecimalPipe],
  template: `<main><h1>Shop products</h1>@if (products | async; as items) {
    <ul>@for (item of items; track item.id) { <li>{{ item.name }} · {{ item.price | number:'1.2-2' }}</li> }
    @empty { <li>No products available.</li> }</ul> }</main>`,
})
export class Shop { readonly products = inject(CatalogApi).products(); }
