import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';

@Component({
  selector: 'app-overview',
  template: `<main><h1>Order management</h1><p role="status">API status: {{ status() }}</p></main>`,
})
export class Overview {
  protected readonly status = signal('connecting');

  constructor() {
    inject(HttpClient).get<{ status: string }>('/api/health').subscribe({
      next: response => this.status.set(response.status),
      error: () => this.status.set('unavailable'),
    });
  }
}
