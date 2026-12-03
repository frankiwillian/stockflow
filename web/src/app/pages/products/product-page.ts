import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, inject, input } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { Router, RouterLink } from '@angular/router';
import { ACTIONS } from '../../areas';
import { Session } from '../../auth/session';
import { Paged, Product, StockBalance, StockMovement, productUrl } from '../../shared/api';
import { lastValue } from '../../shared/last-value';
import { LoadState } from '../../shared/load-state';
import { pageNumber } from '../../shared/page-number';
import { Pager } from '../../shared/pager';
import { MovementForm } from './movement-form';

const TYPES: Record<StockMovement['type'], string> = {
  Inbound: 'Entrada',
  Outbound: 'Saída',
  Adjustment: 'Ajuste',
  Sale: 'Venda',
};

/** A product, its stock and what happened to it. */
@Component({
  selector: 'app-product-page',
  imports: [
    CurrencyPipe,
    DatePipe,
    DecimalPipe,
    LoadState,
    MatButton,
    MovementForm,
    Pager,
    RouterLink,
  ],
  templateUrl: './product-page.html',
  styleUrl: './product-page.scss',
})
export class ProductPage {
  private readonly router = inject(Router);
  private readonly session = inject(Session);

  readonly id = input.required<string>();
  /** Query parameter: the page of the history. */
  readonly pagina = input(1, { transform: pageNumber });

  protected readonly canManage = this.session.can(ACTIONS.manageProducts);
  protected readonly canMove = this.session.can(ACTIONS.moveStock);
  protected readonly types = TYPES;

  protected readonly product = httpResource<Product>(() => productUrl(this.id()));
  protected readonly balance = httpResource<StockBalance>(() => `${productUrl(this.id())}/stock`);
  protected readonly movements = httpResource<Paged<StockMovement>>(() => ({
    url: `${productUrl(this.id())}/stock/movements`,
    params: { page: this.pagina() },
  }));
  protected readonly history = lastValue(this.movements);

  protected detailsOf({ reason, sourceDocument, user }: StockMovement): string {
    return [reason, sourceDocument, `por ${user}`].filter(Boolean).join(' · ');
  }

  protected refresh(): void {
    this.balance.reload();
    this.movements.reload();
  }

  /** The newest movement is in the first page. */
  protected showNewest(): void {
    this.refresh();
    if (this.pagina() > 1) {
      void this.router.navigate([], {
        queryParams: { pagina: null },
        queryParamsHandling: 'merge',
      });
    }
  }
}
