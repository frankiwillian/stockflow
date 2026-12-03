import { Routes } from '@angular/router';
import { ACTIONS, AREAS } from '../../areas';
import { allowed } from '../../auth/guards';
import { ProductForm } from './product-form';
import { ProductList } from './product-list';
import { ProductPage } from './product-page';

const managing = [allowed(ACTIONS.manageProducts)];

export const routes: Routes = [
  { path: '', title: `${AREAS.products.title} · StockFlow`, component: ProductList },
  {
    path: 'novo',
    title: 'Novo produto · StockFlow',
    canActivate: managing,
    component: ProductForm,
  },
  { path: ':id', title: 'Produto · StockFlow', component: ProductPage },
  {
    path: ':id/editar',
    title: 'Editar produto · StockFlow',
    canActivate: managing,
    component: ProductForm,
  },
];
