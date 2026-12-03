import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { testApp } from '../../../testing/app';
import { save } from '../../../testing/auth';
import { Order, OrderStatus, OrderSummary, Paged, Product } from '../../shared/api';

const summary: OrderSummary = {
  id: 'o1',
  documentNumber: 'SO-000007',
  customerName: 'Loja Centro',
  status: 'Reserved',
  itemCount: 2,
  createdAt: '2026-12-03T10:30:00',
};

const order: Order = {
  id: 'o1',
  documentNumber: 'SO-000007',
  customerName: 'Loja Centro',
  status: 'Reserved',
  items: [
    { productId: 'p1', sku: 'PAR-M8', productName: 'Parafuso', quantity: 1500 },
    { productId: 'p2', sku: 'POR-M8', productName: 'Porca', quantity: 2 },
  ],
  createdAt: '2026-12-03T10:30:00',
  createdBy: 'operador',
  statusChangedAt: '2026-12-03T10:30:02',
  statusChangedBy: 'system',
};

const bolt: Product = {
  id: 'p1',
  sku: 'PAR-M8',
  name: 'Parafuso',
  unitCost: 1,
  leadTimeDays: 7,
  serviceLevel: 95,
  packMultiple: 1,
  manualDailyDemand: null,
};
const nut: Product = { ...bolt, id: 'p2', sku: 'POR-M8', name: 'Porca' };

function pageOf<T>(items: T[], page = 1, totalCount = items.length): Paged<T> {
  return { items, page, pageSize: 20, totalCount };
}

