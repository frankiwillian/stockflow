import { DecimalPipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, signal, untracked } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField, MatHint, MatLabel, MatPrefix } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { codeOf, messageOf, wasRefused } from '../../api-error';
import { Product, ProductData, productUrl } from '../../shared/api';
import {
  decimal,
  positiveInteger,
  readDecimal,
  readInteger,
  refuse,
  sku,
  text,
  writeDecimal,
} from '../../shared/form-rules';
import { FocusInvalid } from '../../shared/focus-invalid';
import { LoadState } from '../../shared/load-state';

/** Creates a product, or edits the one in the address. */
@Component({
  selector: 'app-product-form',
  imports: [
    DecimalPipe,
    FocusInvalid,
    LoadState,
    MatButton,
    MatError,
    MatFormField,
    MatHint,
    MatInput,
    MatLabel,
    MatPrefix,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './product-form.html',
  styles: `
    form {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(260px, 100%), 1fr));
      gap: 12px 16px;
      max-width: 720px;
      margin-top: 16px;
    }

    .whole {
      grid-column: 1 / -1;
    }
  `,
})
export class ProductForm {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  /** Only when editing. */
  readonly id = input<string>();

  protected readonly product = httpResource<Product>(() => {
    const id = this.id();
    return id && productUrl(id);
  });
  protected readonly serviceLevels = [90, 95, 97.5, 99];
  protected readonly isSending = signal(false);
  protected readonly error = signal('');
  protected readonly form = new FormGroup({
    sku: field('', sku),
    name: field('', text({ required: 'Informe o nome.', max: 200 })),
    unitCost: field('', decimal({})),
    leadTimeDays: field('', positiveInteger),
    serviceLevel: new FormControl(95, { nonNullable: true }),
    packMultiple: field('1', positiveInteger),
    manualDailyDemand: field('', decimal({ optional: true, zero: true })),
  });

  constructor() {
    effect(() => {
      if (this.product.hasValue()) {
        const product = this.product.value();
        untracked(() => this.fill(product));
      }
    });
  }

  protected async save(): Promise<void> {
    if (this.form.invalid || this.isSending()) {
      return;
    }

    this.isSending.set(true);
    this.error.set('');
    const id = this.id();
    const data = this.read();
    try {
      const saved = await firstValueFrom(
        id
          ? this.http.put<Product>(productUrl(id), data)
          : this.http.post<Product>('/api/products', {
              sku: this.form.getRawValue().sku.trim(),
              ...data,
            }),
      );
      // Who left in the meantime stays where they are.
      if (!this.destroyRef.destroyed) {
        await this.router.navigate(['/produtos', saved.id], { replaceUrl: true });
      }
    } catch (error) {
      if (codeOf(error) === 'product.duplicate_sku') {
        this.form.controls.sku.setErrors(refuse(messageOf(error)));
      } else if (id || wasRefused(error)) {
        this.error.set(messageOf(error));
      } else {
        this.error.set(
          'Não deu para confirmar, e o produto pode ter sido criado. Procure por ele na lista antes de salvar de novo.',
        );
      }
    } finally {
      this.isSending.set(false);
    }
  }

  private fill(product: Product): void {
    this.form.setValue({
      sku: product.sku,
      name: product.name,
      unitCost: writeDecimal(product.unitCost),
      leadTimeDays: String(product.leadTimeDays),
      serviceLevel: product.serviceLevel,
      packMultiple: String(product.packMultiple),
      manualDailyDemand: writeDecimal(product.manualDailyDemand),
    });
    this.form.controls.sku.disable();
  }

  private read(): ProductData {
    const value = this.form.getRawValue();
    return {
      name: value.name.trim(),
      unitCost: readDecimal(value.unitCost)!,
      leadTimeDays: readInteger(value.leadTimeDays)!,
      serviceLevel: value.serviceLevel,
      packMultiple: readInteger(value.packMultiple)!,
      manualDailyDemand: readDecimal(value.manualDailyDemand),
    };
  }
}

function field(value: string, rule: Parameters<FormControl['addValidators']>[0]) {
  return new FormControl(value, { nonNullable: true, validators: rule });
}
