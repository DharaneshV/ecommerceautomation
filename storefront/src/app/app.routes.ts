import { Routes } from '@angular/router';
import { Overview } from './overview';
import { CatalogPage } from './catalog';

export const routes: Routes = [
  { path: '', component: Overview },
  { path: 'categories', component: CatalogPage, data: { resource: 'categories' } },
  { path: 'products', component: CatalogPage, data: { resource: 'products' } },
];
