import { Component, inject } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { Auth } from './auth';

@Component({
  selector: 'app-root', imports: [RouterLink, RouterOutlet],
  template: `<nav aria-label="Main"><a routerLink="/">Overview</a>
    @if (auth.session(); as user) {
      <a routerLink="/shop">Shop</a>
      @if (user.role === 'Customer') { <a routerLink="/cart">Cart</a><a routerLink="/orders">Orders</a> }
      @if (user.role === 'Admin') { <a routerLink="/admin/orders">Manage Orders</a><a routerLink="/admin/dashboard">Dashboard</a><a routerLink="/admin/inventory">Inventory</a><a routerLink="/categories">Categories</a><a routerLink="/products">Products</a> }
      <button (click)="auth.logout()">Sign out</button>
    } @else { <a routerLink="/login">Sign in</a><a routerLink="/register">Register</a> }
    </nav><router-outlet />`,
})
export class App { readonly auth = inject(Auth); }
