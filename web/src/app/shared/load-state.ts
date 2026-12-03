import { HttpErrorResponse } from '@angular/common/http';
import { Component, ResourceRef, computed, input } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatProgressBar } from '@angular/material/progress-bar';
import { messageOf } from '../api-error';

/** Says that something is loading or why it did not load. */
@Component({
  selector: 'app-load-state',
  imports: [MatButton, MatProgressBar],
  template: `
    @if (error(); as message) {
      <p role="alert">{{ message }}</p>
      @if (canRetry()) {
        <button matButton="outlined" type="button" (click)="of().reload()">Tentar de novo</button>
      }
    } @else if (of().isLoading()) {
      <mat-progress-bar mode="indeterminate" aria-label="Carregando" />
    }
  `,
  styles: `
    :host {
      display: block;
      min-height: 4px;
    }

    p {
      color: var(--mat-sys-error);
    }
  `,
})
export class LoadState {
  readonly of = input.required<Pick<ResourceRef<unknown>, 'error' | 'isLoading' | 'reload'>>();

  protected readonly error = computed(() => {
    const error = this.of().error();
    return error && messageOf(error);
  });
  protected readonly canRetry = computed(() => {
    const error = this.of().error();
    return !(error instanceof HttpErrorResponse && error.status === 404);
  });
}
