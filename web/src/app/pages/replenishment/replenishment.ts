import { DatePipe, DecimalPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Paged, Replenishment, ReplenishmentStatus } from '../../shared/api';
import { lastValue } from '../../shared/last-value';
import { LoadState } from '../../shared/load-state';
import { pageNumber } from '../../shared/page-number';
import { Pager } from '../../shared/pager';
import { Status, StatusTag } from '../../shared/status-tag';

const STATUS: Record<ReplenishmentStatus, Status> = {
  Stockout: { text: 'Ruptura', icon: 'stockout', tone: 'bad' },
  Attention: { text: 'Atenção', icon: 'attention', tone: 'warn' },
  Ok: { text: 'OK', icon: 'ok', tone: 'good' },
};

/** What is ending, the most urgent first. */
@Component({
  selector: 'app-replenishment',
  imports: [DatePipe, DecimalPipe, LoadState, Pager, RouterLink, StatusTag],
  templateUrl: './replenishment.html',
  styleUrl: './replenishment.scss',
})
export class ReplenishmentPage {
  /** Query parameter. */
  readonly pagina = input(1, { transform: pageNumber });

  protected readonly status = STATUS;
  protected readonly products = httpResource<Paged<Replenishment>>(() => ({
    url: '/api/replenishment',
    params: { page: this.pagina() },
  }));
  protected readonly result = lastValue(this.products);
  protected readonly abcDate = computed(
    () => this.result()?.items.find((item) => item.abcCalculatedAt)?.abcCalculatedAt,
  );

  /** A zero has a reason, and it is not that there is enough. */
  protected whyNoLot(item: Replenishment): string {
    return item.demandSource === 'SalesHistory'
      ? 'Sem vendas em 90 dias'
      : 'Sem demanda para calcular';
  }
}
