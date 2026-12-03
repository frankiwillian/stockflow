import { Directive, ElementRef, inject } from '@angular/core';

/** Takes who sent a form with errors to the first one. */
@Directive({ selector: 'form[appFocusInvalid]', host: { '(submit)': 'focus()' } })
export class FocusInvalid {
  private readonly form = inject<ElementRef<HTMLFormElement>>(ElementRef).nativeElement;

  protected focus(): void {
    this.form.querySelector<HTMLElement>('input.ng-invalid')?.focus();
  }
}
