import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/guards/auth.guard';

export const routes: Routes = [
  {
    path: 'auth',
    canActivate: [guestGuard],
    children: [
      {
        path: 'login',
        title: 'NutriFlow — Вхід',
        loadComponent: () => import('./auth/login/login').then((m) => m.Login),
      },
      {
        path: 'register',
        title: 'NutriFlow — Реєстрація',
        loadComponent: () => import('./auth/register/register').then((m) => m.Register),
      },
      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'login',
      },
    ],
  },
  {
    path: '',
    pathMatch: 'full',
    redirectTo: 'products',
  },
  {
    path: 'products',
    canActivate: [authGuard],
    title: 'NutriFlow — Каталог продуктів',
    loadComponent: () =>
      import('./products/products-catalog/products-catalog').then((m) => m.ProductsCatalog),
  },
  {
    path: 'diary',
    canActivate: [authGuard],
    title: 'NutriFlow — Щоденник харчування',
    data: {
      title: 'Щоденник харчування',
      icon: 'menu_book',
      description:
        'Тут відображатимуться прийоми їжі, денний підсумок БЖВ та індикатор добового ліміту калорій.',
    },
    loadComponent: () =>
      import('./shared/section-placeholder/section-placeholder').then((m) => m.SectionPlaceholder),
  },
  {
    path: 'calculator',
    canActivate: [authGuard],
    title: 'NutriFlow — Калькулятор калорій',
    data: {
      title: 'Калькулятор норм калорій та БЖВ',
      icon: 'calculate',
      description:
        'Тут буде доступний розрахунок добової норми калорій та макронутрієнтів за параметрами профілю.',
    },
    loadComponent: () =>
      import('./shared/section-placeholder/section-placeholder').then((m) => m.SectionPlaceholder),
  },
  {
    path: 'water',
    canActivate: [authGuard],
    title: 'NutriFlow — Водний баланс',
    data: {
      title: 'Трекер водного балансу',
      icon: 'water_drop',
      description:
        'Тут можна буде відстежувати добове споживання води та прогрес досягнення цілі.',
    },
    loadComponent: () =>
      import('./shared/section-placeholder/section-placeholder').then((m) => m.SectionPlaceholder),
  },
  {
    path: '**',
    redirectTo: 'products',
  },
];
