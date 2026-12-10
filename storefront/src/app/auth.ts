import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, tap, throwError } from 'rxjs';

export interface Session { accessToken: string; expiresAt: string; role: 'Customer' | 'Admin' }
const storageKey = 'commerce.session';

@Injectable({ providedIn: 'root' })
export class Auth {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly current = signal<Session | null>(null);
  readonly session = this.current.asReadonly();
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    try {
      const saved = JSON.parse(sessionStorage.getItem(storageKey) ?? 'null');
      if (saved) this.accept(saved);
    } catch { this.clear(); }
  }

  register(email: string, password: string) {
    return this.http.post('/api/auth/register', { email, password });
  }

  login(email: string, password: string) {
    return this.http.post<Session>('/api/auth/login', { email, password }).pipe(tap(value => this.accept(value)));
  }

  private accept(value: Session) {
    const remaining = Date.parse(value.expiresAt) - Date.now();
    if (!Number.isFinite(remaining) || remaining <= 0 || !value.accessToken ||
        !['Admin', 'Customer'].includes(value.role)) { this.clear(); return; }
    clearTimeout(this.timer);
    this.current.set(value);
    sessionStorage.setItem(storageKey, JSON.stringify(value));
    this.timer = setTimeout(() => this.logout(), remaining);
  }

  private clear() {
    clearTimeout(this.timer);
    this.current.set(null);
    sessionStorage.removeItem(storageKey);
  }

  logout() { this.clear(); void this.router.navigateByUrl('/login'); }
}

export const authGuard: CanActivateFn = route => {
  const session = inject(Auth).session();
  const router = inject(Router);
  if (!session) return router.parseUrl('/login');
  if (route.data['customer'] && session.role !== 'Customer') return router.parseUrl('/shop');
  return route.data['admin'] && session.role !== 'Admin' ? router.parseUrl('/shop') : true;
};

export const bearer: HttpInterceptorFn = (request, next) => {
  const auth = inject(Auth);
  const token = auth.session()?.accessToken;
  if (!token || !request.url.startsWith('/api/') || request.url.startsWith('/api/auth/login')) return next(request);
  return next(request.clone({ setHeaders: { Authorization: 'Bearer ' + token } })).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status === 401 && auth.session()?.accessToken === token) auth.logout();
      return throwError(() => error);
    }),
  );
};
