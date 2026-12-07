import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';

describe('order management home', () => {
  beforeEach(() => TestBed.configureTestingModule({
    providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
  }));

  for (const online of [true, false]) {
    it(`shows the API state when online is ${online}`, async () => {
      const harness = await RouterTestingHarness.create('/');
      const http = TestBed.inject(HttpTestingController);
      const request = http.expectOne({ method: 'GET', url: '/api/health' });
      if (online) request.flush({ status: 'online' });
      else request.flush(null, { status: 503, statusText: 'Unavailable' });
      harness.detectChanges();
      expect(harness.routeNativeElement?.querySelector('[role=status]')?.textContent)
        .toContain(online ? 'online' : 'unavailable');
      http.verify();
    });
  }
});
