import { Routes } from '@angular/router';
import { AREAS } from './areas';
import { allowed, signedIn, signedOut } from './auth/guards';
import { Shell } from './layout/shell';
import { Home } from './pages/home/home';
import { Notice } from './pages/notice/notice';

const { products, replenishment, orders, suggestions, dashboard } = AREAS;

export const routes: Routes = [
  {
    path: 'entrar',
    title: 'Entrar · StockFlow',
    canActivate: [signedOut],
    loadComponent: () => import('./pages/login/login').then((page) => page.Login),
  },
  {
    path: '',
    component: Shell,
    canActivate: [signedIn],
    children: [
      { path: '', pathMatch: 'full', title: 'StockFlow', component: Home },
      {
        path: products.path,
        canActivate: [allowed(products)],
        loadChildren: () => import('./pages/products/products.routes').then((file) => file.routes),
      },
      {
        path: replenishment.path,
        title: `${replenishment.title} · StockFlow`,
        canActivate: [allowed(replenishment)],
        loadComponent: () =>
          import('./pages/replenishment/replenishment').then((page) => page.ReplenishmentPage),
      },
      {
        path: orders.path,
        canActivate: [allowed(orders)],
        loadChildren: () => import('./pages/orders/orders.routes').then((file) => file.routes),
      },
      {
        path: suggestions.path,
        title: `${suggestions.title} · StockFlow`,
        canActivate: [allowed(suggestions)],
        loadComponent: () =>
          import('./pages/suggestions/suggestions').then((page) => page.SuggestionsPage),
      },
      {
        path: dashboard.path,
        title: `${dashboard.title} · StockFlow`,
        canActivate: [allowed(dashboard)],
        loadComponent: () =>
          import('./pages/dashboard/dashboard').then((page) => page.DashboardPage),
      },
      {
        path: 'sem-acesso',
        title: 'Sem acesso · StockFlow',
        component: Notice,
        data: {
          title: 'Sem acesso',
          text: 'O seu perfil não pode abrir esta página. Se precisar dela, fale com o gestor da sua empresa.',
        },
      },
      {
        path: '**',
        title: 'Página não encontrada · StockFlow',
        component: Notice,
        data: {
          title: 'Página não encontrada',
          text: 'O endereço está errado ou a página não existe mais.',
        },
      },
    ],
  },
];
