import { HttpClient, httpResource } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormArray,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
} from '@angular/forms';
import {
  MatAutocomplete,
  MatAutocompleteSelectedEvent,
  MatAutocompleteTrigger,
  MatOption,
} from '@angular/material/autocomplete';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField, MatHint, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { Router, RouterLink } from '@angular/router';
import { debounceTime, filter, firstValueFrom, map } from 'rxjs';
import { messageOf, wasRefused } from '../../api-error';
import { Order, Paged, Product } from '../../shared/api';
import { Confirm } from '../../shared/confirm';
import { FocusInvalid } from '../../shared/focus-invalid';
import { positiveInteger, readInteger, refuse, text } from '../../shared/form-rules';
import { LoadState } from '../../shared/load-state';

/** The most that the Api accepts. */
const MAX_ITEMS = 100;

type Line = FormGroup<{ product: FormControl<Product>; quantity: FormControl<string> }>;

@Component({
  selector: 'app-order-form',
  imports: [
    FocusInvalid,
    LoadState,
    MatAutocomplete,
    MatAutocompleteTrigger,
    MatButton,
    MatError,
    MatFormField,
    MatHint,
    MatInput,
    MatLabel,
    MatOption,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './order-form.html',
  styleUrl: './order-form.scss',
})
export class OrderForm {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly confirm = inject(Confirm);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);

  protected readonly isSending = signal(false);
  protected readonly error = signal('');
  /** One of the attempts may have been saved, so another could sell twice. It stays until the person leaves. */
  protected readonly isUncertain = signal(false);

  protected readonly items = new FormArray<Line>([]);
  protected readonly form = new FormGroup({
    customerName: new FormControl('', {
      nonNullable: true,
      validators: text({ required: 'Informe o cliente.', max: 200 }),
    }),
    items: this.items,
    // Only for the search. The product itself is there for a moment, between the choice and the new line.
    search: new FormControl<string | Product>('', {
      nonNullable: true,
      validators: (control: AbstractControl<string | Product>) => this.checkSearch(control),
    }),
  });

  private readonly searchInput = viewChild<ElementRef<HTMLInputElement>>('searchInput');
  private readonly lines = viewChild<ElementRef<HTMLElement>>('lines');

  private readonly typing = this.form.controls.search.valueChanges.pipe(
    filter((value) => typeof value === 'string'),
    map((value) => value.trim()),
  );
  private readonly typed = toSignal(this.typing, { initialValue: '' });
  private readonly term = toSignal(this.typing.pipe(debounceTime(300)), { initialValue: '' });
  protected readonly products = httpResource<Paged<Product>>(() => ({
    url: '/api/products',
    params: { page: 1, ...(this.term() && { search: this.term() }) },
  }));
  /** Only for what is written now: a quick Enter would choose a product of the search before. */
  protected readonly found = computed(() =>
    this.typed() === this.term() && this.products.hasValue() ? this.products.value() : undefined,
  );
  /** Why the product may not be among the options. */
  protected readonly searchNote = computed(() => {
    const found = this.found();
    if (!found) {
      return '';
    }
    if (!found.totalCount) {
      return this.term()
        ? `Nenhum produto encontrado para “${this.term()}”.`
        : 'Ainda não há produtos cadastrados.';
    }
    return found.totalCount > found.items.length
      ? `A lista mostra ${found.items.length} de ${found.totalCount} produtos. Escreva mais para achar os outros.`
      : '';
  });

  protected isFull(): boolean {
    return this.items.length >= MAX_ITEMS;
  }

  protected has(product: Product): boolean {
    return this.items.controls.some((line) => line.controls.product.value.id === product.id);
  }

  protected nameOf(value: string | Product): string {
    return typeof value === 'string' ? value : value.name;
  }

  protected add({ option }: MatAutocompleteSelectedEvent): void {
    this.items.push(
      new FormGroup({
        product: new FormControl(option.value as Product, { nonNullable: true }),
        quantity: new FormControl('1', { nonNullable: true, validators: positiveInteger }),
      }),
    );
    this.form.controls.search.reset('');
    this.afterRender(() => {
      const quantity =
        this.lines()?.nativeElement.querySelector<HTMLInputElement>('li:last-child input');
      quantity?.focus();
      quantity?.select();
    });
  }

  protected remove(index: number): void {
    this.items.removeAt(index);
    this.form.controls.search.updateValueAndValidity();
    // The button that was used is gone.
    this.afterRender(() => this.searchInput()?.nativeElement.focus());
  }

  protected async create(): Promise<void> {
    if (this.form.invalid || this.isSending() || !(await this.canRisk())) {
      return;
    }

    this.isSending.set(true);
    this.error.set('');
    try {
      const order = await firstValueFrom(
        this.http.post<Order>('/api/sales-orders', {
          customerName: this.form.controls.customerName.value.trim(),
          items: this.items.getRawValue().map(({ product, quantity }) => ({
            productId: product.id,
            quantity: readInteger(quantity),
          })),
        }),
      );
      // Who left in the meantime stays where they are.
      if (!this.destroyRef.destroyed) {
        await this.router.navigate(['/pedidos', order.id], { replaceUrl: true });
      }
    } catch (error) {
      if (wasRefused(error)) {
        this.error.set(
          messageOf(error, {
            'product.not_found':
              'Um dos produtos não existe mais. Tire-o do pedido e tente de novo.',
          }),
        );
      } else {
        this.isUncertain.set(true);
      }
    } finally {
      this.isSending.set(false);
    }
  }

  private async canRisk(): Promise<boolean> {
    return (
      !this.isUncertain() ||
      (await this.confirm.ask({
        title: 'Criar outro pedido?',
        text: 'O pedido que você já enviou pode ter sido criado. Se ele estiver na lista, este seria uma segunda venda.',
        action: 'Criar mesmo assim',
      }))
    );
  }

  private checkSearch({ value }: AbstractControl<string | Product>) {
    if (typeof value === 'string' && value.trim()) {
      return refuse('Escolha um produto da lista ou apague o texto.');
    }
    return this.items.length ? null : refuse('Escolha um produto.');
  }

  private afterRender(work: () => void): void {
    afterNextRender({ write: work }, { injector: this.injector });
  }
}
