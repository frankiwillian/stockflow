import { Component, input } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { RouterLink } from '@angular/router';

export interface FilterOption<T> {
  /** In the address. The first option has none. */
  param: string | null;
  text: string;
  /** For the Api. Without it, everything. */
  status?: T;
}

/** The option of the address, which anybody can type. */
export function optionOf<T>(
  options: readonly FilterOption<T>[],
  param: string | undefined,
): FilterOption<T> {
  return options.find((option) => option.param === param) ?? options[0];
}

/** Filters a list by the address, always from its first page. */
@Component({
  selector: 'app-status-filter',
  imports: [MatButton, RouterLink],
  template: `
    <nav aria-label="Filtrar por situação">
      @for (option of options(); track option.param) {
        <a
          [matButton]="option === selected() ? 'tonal' : 'text'"
          [attr.aria-current]="option === selected() ? 'true' : null"
          [routerLink]="[]"
          [queryParams]="{ situacao: option.param }"
          >{{ option.text }}</a
        >
      }
    </nav>
  `,
  styles: `
    nav {
      display: flex;
      flex-wrap: wrap;
      gap: 4px;
      margin: 16px 0 8px;
    }
  `,
})
export class StatusFilter {
  readonly options = input.required<readonly FilterOption<unknown>[]>();
  readonly selected = input.required<FilterOption<unknown>>();
}
