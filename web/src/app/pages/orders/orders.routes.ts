import { Routes } from '@angular/router';
import { ACTIONS, AREAS } from '../../areas';
import { allowed } from '../../auth/guards';
import { OrderForm } from './order-form';
import { OrderList } from './order-list';
import { OrderPage } from './order-page';

export const routes: Routes = [
  { path: '', title: `${AREAS.orders.title} · StockFlow`, component: OrderList },
  {
    path: 'novo',
    title: 'Novo pedido · StockFlow',
    canActivate: [allowed(ACTIONS.manageOrders)],
    component: OrderForm,
  },
  { path: ':id', title: 'Pedido · StockFlow', component: OrderPage },
];
