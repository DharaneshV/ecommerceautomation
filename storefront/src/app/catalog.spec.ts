import { Auth } from './auth';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';
import { CatalogPage } from './catalog';

describe('catalog routes', () => {
  beforeEach(() => TestBed.configureTestingModule({
    providers: [{ provide: Auth, useValue: { session: () => ({ role: 'Admin' }) } }, provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
  }));

  for (const resource of ['products', 'categories']) {
    it('lists, creates, edits and deletes ' + resource, async () => {
      const harness = await RouterTestingHarness.create();
      const page = await harness.navigateByUrl('/' + resource, CatalogPage);
      const http = TestBed.inject(HttpTestingController);
      const category = { name: 'Office', id: 2 };
      const item = resource === 'categories' ? category : { id: 3, name: 'Pen', categoryId: 2, price: 2 };
      function load() {
        http.expectOne({ method: 'GET', url: '/api/categories' }).flush([category]);
        if (resource === 'products') http.expectOne({ method: 'GET', url: '/api/products' }).flush([item]);
        harness.detectChanges();
      }
      load();
      expect(harness.routeNativeElement?.textContent).toContain(item.name);
      page.name = item.name;
      page.price = 2;
      page.categoryId = 2;
      page.save();
      const create = http.expectOne({ method: 'POST', url: '/api/' + resource });
      expect(create.request.body).toEqual(resource === 'categories' ? { name: 'Office' } : { name: 'Pen', price: 2, categoryId: 2 });
      create.flush(item);
      load();
      page.edit(item, 'price' in item ? item : undefined);
      page.name = 'Changed';
      page.save();
      const update = http.expectOne({ method: 'PUT', url: '/api/' + resource + '/' + item.id });
      expect(update.request.body.name).toBe('Changed');
      update.flush(item);
      load();
      page.remove(item);
      http.expectOne({ method: 'DELETE', url: '/api/' + resource + '/' + item.id })
        .flush('This item changed.', { status: 409, statusText: 'Conflict' });
      harness.detectChanges();
      expect(harness.routeNativeElement?.querySelector('[role=alert]')?.textContent).toContain('This item changed.');
      http.verify();
    });
  }
});
