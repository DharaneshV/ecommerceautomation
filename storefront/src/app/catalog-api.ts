import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

export interface Category { id: number; name: string }
export interface Product extends Category { categoryId: number; price: number }
export type Resource = 'categories' | 'products';
type Input = { name: string } | Omit<Product, 'id'>;

@Injectable({ providedIn: 'root' })
export class CatalogApi {
  private readonly http = inject(HttpClient);
  categories() { return this.http.get<Category[]>('/api/categories'); }
  products() { return this.http.get<Product[]>('/api/products'); }
  save(resource: Resource, id: number | null, input: Input) {
    const url = '/api/' + resource;
    return id === null ? this.http.post(url, input) : this.http.put(url + '/' + id, input);
  }
  remove(resource: Resource, id: number) {
    return this.http.delete('/api/' + resource + '/' + id);
  }
}
