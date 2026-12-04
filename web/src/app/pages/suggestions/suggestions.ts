import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import {
  Component,
  ElementRef,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { MatButton } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { messageOf, wasRefused } from '../../api-error';
import { Paged, Suggestion, SuggestionStatus } from '../../shared/api';
import { Confirm, Question } from '../../shared/confirm';
import { lastValue } from '../../shared/last-value';
import { LoadState } from '../../shared/load-state';
import { pageNumber } from '../../shared/page-number';
import { Pager } from '../../shared/pager';
import { FilterOption, StatusFilter, optionOf } from '../../shared/status-filter';
import { Status, StatusTag } from '../../shared/status-tag';

type Decision = 'approve' | 'reject';

const STATUS: Record<SuggestionStatus, Status> = {
  Open: { text: 'Em aberto', icon: 'waiting', tone: 'warn' },
  Approved: { text: 'Aprovada', icon: 'ok', tone: 'good' },
  Rejected: { text: 'Rejeitada', icon: 'cancelled', tone: 'quiet' },
};

const FILTERS: readonly FilterOption<SuggestionStatus>[] = [
  { param: null, text: 'Em aberto', status: 'Open' },
  { param: 'aprovadas', text: 'Aprovadas', status: 'Approved' },
  { param: 'rejeitadas', text: 'Rejeitadas', status: 'Rejected' },
  { param: 'todas', text: 'Todas' },
];

const ALREADY_DECIDED = 'Esta sugestão já tinha sido decidida, e a primeira decisão vale.';
const MESSAGES = {
  'purchase_suggestion.already_decided': ALREADY_DECIDED,
  'purchase_suggestion.concurrency_conflict': ALREADY_DECIDED,
};

/** What to buy and why. The buyer decides. */
@Component({
  selector: 'app-suggestions',
  imports: [
    DatePipe,
    DecimalPipe,
    LoadState,
    MatButton,
    Pager,
    RouterLink,
    StatusFilter,
    StatusTag,
  ],
  templateUrl: './suggestions.html',
  styleUrl: './suggestions.scss',
})
export class SuggestionsPage {
  private readonly http = inject(HttpClient);
  private readonly confirm = inject(Confirm);

  /** Query parameters. */
  readonly situacao = input<string>();
  readonly pagina = input(1, { transform: pageNumber });

  protected readonly status = STATUS;
  protected readonly filters = FILTERS;
  protected readonly filter = computed(() => optionOf(FILTERS, this.situacao()));
  /** Asks for the list again, even while it is loading: that one may be from before the decision. */
  private readonly attempts = signal(0);
  protected readonly suggestions = httpResource<Paged<Suggestion>>(() => {
    this.attempts();
    const { status } = this.filter();
    return {
      url: '/api/purchase-suggestions',
      params: { page: this.pagina(), ...(status && { status }) },
    };
  });
  protected readonly result = lastValue(this.suggestions);

  protected readonly isSending = signal(false);
  protected readonly error = linkedSignal({ source: this.filter, computation: () => '' });
  /** The last one decided here. */
  protected readonly decided = linkedSignal<unknown, Suggestion | null>({
    source: this.filter,
    computation: () => null,
  });

  private readonly outcome = viewChild.required<ElementRef<HTMLElement>>('outcome');

  protected async decide(suggestion: Suggestion, decision: Decision): Promise<void> {
    if (this.isSending() || !(await this.confirm.ask(questionOf(suggestion, decision)))) {
      return;
    }

    this.isSending.set(true);
    this.error.set('');
    this.decided.set(null);
    try {
      this.decided.set(
        await firstValueFrom(
          this.http.post<Suggestion>(
            `/api/purchase-suggestions/${encodeURIComponent(suggestion.id)}/${decision}`,
            null,
          ),
        ),
      );
    } catch (error) {
      // Repeating the same decision is safe: the Api records it only once.
      this.error.set(
        wasRefused(error)
          ? messageOf(error, MESSAGES)
          : 'Não deu para confirmar. Se a sugestão continuar em aberto, decida de novo.',
      );
    } finally {
      this.isSending.set(false);
    }
    // The suggestion leaves the list, with the button that was used.
    this.outcome().nativeElement.focus();
    this.attempts.update((attempts) => attempts + 1);
  }
}

function questionOf({ productName, quantity }: Suggestion, decision: Decision): Question {
  const units = `${quantity.toLocaleString('pt-BR')} ${quantity === 1 ? 'unidade' : 'unidades'}`;
  return decision === 'approve'
    ? {
        title: 'Aprovar a compra?',
        text: `${units} de ${productName}. A decisão é final. O estoque só muda quando a entrada da mercadoria for registrada.`,
        action: 'Aprovar',
      }
    : {
        title: 'Rejeitar a compra?',
        text: `${units} de ${productName}. A decisão é final.`,
        action: 'Rejeitar',
      };
}
