import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    redirectTo: 'products',
  },
  {
    path: 'products',
    title: 'NutriFlow — Каталог продуктів',
    loadComponent: () =>
      import('./products/products-catalog/products-catalog').then(
        (m) => m.ProductsCatalog,
      ),
  },
  {
    path: '**',
    redirectTo: 'products',
  },
];
