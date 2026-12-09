import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Auth } from './auth';

@Component({
  imports: [FormsModule, RouterLink],
  template: `<main><h1>{{ register ? 'Register' : 'Sign in' }}</h1>
    @if (created) { <p role="status">Account created. Sign in to continue.</p> }
    <form #form="ngForm" (ngSubmit)="submit()"><fieldset [disabled]="busy()">
      <label>Email <input type="email" name="email" email required maxlength="254" autocomplete="username" [(ngModel)]="email"></label>
      <label>Password <input type="password" name="password" required [minlength]="register ? 12 : 1" maxlength="128"
        [autocomplete]="register ? 'new-password' : 'current-password'" [(ngModel)]="password"></label>
      @if (register) { <p>Use 12 to 128 characters.</p> }
      <button [disabled]="form.invalid">{{ register ? 'Create account' : 'Sign in' }}</button>
    </fieldset></form>
    @if (error()) { <p role="alert">{{ error() }}</p> }
    @if (!register) { <a routerLink="/register">Create an account</a> }
    </main>`,
})
export class AuthPage {
  private readonly route = inject(ActivatedRoute);
  readonly register = this.route.snapshot.data['register'] === true;
  readonly created = this.route.snapshot.queryParamMap.has('created');
  private readonly auth = inject(Auth);
  private readonly router = inject(Router);
  readonly error = signal('');
  readonly busy = signal(false);
  email = '';
  password = '';

  submit() {
    this.error.set('');
    this.busy.set(true);
    const request = this.register ? this.auth.register(this.email, this.password) : this.auth.login(this.email, this.password);
    request.subscribe({
      next: () => void this.router.navigateByUrl(this.register ? '/login?created=1' :
        this.auth.session()?.role === 'Admin' ? '/products' : '/shop'),
      error: () => {
        this.busy.set(false);
        this.error.set(this.register ? 'Registration failed. Check your email and password.' : 'Sign-in failed. Check your credentials.');
      },
    });
  }
}
