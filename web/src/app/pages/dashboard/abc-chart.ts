import { DecimalPipe } from '@angular/common';
import { Component, computed, input, linkedSignal } from '@angular/core';
import { AbcProduct } from '../../shared/api';

/**
 * The part of each product (bars) and the sum until it (line), in percent of the same total, so one scale
 * is enough. The positions are in percent too: the chart follows the width of the page and the text does not shrink.
 */
@Component({
  selector: 'app-abc-chart',
  imports: [DecimalPipe],
  templateUrl: './abc-chart.html',
  styleUrl: './abc-chart.scss',
})
export class AbcChart {
  readonly products = input.required<AbcProduct[]>();

  protected readonly ticks = [0, 20, 40, 60, 80, 100];
  protected readonly band = computed(() => 100 / this.products().length);
  protected readonly points = computed(() =>
    this.products().map((product, index) => ({
      product,
      left: index * this.band(),
      center: (index + 0.5) * this.band(),
      bar: 100 - product.percentage,
      line: 100 - product.cumulativePercentage,
    })),
  );
  protected readonly last = computed(() => this.points().at(-1)!);

  /** The product under the mouse, the finger or the keyboard. Another list starts without one. */
  protected readonly activeIndex = linkedSignal<AbcProduct[], number | null>({
    source: this.products,
    computation: () => null,
  });
  protected readonly active = computed(() => {
    const index = this.activeIndex();
    return index === null ? undefined : this.points()[index];
  });

  protected leave(event: PointerEvent): void {
    // A finger leaves as soon as it taps, and the numbers would go away with it.
    if (event.pointerType === 'mouse') {
      this.activeIndex.set(null);
    }
  }

  protected move(event: KeyboardEvent): void {
    // Such as Alt + left, which goes back in the browser.
    if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) {
      return;
    }

    const end = this.products().length - 1;
    const now = this.activeIndex();
    const next = {
      ArrowRight: Math.min((now ?? -1) + 1, end),
      ArrowLeft: Math.max((now ?? 1) - 1, 0),
      Home: 0,
      End: end,
      Escape: null,
    }[event.key];
    if (next !== undefined) {
      event.preventDefault();
      this.activeIndex.set(next);
    }
  }
}
