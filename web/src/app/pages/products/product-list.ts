import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, inject, input } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatFormField, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { ACTIONS } from '../../areas';
import { Session } from '../../auth/session';
import { Paged, Product } from '../../shared/api';
import { lastValue } from '../../shared/last-value';
import { LoadState } from '../../shared/load-state';
import { pageNumber } from '../../shared/page-number';
import { Pager } from '../../shared/pager';

@Component({
  selector: 'app-product-list',
  imports: [
    CurrencyPipe,
    DecimalPipe,
    LoadState,
    MatButton,
    MatFormField,
    MatInput,
    MatLabel,
    Pager,
    RouterLink,
  ],
  templateUrl: './product-list.html',
  styles: `
    .search {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px;
      margin: 16px 0;
    }

    mat-form-field {
      flex: 1 1 240px;
      max-width: 480px;
    }
  `,
})
export class ProductList {
  private readonly router = inject(Router);

  /** Query parameters. */
  readonly busca = input('', { transform: (value: string | undefined) => value ?? '' });
  readonly pagina = input(1, { transform: pageNumber });

  protected readonly canManage = inject(Session).can(ACTIONS.manageProducts);
  protected readonly products = httpResource<Paged<Product>>(() => ({
    url: '/api/products',
    params: { page: this.pagina(), ...(this.busca() && { search: this.busca() }) },
  }));
  protected readonly result = lastValue(this.products);

  protected search(term: string): void {
    void this.router.navigate(['/produtos'], { queryParams: { busca: term.trim() || null } });
  }
}
