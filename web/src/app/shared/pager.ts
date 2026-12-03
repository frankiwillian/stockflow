import { DecimalPipe } from '@angular/common';
import { Component, ElementRef, computed, input, viewChild } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { Paged } from './api';

/** Goes through the pages by the address, so reload and back keep the place. */
@Component({
  selector: 'app-pager',
  imports: [DecimalPipe, MatButton, RouterLink],
  template: `
    @if (last() > 1 || current() > 1) {
      <nav [attr.aria-label]="label()">
        @if (previous(); as page) {
          <a
            matButton
            [routerLink]="[]"
            [queryParams]="paramsOf(page)"
            queryParamsHandling="merge"
            (click)="goUp()"
            >Anterior</a
          >
        }
        <span #here tabindex="-1">Página {{ current() | number }} de {{ last() | number }}</span>
        @if (current() < last()) {
          <a
            matButton
            [routerLink]="[]"
            [queryParams]="paramsOf(current() + 1)"
            queryParamsHandling="merge"
            (click)="goUp()"
            >Próxima</a
          >
        }
      </nav>
    }
  `,
  styles: `
    nav {
      display: flex;
      align-items: center;
      justify-content: flex-end;
      gap: 8px;
      margin-top: 8px;
      font: var(--mat-sys-body-medium);
    }

    // Not a control: it only holds the focus between the two links.
    span:focus {
      outline: none;
    }
  `,
})
export class Pager {
  readonly result = input.required<Paged<unknown>>();
  readonly label = input('Páginas');
  /** What to show from its start in the next page. */
  readonly above = input.required<HTMLElement>();

  private readonly here = viewChild<ElementRef<HTMLElement>>('here');

  protected readonly current = computed(() => this.result().page);
  protected readonly last = computed(() =>
    Math.max(1, Math.ceil(this.result().totalCount / this.result().pageSize)),
  );
  /** From a page that does not exist anymore, the way back is the last one. */
  protected readonly previous = computed(() => Math.min(this.current() - 1, this.last()));

  protected paramsOf(page: number) {
    return { pagina: page > 1 ? page : null };
  }

  protected goUp(): void {
    // In the first and in the last page, the link that was used disappears.
    this.here()?.nativeElement.focus({ preventScroll: true });
    this.above().scrollIntoView?.();
  }
}
