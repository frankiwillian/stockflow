import { DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  FormGroupDirective,
  ReactiveFormsModule,
} from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField, MatHint, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { firstValueFrom, map } from 'rxjs';
import { messageOf, wasRefused } from '../../api-error';
import { MovementType, StockBalance, productUrl } from '../../shared/api';
import { FocusInvalid } from '../../shared/focus-invalid';
import { positiveInteger, readInteger, refuse, text } from '../../shared/form-rules';

const DONE: Record<MovementType, string> = {
  Inbound: 'Entrada registrada.',
  Outbound: 'Saída registrada.',
  Adjustment: 'Ajuste registrado.',
};

@Component({
  selector: 'app-movement-form',
  imports: [
    DecimalPipe,
    FocusInvalid,
    MatButton,
    MatError,
    MatFormField,
    MatHint,
    MatInput,
    MatLabel,
    ReactiveFormsModule,
  ],
  templateUrl: './movement-form.html',
  styles: `
    form {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(220px, 100%), 1fr));
      gap: 12px 16px;
      margin-top: 16px;
    }

    .whole {
      grid-column: 1 / -1;
      margin: 0;
    }
  `,
})
export class MovementForm {
  private readonly http = inject(HttpClient);

  readonly productId = input.required<string>();
  readonly balance = input<StockBalance>();

  readonly registered = output();
  /** The balance on the screen may not be the real one anymore. */
  readonly outdated = output();

  protected readonly isSending = signal(false);
  protected readonly error = signal('');
  protected readonly done = signal('');
  protected readonly form = new FormGroup({
    type: new FormControl<MovementType>('Inbound', { nonNullable: true }),
    quantity: new FormControl('', {
      nonNullable: true,
      validators: (control: AbstractControl<string>) =>
        this.isAdjustment() ? difference(control) : positiveInteger(control),
    }),
    reason: new FormControl('', {
      nonNullable: true,
      validators: (control: AbstractControl<string>) =>
        text({ max: 500, required: this.isAdjustment() ? 'Diga o motivo do ajuste.' : '' })(
          control,
        ),
    }),
    sourceDocument: new FormControl('', { nonNullable: true, validators: text({ max: 50 }) }),
  });

  private readonly directive = viewChild.required(FormGroupDirective);
  private readonly value = toSignal(
    this.form.valueChanges.pipe(map(() => this.form.getRawValue())),
    { initialValue: this.form.getRawValue() },
  );

  /** How the balance stays, so a wrong sign is seen before it is sent. */
  protected readonly preview = computed(() => {
    const balance = this.balance();
    const { type, quantity } = this.value();
    const number = readInteger(quantity);
    if (!balance || !number || (type !== 'Adjustment' && number < 0)) {
      return null;
    }
    const change = type === 'Outbound' ? -number : number;
    return { onHand: balance.onHand + change, available: balance.available + change };
  });

  constructor() {
    this.form.controls.type.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      this.form.controls.quantity.updateValueAndValidity();
      this.form.controls.reason.updateValueAndValidity();
    });
  }

  protected isAdjustment(): boolean {
    // The rules run once while the form is being created.
    return (this.form as typeof this.form | undefined)?.controls.type.value === 'Adjustment';
  }

  protected async register(): Promise<void> {
    if (this.form.invalid || this.isSending()) {
      return;
    }

    this.isSending.set(true);
    this.error.set('');
    this.done.set('');
    const { type, quantity, reason, sourceDocument } = this.form.getRawValue();
    try {
      await firstValueFrom(
        this.http.post(`${productUrl(this.productId())}/stock/movements`, {
          type,
          quantity: readInteger(quantity),
          reason: reason.trim() || null,
          sourceDocument: sourceDocument.trim() || null,
        }),
      );
      // The next one is usually of the same type.
      this.directive().resetForm({ type });
      this.done.set(DONE[type]);
      this.registered.emit();
    } catch (error) {
      // Sending again could register it twice.
      this.error.set(
        wasRefused(error)
          ? messageOf(error)
          : 'Não deu para confirmar, e a movimentação pode ter sido registrada. Confira o histórico antes de enviar de novo.',
      );
      this.outdated.emit();
    } finally {
      this.isSending.set(false);
    }
  }
}

function difference({ value }: AbstractControl<string>) {
  return readInteger(value) ? null : refuse('Informe a diferença, como -3 ou 5.');
}
