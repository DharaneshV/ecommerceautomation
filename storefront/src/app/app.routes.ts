import { InventoryPage, DashboardPage } from './admin';
import { CheckoutPage, OrderDetail, OrderHistory, OrderService, ORDER_PATH } from './orders';
import { CartPage } from './cart';
import { authGuard } from './auth';
import { AuthPage } from './auth-page';
import { ProductDetails, Shop } from './shop';
import { Routes } from '@angular/router';
import { Overview } from './overview';
import { CatalogPage } from './catalog';

export const routes: Routes = [
  { path: '', component: Overview },
  { path: 'register', component: AuthPage, data: { register: true } },
  { path: 'login', component: AuthPage },
  { path: 'cart', component: CartPage, canActivate: [authGuard], data: { customer: true } },
  { path: 'checkout', component: CheckoutPage, canActivate: [authGuard], data: { customer: true } },
  { path: 'orders', component: OrderHistory, canActivate: [authGuard], data: { customer: true } },
  { path: 'orders/:id', component: OrderDetail, canActivate: [authGuard], data: { customer: true } },
  { path: 'shop', component: Shop, canActivate: [authGuard] },
  { path: 'shop/:id', component: ProductDetails, canActivate: [authGuard] },
  { path: 'admin/orders', canActivate: [authGuard], data: { admin: true },
    providers: [OrderService, { provide: ORDER_PATH, useValue: '/admin/orders' }],
    children: [{ path: '', component: OrderHistory }, { path: ':id', component: OrderDetail }] },
  { path: 'admin/inventory', component: InventoryPage, canActivate: [authGuard], data: { admin: true } },
  { path: 'admin/dashboard', component: DashboardPage, canActivate: [authGuard], data: { admin: true } },
  { path: 'categories', component: CatalogPage, canActivate: [authGuard], data: { admin: true, resource: 'categories' } },
  { path: 'products', component: CatalogPage, canActivate: [authGuard], data: { admin: true, resource: 'products' } },
];
