import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButton } from '@angular/material/button';
import { MatProgressBar } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { messageOf, wasRefused } from '../../api-error';
import { ACTIONS } from '../../areas';
import { Session } from '../../auth/session';
import { Order, orderUrl } from '../../shared/api';
import { Confirm, Question } from '../../shared/confirm';
import { LoadState } from '../../shared/load-state';
import { StatusTag } from '../../shared/status-tag';
import { ORDER_STATUS } from './order-status';

type Action = 'ship' | 'cancel' | 'reserve';

/** The Worker usually reserves in 2 seconds. After a minute, something is wrong with it. */
const FOLLOW_EVERY_MS = 2_000;
const FOLLOW_TIMES = 30;

const CHANGED_MEANWHILE =
  'O pedido ou o estoque mudou ao mesmo tempo. Confira a situação e tente de novo.';
const MESSAGES = {
  'stock.concurrency_conflict': CHANGED_MEANWHILE,
  'sales_order.concurrency_conflict': CHANGED_MEANWHILE,
  'sales_order.invalid_status': 'O pedido mudou de situação, e isso não é mais possível.',
};

/** An order, what is in it and what can still be done with it. */
@Component({
  selector: 'app-order-page',
  imports: [DatePipe, DecimalPipe, LoadState, MatButton, MatProgressBar, RouterLink, StatusTag],
  templateUrl: './order-page.html',
  styleUrl: './order-page.scss',
})
export class OrderPage {
  private readonly http = inject(HttpClient);
  private readonly confirm = inject(Confirm);
  private readonly destroyRef = inject(DestroyRef);

  readonly id = input.required<string>();

  protected readonly canManage = inject(Session).can(ACTIONS.manageOrders);
  protected readonly status = ORDER_STATUS;
  protected readonly order = httpResource<Order>(() => orderUrl(this.id()));
  protected readonly isSending = signal(false);
  protected readonly error = linkedSignal({ source: this.id, computation: () => '' });
  protected readonly done = linkedSignal({ source: this.id, computation: () => '' });

  private readonly now = viewChild<ElementRef<HTMLElement>>('now');
  private readonly current = computed(() =>
    this.order.hasValue() ? this.order.value() : undefined,
  );
  /** Each reading has a number, so an older one never takes the place of a newer one. */
  private lastReading = 0;
  private shownReading = 0;
  private readonly looks = linkedSignal({ source: this.id, computation: () => 0 });
  /** While the Worker is about to reserve, the page looks for the change by itself. */
  protected readonly isFollowing = computed(
    () => this.current()?.status === 'Created' && this.looks() < FOLLOW_TIMES,
  );

  constructor() {
    effect((onCleanup) => {
      this.looks();
      if (this.isFollowing() && !this.isSending()) {
        const timer = setTimeout(() => void this.look(), FOLLOW_EVERY_MS);
        onCleanup(() => clearTimeout(timer));
      }
    });
  }

  protected async refresh(): Promise<void> {
    this.error.set('');
    this.done.set('');
    const failure = await this.update();
    if (failure) {
      this.error.set(messageOf(failure));
    } else {
      this.done.set(`Atualizado às ${new Date().toLocaleTimeString('pt-BR')}.`);
    }
    // Follows again: the Worker may be back.
    this.looks.set(0);
  }

  protected ship({ documentNumber }: Order): Promise<void> {
    return this.askAndSend('ship', {
      title: `Expedir o pedido ${documentNumber}?`,
      text: 'O estoque sai do saldo físico. Depois disso, o pedido não pode mais ser cancelado.',
      action: 'Expedir',
    });
  }

  protected cancel({ documentNumber, status }: Order): Promise<void> {
    return this.askAndSend('cancel', {
      title: `Cancelar o pedido ${documentNumber}?`,
      text:
        (status === 'Reserved' ? 'O que está reservado volta para o saldo disponível. ' : '') +
        'Um pedido cancelado não pode ser reaberto.',
      action: 'Cancelar pedido',
    });
  }

  protected async send(action: Action): Promise<void> {
    if (this.isSending()) {
      return;
    }

    const id = this.id();
    this.isSending.set(true);
    this.error.set('');
    this.done.set('');
    try {
      const order = await firstValueFrom(this.http.post<Order>(`${orderUrl(id)}/${action}`, null));
      // The same page shows another order when the address changes.
      if (this.id() !== id) {
        return;
      }
      this.shownReading = ++this.lastReading;
      this.order.set(order);
      if (order.status === 'AwaitingStock') {
        this.done.set('O saldo ainda não é suficiente.');
      }
    } catch (error) {
      if (this.id() !== id) {
        return;
      }
      // Repeating any of them is safe: the Api does it only once.
      this.error.set(
        wasRefused(error)
          ? messageOf(error, MESSAGES)
          : 'Não deu para confirmar. Se a situação do pedido não mudou, tente de novo.',
      );
      await this.update();
    } finally {
      this.isSending.set(false);
    }
    // The button that was used may go away.
    this.now()?.nativeElement.focus();
  }

  private async askAndSend(action: Action, question: Question): Promise<void> {
    if (!this.isSending() && (await this.confirm.ask(question))) {
      await this.send(action);
    }
  }

  private async look(): Promise<void> {
    // A look that fails says nothing: there is another one after it.
    await this.update();
    this.looks.update((looks) => looks + 1);
  }

  /** Reads the order again, and keeps the one on the screen if it fails. Returns the failure. */
  private async update(): Promise<unknown> {
    const id = this.id();
    const reading = ++this.lastReading;
    try {
      const now = await firstValueFrom(
        this.http.get<Order>(orderUrl(id)).pipe(takeUntilDestroyed(this.destroyRef)),
      );
      if (this.id() === id && reading > this.shownReading) {
        this.shownReading = reading;
        this.order.set(now);
      }
      return null;
    } catch (error) {
      return error;
    }
  }
}
