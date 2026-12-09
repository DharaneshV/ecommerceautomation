import { authGuard } from './auth';
import { AuthPage } from './auth-page';
import { Shop } from './shop';
import { Routes } from '@angular/router';
import { Overview } from './overview';
import { CatalogPage } from './catalog';

export const routes: Routes = [
  { path: '', component: Overview },
  { path: 'register', component: AuthPage, data: { register: true } },
  { path: 'login', component: AuthPage },
  { path: 'shop', component: Shop, canActivate: [authGuard] },
  { path: 'categories', component: CatalogPage, canActivate: [authGuard], data: { admin: true, resource: 'categories' } },
  { path: 'products', component: CatalogPage, canActivate: [authGuard], data: { admin: true, resource: 'products' } },
];
