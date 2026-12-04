import { DatePipe, DecimalPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, computed, inject, input } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { ACTIONS } from '../../areas';
import { Session } from '../../auth/session';
import { OrderSummary, Paged } from '../../shared/api';
import { lastValue } from '../../shared/last-value';
import { LoadState } from '../../shared/load-state';
import { pageNumber } from '../../shared/page-number';
import { Pager } from '../../shared/pager';
import { StatusFilter, optionOf } from '../../shared/status-filter';
import { StatusTag } from '../../shared/status-tag';
import { ORDER_FILTERS, ORDER_STATUS } from './order-status';

@Component({
  selector: 'app-order-list',
  imports: [
    DatePipe,
    DecimalPipe,
    LoadState,
    MatButton,
    Pager,
    RouterLink,
    StatusFilter,
    StatusTag,
  ],
  templateUrl: './order-list.html',
})
export class OrderList {
  /** Query parameters. */
  readonly situacao = input<string>();
  readonly pagina = input(1, { transform: pageNumber });

  protected readonly canManage = inject(Session).can(ACTIONS.manageOrders);
  protected readonly status = ORDER_STATUS;
  protected readonly filters = ORDER_FILTERS;
  protected readonly filter = computed(() => optionOf(ORDER_FILTERS, this.situacao()));
  protected readonly orders = httpResource<Paged<OrderSummary>>(() => {
    const { status } = this.filter();
    return { url: '/api/sales-orders', params: { page: this.pagina(), ...(status && { status }) } };
  });
  protected readonly result = lastValue(this.orders);
}
