import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { OrderHistory } from './orders';

it('recovers order history by repeating only the read', () => {
  TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
  const fixture = TestBed.createComponent(OrderHistory);
  const http = TestBed.inject(HttpTestingController);
  const page = fixture.nativeElement as HTMLElement;
  fixture.detectChanges();
  expect(page.querySelector('[role=status]')?.textContent).toContain('Loading');
  const read = () => http.expectOne({ method: 'GET', url: '/api/orders' });
  read().flush({ requestId: 'fixture-ref' }, { status: 503, statusText: 'Unavailable' });
  fixture.detectChanges();
  expect(page.querySelector('[role=alert]')?.textContent).toContain('fixture-ref');
  page.querySelector('button')!.click();
  fixture.detectChanges();
  expect(page.querySelector('[role=status]')?.textContent).toContain('Loading');
  read().flush([]);
  fixture.detectChanges();
  expect(page.textContent).toContain('No orders yet.');
  http.verify();
});
