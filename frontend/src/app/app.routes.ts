import { Routes } from '@angular/router';
import { adminGuard, authGuard, guestGuard } from './core/guards/auth.guard';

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
    path: 'onboarding',
    canActivate: [authGuard],
    title: 'NutriFlow — Налаштування профілю',
    loadComponent: () =>
      import('./onboarding/onboarding-wizard/onboarding-wizard').then((m) => m.OnboardingWizard),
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
    loadComponent: () =>
      import('./food-diary/food-diary-page/food-diary-page').then((m) => m.FoodDiaryPage),
  },
  {
    path: 'calculator',
    canActivate: [authGuard],
    title: 'NutriFlow — Калькулятор калорій',
    loadComponent: () =>
      import('./nutrition-goals/nutrition-goals-calculator/nutrition-goals-calculator').then(
        (m) => m.NutritionGoalsCalculator,
      ),
  },
  {
    path: 'water',
    canActivate: [authGuard],
    title: 'NutriFlow — Водний баланс',
    loadComponent: () =>
      import('./water-tracking/water-tracker/water-tracker').then((m) => m.WaterTracker),
  },
  {
    path: 'analytics',
    canActivate: [authGuard],
    title: 'NutriFlow — Аналітика',
    loadComponent: () =>
      import('./analytics/analytics-page/analytics-page').then((m) => m.AnalyticsPage),
  },
  {
    path: 'assistant',
    canActivate: [authGuard],
    title: 'NutriFlow — ШІ-асистент',
    loadComponent: () =>
      import('./ai-assistant/ai-assistant-page/ai-assistant-page').then((m) => m.AiAssistantPage),
  },
  {
    path: 'profile',
    canActivate: [authGuard],
    title: 'NutriFlow — Профіль',
    loadComponent: () =>
      import('./profile/profile-page/profile-page').then((m) => m.ProfilePage),
  },
  {
    path: 'admin',
    canActivate: [authGuard, adminGuard],
    title: 'NutriFlow — Адмінка',
    loadComponent: () =>
      import('./admin/admin-dashboard/admin-dashboard').then((m) => m.AdminDashboard),
  },
  {
    path: '**',
    redirectTo: 'products',
  },
];
