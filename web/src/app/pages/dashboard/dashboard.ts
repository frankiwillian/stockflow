import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, computed } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AbcReport, Paged, Replenishment, StockReport } from '../../shared/api';
import { lastValue } from '../../shared/last-value';
import { LoadState } from '../../shared/load-state';
import { REPLENISHMENT_STATUS } from '../../shared/replenishment-status';
import { StatusTag } from '../../shared/status-tag';
import { AbcChart } from './abc-chart';

/** The company at a glance. Each part loads and fails by itself. */
@Component({
  selector: 'app-dashboard',
  imports: [AbcChart, CurrencyPipe, DatePipe, DecimalPipe, LoadState, RouterLink, StatusTag],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss',
})
export class DashboardPage {
  protected readonly status = REPLENISHMENT_STATUS;

  protected readonly stockReport = httpResource<StockReport>(() => '/api/reports/stock');
  protected readonly stock = lastValue(this.stockReport);

  // The list starts with the most urgent ones, so the first five are enough.
  protected readonly replenishment = httpResource<Paged<Replenishment>>(() => ({
    url: '/api/replenishment',
    params: { page: 1, pageSize: 5 },
  }));
  protected readonly urgent = lastValue(this.replenishment);
  protected readonly atRisk = computed(() =>
    this.urgent()?.items.filter((item) => item.status !== 'Ok'),
  );

  protected readonly abcReport = httpResource<AbcReport>(() => ({
    url: '/api/reports/abc',
    params: { page: 1, pageSize: 20 },
  }));
  protected readonly abc = lastValue(this.abcReport);
  /** Products without sales are in the curve too, but have nothing to draw. */
  protected readonly sold = computed(
    () => this.abc()?.products.items.filter((item) => item.consumptionValue > 0) ?? [],
  );
}
