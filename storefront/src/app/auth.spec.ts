import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Auth, bearer } from './auth';
import { routes } from './app.routes';

describe('identity navigation', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [provideRouter(routes),
      provideHttpClient(withInterceptors([bearer])), provideHttpClientTesting()] });
  });
  afterEach(() => { sessionStorage.clear(); });

  it('sends an anonymous visitor to sign-in', async () => {
    await RouterTestingHarness.create('/categories');
    expect(TestBed.inject(Router).url).toBe('/login');
  });

  it('redirects a customer to the shop and authenticates its API request', async () => {
    const auth = TestBed.inject(Auth);
    const http = TestBed.inject(HttpTestingController);
    auth.login('customer@example.test', 'fixture').subscribe();
    http.expectOne('/api/auth/login').flush({ role: 'Customer', accessToken: 'sample',
      expiresAt: new Date(Date.now() + 30000).toISOString() });
    await RouterTestingHarness.create('/products');
    expect(TestBed.inject(Router).url).toBe('/shop');
    http.expectOne('/api/categories').flush([]);
    const products = http.expectOne(req => req.url === '/api/browse');
    expect(products.request.headers.get('Authorization')).toBe('Bearer sample');
    products.flush({ items: [], total: 0 });
    TestBed.inject(HttpClient).get('https://example.test/resource').subscribe();
    const external = http.expectOne('https://example.test/resource');
    expect(external.request.headers.has('Authorization')).toBe(false);
    external.flush({});
    http.verify();
  });

  it('discards an expired session on reload', async () => {
    sessionStorage.setItem('commerce.session', JSON.stringify({ role: 'Admin', accessToken: 'expired', expiresAt: new Date(0) }));
    await RouterTestingHarness.create('/categories');
    expect(TestBed.inject(Router).url).toBe('/login');
    expect(sessionStorage.getItem('commerce.session')).toBeNull();
  });
});