describe('orders', () => {
  const app = testApp();
  const { answer, api, click, dialog, fail, follow, has, open, openAs, root, rows, show } = app;
  const { text, title, type, url } = app;

  afterEach(() => vi.useRealTimers());

  describe('list', () => {
    const LIST = '/api/sales-orders?page=1';

    it('shows each status with its own text and icon', async () => {
      const statuses: OrderStatus[] = [
        'Created',
        'AwaitingStock',
        'Reserved',
        'Shipped',
        'Cancelled',
      ];
      await openAs('Buyer', '/pedidos');
      await answer(LIST, pageOf(statuses.map((status) => ({ ...summary, id: status, status }))));

      expect(rows()[2]).toEqual(['SO-000007', 'Loja Centro', 'Reservado', '2', '03/12/2026 10:30']);
      expect(rows().map((row) => row[2])).toEqual([
        'Criado',
        'Aguardando estoque',
        'Reservado',
        'Expedido',
        'Cancelado',
      ]);
      const icons = [...root().querySelectorAll('tbody path')].map((path) => path.outerHTML);
      expect(new Set(icons).size).toBe(5);
    });

    it('filters by the address and goes back to the first page', async () => {
      await openAs('Operator', '/pedidos?pagina=2');
      await answer('/api/sales-orders?page=2', pageOf([summary], 2, 21));

      follow('Aguardando estoque');
      await answer('/api/sales-orders?page=1&status=AwaitingStock', pageOf([]));

      expect(url()).toBe('/pedidos?situacao=aguardando');
      expect(root().querySelector('[aria-current=true]')?.textContent).toContain(
        'Aguardando estoque',
      );
      expect(text()).toContain('Nenhum pedido nesta situação.');
    });

    it('keeps the filter in the next page', async () => {
      await openAs('Operator', '/pedidos?situacao=expedidos');
      await answer('/api/sales-orders?page=1&status=Shipped', pageOf([summary], 1, 21));
      follow('Próxima');
      await answer('/api/sales-orders?page=2&status=Shipped', pageOf([summary], 2, 21));

      expect(url()).toBe('/pedidos?situacao=expedidos&pagina=2');
    });

    it('shows everything when the filter of the address does not exist', async () => {
      await openAs('Operator', '/pedidos?situacao=xyz');
      await answer(LIST, pageOf([summary]));

      expect(rows()).toHaveLength(1);
    });

    it.each([
      ['Operator', true],
      ['Buyer', false],
      ['Manager', true],
    ] as const)('offers a new order to the %s: %s', async (role, offers) => {
      await openAs(role, '/pedidos');
      await answer(LIST, pageOf([]));

      expect(has('a', 'Novo pedido')).toBe(offers);
      expect(text()).toContain('Ainda não há pedidos.');
    });
  });

  describe('new order', () => {
    const PRODUCTS = '/api/products?page=1';

    async function openForm(): Promise<void> {
      await openAs('Operator', '/pedidos/novo');
      await answer(PRODUCTS, pageOf([bolt, nut]));
    }

    function options(): HTMLElement[] {
      return [...document.querySelectorAll<HTMLElement>('mat-option')];
    }

    async function choose(name: string): Promise<void> {
      const search = root().querySelector<HTMLInputElement>('[formControlName=search]')!;
      search.dispatchEvent(new Event('focusin'));
      await show();
      options()
        .find((option) => option.textContent?.includes(name))!
        .click();
      await show();
    }

    function quantities(): HTMLInputElement[] {
      return [...root().querySelectorAll<HTMLInputElement>('.quantity input')];
    }

    function write(input: HTMLInputElement, value: string): void {
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }

    it('creates the order and opens it', async () => {
      await openForm();
      type('customerName', ' Loja Centro ');
      await choose('Parafuso');
      expect(document.activeElement).toBe(quantities()[0]);
      write(quantities()[0], '3');
      await choose('Porca');
      click('Criar pedido');

      const sent = await answer('/api/sales-orders', { ...order, status: 'Created' }, 'POST');

      expect(sent).toEqual({
        customerName: 'Loja Centro',
        items: [
          { productId: 'p1', quantity: 3 },
          { productId: 'p2', quantity: 1 },
        ],
      });
      expect(url()).toBe('/pedidos/o1');
    });

    it('does not offer a product twice, and offers it again when it is taken out', async () => {
      await openForm();
      await choose('Parafuso');
      root().querySelector('[formControlName=search]')!.dispatchEvent(new Event('focusin'));
      await show();
      expect(options()[0].getAttribute('aria-disabled')).toBe('true');
      expect(options()[0].textContent).toContain('já está no pedido');

      root().querySelector<HTMLButtonElement>('[aria-label="Tirar Parafuso"]')!.click();
      await show();
      expect(quantities()).toHaveLength(0);
      expect(options()[0].getAttribute('aria-disabled')).toBe('false');
    });

    it('searches in the Api after the person stops typing', async () => {
      await openForm();
      type('search', 'po');
      type('search', 'porca');
      await vi.waitFor(async () => {
        await show();
        api()
          .expectOne('/api/products?page=1&search=porca')
          .flush(pageOf([nut], 1, 45));
      });
      await show();

      expect(text()).toContain('A lista mostra 1 de 45 produtos.');
    });

    it('never chooses a product of the search before with a quick Enter', async () => {
      await openForm();
      const search = root().querySelector<HTMLInputElement>('[formControlName=search]')!;
      const enter = async () => {
        search.dispatchEvent(
          new KeyboardEvent('keydown', { key: 'Enter', keyCode: 13, cancelable: true }),
        );
        await show();
      };
      search.dispatchEvent(new Event('focusin'));
      await show();
      type('search', 'porca');
      await show();
      await enter();
      expect(quantities()).toHaveLength(0);

      await vi.waitFor(async () => {
        await show();
        const call = api().expectOne('/api/products?page=1&search=porca');
        await enter();
        expect(quantities()).toHaveLength(0);
        call.flush(pageOf([nut]));
      });
      // The list of options marks its first one a moment after it changes.
      await vi.waitFor(() =>
        expect(document.querySelector('.mat-mdc-option-active')).not.toBeNull(),
      );
      await enter();
      expect(quantities()).toHaveLength(1);
      expect(root().querySelector('.product')?.textContent).toContain('Porca');
    });

    it('asks for what is missing and sends nothing', async () => {
      await openForm();
      click('Criar pedido');
      await show();

      expect(text()).toContain('Informe o cliente.');
      expect(text()).toContain('Escolha um produto.');
      api().expectNone('/api/sales-orders');
    });

    it('does not forget a product that was typed and not chosen', async () => {
      await openForm();
      type('customerName', 'Loja');
      await choose('Parafuso');
      type('search', 'porca');
      click('Criar pedido');
      await show();

      expect(text()).toContain('Escolha um produto da lista ou apague o texto.');
      api().expectNone('/api/sales-orders');
    });

    it.each(['', '0', '1,5', '1.000'])('refuses the quantity "%s"', async (quantity) => {
      await openForm();
      type('customerName', 'Loja');
      await choose('Parafuso');
      write(quantities()[0], quantity);
      click('Criar pedido');
      await show();

      expect(text()).toContain('Informe um número inteiro a partir de 1');
      api().expectNone('/api/sales-orders');
    });

    it.each([0, 500, 504])('warns that it may exist after the failure %s', async (status) => {
      await openForm();
      type('customerName', 'Loja');
      await choose('Parafuso');
      click('Criar pedido');
      await fail('/api/sales-orders', status, undefined, 'POST');

      expect(text()).toContain('o pedido pode ter sido criado.');
      expect(root().querySelector('.error a')?.getAttribute('target')).toBe('_blank');
      expect(url()).toBe('/pedidos/novo');
    });

    it('asks before another attempt while one of them is in doubt', async () => {
      await openForm();
      type('customerName', 'Loja');
      await choose('Parafuso');
      click('Criar pedido');
      await fail('/api/sales-orders', 504, undefined, 'POST');

      click('Criar pedido');
      await dialog('Voltar');
      api().expectNone('/api/sales-orders');

      click('Criar pedido');
      await dialog('Criar mesmo assim');
      await fail('/api/sales-orders', 404, 'product.not_found', 'POST');
      expect(text()).toContain('Um dos produtos não existe mais.');
      expect(text()).toContain('o pedido pode ter sido criado.');

      click('Criar pedido');
      await dialog('Voltar');
      api().expectNone('/api/sales-orders');
    });

    it('does not offer to cancel an order on its way, nor opens it for who left', async () => {
      await openForm();
      type('customerName', 'Loja');
      await choose('Parafuso');
      click('Criar pedido');
      await show();
      const sent = api().expectOne('/api/sales-orders');
      expect(has('a', 'Cancelar')).toBe(false);

      await TestBed.inject(Router).navigateByUrl('/');
      sent.flush({ ...order, status: 'Created' });
      await show();
      expect(url()).toBe('/');
    });

    it('says why the Api refused', async () => {
      await openForm();
      type('customerName', 'Loja');
      await choose('Parafuso');
      click('Criar pedido');
      await fail('/api/sales-orders', 404, 'product.not_found', 'POST');

      expect(text()).toContain('Um dos produtos não existe mais.');
      expect(text()).not.toContain('pode ter sido criado');
    });

    it('is closed to the buyer', async () => {
      save('pessoa', 'Buyer');
      await open('/pedidos/novo');

      expect(title()).toBe('Sem acesso');
    });
  });

  describe('order', () => {
    const ORDER = '/api/sales-orders/o1';

    it('shows what was sold, who and when', async () => {
      await openAs('Buyer', '/pedidos/o1');
      await answer(ORDER, order);

      expect(title()).toBe('Pedido SO-000007');
      expect(rows()).toEqual([
        ['PAR-M8', 'Parafuso', '1.500'],
        ['POR-M8', 'Porca', '2'],
      ]);
      expect(text()).toContain('03/12/2026 10:30, por operador');
      expect(text()).toContain('03/12/2026 10:30, pelo sistema');
    });

    it.each([
      ['Operator', 'Created', ['Cancelar pedido']],
      ['Operator', 'AwaitingStock', ['Tentar reservar agora', 'Cancelar pedido']],
      ['Manager', 'Reserved', ['Expedir', 'Cancelar pedido']],
      ['Manager', 'Shipped', []],
      ['Operator', 'Cancelled', []],
      ['Buyer', 'Reserved', []],
    ] as const)('lets the %s do with an order %s: %j', async (role, status, actions) => {
      await openAs(role, '/pedidos/o1');
      await answer(ORDER, { ...order, status });

      const buttons = [...root().querySelectorAll('.actions button')];
      expect(buttons.map((button) => button.textContent?.trim())).toEqual(actions);
    });

    it('follows the reservation by itself, even if a call fails', async () => {
      await openAs('Operator', '/pedidos/o1');
      vi.useFakeTimers();
      await answer(ORDER, { ...order, status: 'Created' });
      expect(text()).toContain('Reservando o estoque.');

      vi.advanceTimersByTime(2000);
      await fail(ORDER, 0);
      expect(title()).toBe('Pedido SO-000007');
      expect(root().querySelector('[role=alert]')?.textContent).toBe('');

      vi.advanceTimersByTime(2000);
      await answer(ORDER, { ...order, status: 'Created' });
      vi.advanceTimersByTime(2000);
      await answer(ORDER, order);
      expect(text()).toContain('O estoque está separado para este pedido.');

      vi.advanceTimersByTime(60_000);
      await show();
      api().expectNone(ORDER);
    });

    it('stops following after a minute, and goes on when asked', async () => {
      await openAs('Operator', '/pedidos/o1');
      vi.useFakeTimers();
      await answer(ORDER, { ...order, status: 'Created' });
      for (let look = 0; look < 30; look++) {
        vi.advanceTimersByTime(2000);
        await answer(ORDER, { ...order, status: 'Created' });
      }

      vi.advanceTimersByTime(60_000);
      await show();
      api().expectNone(ORDER);
      expect(text()).toContain('A reserva está demorando mais que o normal.');
      expect(has('button', 'Tentar reservar agora')).toBe(true);

      click('Atualizar');
      await answer(ORDER, { ...order, status: 'Created' });
      vi.advanceTimersByTime(2000);
      await answer(ORDER, order);
      expect(has('button', 'Expedir')).toBe(true);
    });

    it('stops following when the person leaves', async () => {
      await openAs('Operator', '/pedidos/o1');
      vi.useFakeTimers();
      await answer(ORDER, { ...order, status: 'Created' });
      follow('Pedidos de venda');
      await answer('/api/sales-orders?page=1', pageOf([summary]));

      vi.advanceTimersByTime(10_000);
      await show();
      api().expectNone(ORDER);
    });

    it('does not go back to an older status when a late look arrives', async () => {
      await openAs('Operator', '/pedidos/o1');
      vi.useFakeTimers();
      await answer(ORDER, { ...order, status: 'Created' });
      vi.advanceTimersByTime(2000);
      await show();
      const late = api().expectOne(ORDER);

      click('Cancelar pedido');
      await dialog('Cancelar pedido');
      await answer(`${ORDER}/cancel`, { ...order, status: 'Cancelled' }, 'POST');
      late.flush({ ...order, status: 'Created' });
      await show();

      expect(text()).toContain('Cancelado');
      expect(text()).not.toContain('Reservando');
    });

    it('never shows the answer of an order in the page of another', async () => {
      await openAs('Operator', '/pedidos/o2');
      await answer('/api/sales-orders/o2', { ...order, id: 'o2', documentNumber: 'SO-000008' });
      click('Expedir');
      await dialog('Expedir');
      const sent = api().expectOne('/api/sales-orders/o2/ship');
      await TestBed.inject(Router).navigateByUrl('/pedidos/o1');
      await answer(ORDER, order);
      sent.flush({ ...order, id: 'o2', documentNumber: 'SO-000008', status: 'Shipped' });
      await show();

      expect(title()).toBe('Pedido SO-000007');
      expect(text()).not.toContain('Expedido');
      expect(has('button', 'Expedir')).toBe(true);
    });

    it('shows the newest of two readings, whatever arrives first', async () => {
      await openAs('Operator', '/pedidos/o1');
      await answer(ORDER, order);
      click('Atualizar');
      await show();
      const old = api().expectOne(ORDER);
      click('Expedir');
      await dialog('Expedir');
      await fail(`${ORDER}/ship`, 504, undefined, 'POST');
      const newest = api().expectOne(ORDER);
      old.flush(order);
      await show();
      newest.flush({ ...order, status: 'Shipped' });
      await show();

      expect(text()).toContain('O estoque saiu');
    });

    it.each([
      ['Reserved', true],
      ['AwaitingStock', false],
    ] as const)('says that cancelling %s gives stock back: %s', async (status, givesBack) => {
      await openAs('Operator', '/pedidos/o1');
      await answer(ORDER, { ...order, status });
      click('Cancelar pedido');

      expect((await dialog('Voltar')).includes('volta para o saldo disponível')).toBe(givesBack);
    });

    it('says that it was refreshed, even if nothing changed', async () => {
      await openAs('Buyer', '/pedidos/o1');
      await answer(ORDER, order);
      click('Atualizar');
      await answer(ORDER, order);

      expect(text()).toContain('Atualizado às');
    });

    it('ships only after the confirmation', async () => {
      await openAs('Operator', '/pedidos/o1');
      await answer(ORDER, order);

      click('Expedir');
      await dialog('Voltar');
      api().expectNone(`${ORDER}/ship`);

      click('Expedir');
      await dialog('Expedir');
      await answer(
        `${ORDER}/ship`,
        { ...order, status: 'Shipped', statusChangedBy: 'operador' },
        'POST',
      );
      expect(text()).toContain('O estoque saiu');
      expect(document.activeElement?.className).toContain('status-now');
      expect(has('button', 'Expedir')).toBe(false);
    });

    it('says when there is still not enough stock', async () => {
      await openAs('Operator', '/pedidos/o1');
      await answer(ORDER, { ...order, status: 'AwaitingStock' });
      click('Tentar reservar agora');
      await answer(`${ORDER}/reserve`, { ...order, status: 'AwaitingStock' }, 'POST');

      expect(text()).toContain('O saldo ainda não é suficiente.');
    });

    it.each([
      [422, 'sales_order.invalid_status', 'isso não é mais possível'],
      [409, 'stock.concurrency_conflict', 'mudou ao mesmo tempo'],
      [409, 'sales_order.concurrency_conflict', 'mudou ao mesmo tempo'],
      [0, undefined, 'Não deu para confirmar'],
      [500, 'any', 'Não deu para confirmar'],
    ])('reads the order again after the failure %s %s', async (status, code, message) => {
      await openAs('Operator', '/pedidos/o1');
      await answer(ORDER, order);
      click('Expedir');
      await dialog('Expedir');
      await fail(`${ORDER}/ship`, status, code, 'POST');
      await answer(ORDER, { ...order, status: 'Cancelled' });

      expect(root().querySelector('[role=alert]')?.textContent).toContain(message);
      expect(text()).toContain('Nada está reservado para este pedido.');
    });

    it('keeps the order on the screen when the refresh fails', async () => {
      await openAs('Buyer', '/pedidos/o1');
      await answer(ORDER, order);
      click('Atualizar');
      await fail(ORDER, 0);

      expect(title()).toBe('Pedido SO-000007');
      expect(root().querySelector('[role=alert]')?.textContent).toContain('não está respondendo');
    });

    it('says when it does not exist', async () => {
      await openAs('Buyer', '/pedidos/o1');
      await fail(ORDER, 404, 'sales_order.not_found');

      expect(text()).toContain('Este pedido não existe.');
      expect(has('button', 'Tentar de novo')).toBe(false);
    });
  });
});
