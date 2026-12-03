import { testApp } from '../../../testing/app';
import { save, tokens } from '../../../testing/auth';
import { Paged, Product, StockMovement } from '../../shared/api';

const bolt: Product = {
  id: 'p1',
  sku: 'PAR-M8',
  name: 'Parafuso',
  unitCost: 1250.5,
  leadTimeDays: 7,
  serviceLevel: 97.5,
  packMultiple: 50,
  manualDailyDemand: null,
};

const inbound: StockMovement = {
  id: 'm1',
  type: 'Inbound',
  quantity: 1000,
  balanceAfter: 1200,
  occurredAt: '2026-12-01T10:30:00',
  user: 'operador',
  reason: 'Recebimento',
  sourceDocument: 'NF-1',
};

function pageOf<T>(items: T[], page = 1, totalCount = items.length): Paged<T> {
  return { items, page, pageSize: 20, totalCount };
}

describe('products', () => {
  const app = testApp();
  const {
    answer,
    click,
    fail,
    follow,
    has,
    open,
    openAs,
    root,
    rows,
    show,
    text,
    title,
    type,
    url,
  } = app;

  describe('list', () => {
    const LIST = '/api/products?page=1';

    it('shows the products as in Brazil', async () => {
      await openAs('Operator', '/produtos');
      await answer(LIST, pageOf([bolt]));

      expect(rows()).toEqual([['PAR-M8', 'Parafuso', 'R$ 1.250,50', '7 dias']]);
      expect(text()).toContain('1 produto ');
    });

    it('searches and goes back to the first page', async () => {
      await openAs('Operator', '/produtos?pagina=2');
      await answer('/api/products?page=2', pageOf([bolt], 2, 41));

      const search = root().querySelector<HTMLInputElement>('input[type=search]')!;
      search.value = ' porca & cia ';
      click('Buscar');
      await answer('/api/products?page=1&search=porca%20%26%20cia', pageOf([]));

      expect(url()).toBe('/produtos?busca=porca%20%26%20cia');
      expect(text()).toContain('Nenhum produto encontrado para “porca & cia”.');
    });

    it('keeps the search and the page of the address', async () => {
      await openAs('Operator', '/produtos?busca=par&pagina=2');
      await answer('/api/products?page=2&search=par', pageOf([bolt], 2, 41));

      expect(root().querySelector<HTMLInputElement>('input[type=search]')!.value).toBe('par');
      expect(text()).toContain('Página 2 de 3');

      follow('Próxima');
      await answer('/api/products?page=3&search=par', pageOf([bolt], 3, 41));
      expect(url()).toBe('/produtos?busca=par&pagina=3');
      expect(has('a', 'Próxima')).toBe(false);
    });

    it('offers the way back from a page that does not exist anymore', async () => {
      await openAs('Operator', '/produtos?pagina=9');
      await answer('/api/products?page=9', pageOf([], 9, 25));

      expect(text()).toContain('Não há nada nesta página.');
      follow('Anterior');
      await answer('/api/products?page=2', pageOf([bolt], 2, 25));
      expect(rows()).toHaveLength(1);
    });

    it('says nothing about the next search before the answer', async () => {
      await openAs('Buyer', '/produtos?busca=xyz');
      await answer('/api/products?page=1&search=xyz', pageOf([]));
      follow('Limpar');
      await show();

      expect(text()).not.toContain('Ainda não há produtos');
      expect(text()).not.toContain('Nenhum produto');
      await answer(LIST, pageOf([bolt]));
      expect(rows()).toHaveLength(1);
    });

    it('explains the failure and tries again', async () => {
      await openAs('Operator', '/produtos');
      await fail(LIST, 0);
      expect(root().querySelector('[role=alert]')?.textContent).toContain('não está respondendo');

      click('Tentar de novo');
      await answer(LIST, pageOf([bolt]));
      expect(rows()).toHaveLength(1);
      expect(root().querySelector('[role=alert]')).toBeNull();
    });

    it.each([
      ['Operator', false],
      ['Buyer', true],
      ['Manager', true],
    ] as const)('offers a new product to the %s: %s', async (role, offers) => {
      await openAs(role, '/produtos');
      await answer(LIST, pageOf([]));

      expect(has('a', 'Novo produto')).toBe(offers);
      expect(text()).toContain('Ainda não há produtos.');
    });
  });

  describe('form', () => {
    function fillIn(): void {
      type('sku', ' par-m8 ');
      type('name', ' Parafuso ');
      type('unitCost', '1250,50');
      type('leadTimeDays', '7');
    }

    /** Without a call to the Api, there is no token to renew. */
    async function openNew(): Promise<void> {
      save('pessoa', 'Buyer');
      await open('/produtos/novo');
    }

    async function send(): Promise<void> {
      click('Salvar');
      await show();
      app
        .api()
        .match('/api/auth/refresh')
        .forEach((call) => call.flush(tokens('1', 'pessoa', 'Buyer')));
    }

    it('creates and shows the product', async () => {
      await openNew();
      fillIn();
      type('manualDailyDemand', '12,5');
      await send();

      expect(await answer('/api/products', bolt, 'POST')).toEqual({
        sku: 'par-m8',
        name: 'Parafuso',
        unitCost: 1250.5,
        leadTimeDays: 7,
        serviceLevel: 95,
        packMultiple: 1,
        manualDailyDemand: 12.5,
      });
      expect(url()).toBe('/produtos/p1');
    });

    it('explains each wrong field and does not call the Api', async () => {
      await openNew();
      type('sku', 'A');
      type('unitCost', '1.25');
      type('leadTimeDays', '0');
      type('packMultiple', '');
      click('Salvar');
      await show();

      const errors = [...root().querySelectorAll('mat-error')].map((error) => error.textContent);
      expect(errors).toEqual([
        'De 3 a 20 letras sem acento, números e hífens simples, como PAR-M8-50.',
        'Informe o nome.',
        'Use só números, com vírgula e até 4 casas, como 1250,50.',
        'Informe um número inteiro a partir de 1, sem ponto, como 1000.',
        'Informe um número inteiro a partir de 1, sem ponto, como 1000.',
      ]);
      expect(document.activeElement?.getAttribute('formControlName')).toBe('sku');
      app.api().verify();
    });

    it('shows a repeated SKU in its field until it changes', async () => {
      await openNew();
      fillIn();
      await send();
      await fail('/api/products', 409, 'product.duplicate_sku', 'POST');

      expect(root().querySelector('mat-error')?.textContent).toBe(
        'Já existe um produto com este SKU.',
      );

      type('sku', 'par-m9');
      await send();
      await answer('/api/products', bolt, 'POST');
      expect(url()).toBe('/produtos/p1');
    });

    it('keeps what was typed when the Api fails', async () => {
      await openNew();
      fillIn();
      await send();
      await fail('/api/products', 0, undefined, 'POST');

      expect(root().querySelector('[role=alert]')?.textContent).toContain('pode ter sido criado');
      expect(root().querySelector<HTMLInputElement>('[formControlName=name]')!.value).toBe(
        ' Parafuso ',
      );
    });

    it('creates only once and does not call back who left', async () => {
      await openNew();
      fillIn();
      await send();
      click('Salvando…');
      await show();
      follow('Cancelar');
      await answer('/api/products?page=1', pageOf([]));
      await answer('/api/products', bolt, 'POST');

      expect(url()).toBe('/produtos');
    });

    it('edits everything but the SKU', async () => {
      await openAs('Buyer', '/produtos/p1/editar');
      await answer('/api/products/p1', bolt);

      const skuInput = root().querySelector<HTMLInputElement>('[formControlName=sku]')!;
      expect(skuInput.value).toBe('PAR-M8');
      expect(skuInput.disabled).toBe(true);

      type('name', 'Parafuso novo');
      click('Salvar');
      expect(await answer('/api/products/p1', bolt, 'PUT')).toEqual({
        name: 'Parafuso novo',
        unitCost: 1250.5,
        leadTimeDays: 7,
        serviceLevel: 97.5,
        packMultiple: 50,
        manualDailyDemand: null,
      });
      expect(url()).toBe('/produtos/p1');
    });

    it.each(['/produtos/novo', '/produtos/p1/editar'])(
      'is not for the operator: %s',
      async (to) => {
        save('pessoa', 'Operator');
        await open(to);

        expect(title()).toBe('Sem acesso');
        app.api().verify();
      },
    );
  });

  describe('page', () => {
    const STOCK = '/api/products/p1/stock';
    const HISTORY = `${STOCK}/movements?page=1`;
    const MOVE = `${STOCK}/movements`;
    const balance = { onHand: 1200, reserved: 200, available: 1000 };

    async function openPage(role: 'Operator' | 'Buyer' | 'Manager' = 'Manager') {
      await openAs(role, '/produtos/p1');
      await answer('/api/products/p1', bolt);
      await answer(STOCK, balance);
      await answer(HISTORY, pageOf([inbound]));
    }

    const numbers = () => [...root().querySelectorAll('.balance dd')].map((dd) => dd.textContent);

    it('shows the product, the stock and the history', async () => {
      await openPage();

      expect(title()).toBe('Parafuso');
      expect(text()).toContain('97,5%');
      expect(numbers()).toEqual(['1.200', '200', '1.000']);
      expect(rows()).toEqual([
        ['01/12/2026 10:30', 'Entrada Recebimento · NF-1 · por operador', '+1.000', '1.200'],
      ]);
    });

    it.each([
      ['Operator', false, true],
      ['Buyer', true, false],
      ['Manager', true, true],
    ] as const)('lets the %s edit: %s, move: %s', async (role, edits, moves) => {
      await openPage(role);

      expect(has('a', 'Editar')).toBe(edits);
      expect(has('button', 'Registrar')).toBe(moves);
    });

    it('says when the product does not exist', async () => {
      await openAs('Manager', '/produtos/p1');
      await fail('/api/products/p1', 404, 'product.not_found');

      expect(text()).toContain('Este produto não existe.');
      expect(has('button', 'Registrar')).toBe(false);
    });

    it.each([
      ['Inbound', '10', 'físico 1.210, disponível 1.010', 10, 'Entrada registrada.'],
      ['Outbound', '10', 'físico 1.190, disponível 990', 10, 'Saída registrada.'],
      ['Adjustment', '-3', 'físico 1.197, disponível 997', -3, 'Ajuste registrado.'],
    ])('registers %s of %s', async (kind, quantity, preview, sent, done) => {
      await openPage();
      type('type', kind);
      type('quantity', quantity);
      type('reason', 'Contagem');
      await show();
      expect(text()).toContain(preview);

      click('Registrar');
      click('Registrar');
      expect(await answer(MOVE, {}, 'POST')).toEqual({
        type: kind,
        quantity: sent,
        reason: 'Contagem',
        sourceDocument: null,
      });
      await answer(STOCK, { onHand: 1, reserved: 0, available: 1 });
      await answer(HISTORY, pageOf([inbound, { ...inbound, id: 'm2' }]));

      expect(text()).toContain(done);
      expect(numbers()).toEqual(['1', '0', '1']);
      expect(rows()).toHaveLength(2);
      expect(root().querySelector('mat-error')).toBeNull();
      expect(root().querySelector<HTMLInputElement>('[formControlName=quantity]')!.value).toBe('');
    });

    it('goes to the newest page of the history after a movement', async () => {
      await openAs('Manager', '/produtos/p1?pagina=2');
      await answer('/api/products/p1', bolt);
      await answer(STOCK, balance);
      await answer(`${MOVE}?page=2`, pageOf([inbound], 2, 21));

      type('quantity', '1');
      click('Registrar');
      await answer(MOVE, {}, 'POST');
      await answer(STOCK, balance);
      await answer(HISTORY, pageOf([inbound], 1, 22));

      expect(url()).toBe('/produtos/p1');
    });

    it('shows the newest page of the history when the answer is lost', async () => {
      await openAs('Manager', '/produtos/p1?pagina=2');
      await answer('/api/products/p1', bolt);
      await answer(STOCK, balance);
      await answer(`${MOVE}?page=2`, pageOf([inbound], 2, 21));

      type('quantity', '1');
      click('Registrar');
      await fail(MOVE, 0, undefined, 'POST');
      await answer(STOCK, balance);
      await answer(HISTORY, pageOf([inbound], 1, 22));

      expect(url()).toBe('/produtos/p1');
      expect(text()).toContain('pode ter sido registrada');
    });

    it('keeps the type for the next movement', async () => {
      await openPage();
      type('type', 'Outbound');
      type('quantity', '1');
      click('Registrar');
      await answer(MOVE, {}, 'POST');

      expect(root().querySelector<HTMLSelectElement>('[formControlName=type]')!.value).toBe(
        'Outbound',
      );
    });

    it('explains an address that is not of a product', async () => {
      await openAs('Manager', '/produtos/nada');
      await fail('/api/products/nada', 404, { correlationId: 'abc' });

      expect(text()).toContain('Não há nada neste endereço.');
      expect(has('button', 'Tentar de novo')).toBe(false);
    });

    it('asks for the reason only in an adjustment', async () => {
      await openPage();
      type('type', 'Adjustment');
      type('quantity', '0');
      click('Registrar');
      await show();
      const errors = () => [...root().querySelectorAll('mat-error')].map((e) => e.textContent);
      expect(errors()).toEqual(['Informe a diferença, como -3 ou 5.', 'Diga o motivo do ajuste.']);

      type('type', 'Outbound');
      type('quantity', '-3');
      await show();
      expect(errors()).toEqual(['Informe um número inteiro a partir de 1, sem ponto, como 1000.']);
      app.api().verify();
    });

    it.each([
      [422, 'stock.insufficient_stock', 'Não há saldo disponível para essa retirada.'],
      [500, { correlationId: 'abc' }, 'pode ter sido registrada. Confira o histórico'],
      [409, 'stock.concurrency_conflict', 'Outra movimentação aconteceu ao mesmo tempo.'],
      [0, undefined, 'pode ter sido registrada. Confira o histórico'],
      [502, undefined, 'pode ter sido registrada. Confira o histórico'],
    ])('explains the failure %i %j and updates the balance', async (status, code, message) => {
      await openPage();
      type('type', 'Outbound');
      type('quantity', '2000');
      await show();
      expect(text()).toContain('O saldo disponível não é suficiente.');

      click('Registrar');
      await fail(MOVE, status, code, 'POST');
      await answer(STOCK, { onHand: 5, reserved: 0, available: 5 });
      await answer(HISTORY, pageOf([inbound]));

      expect(text()).toContain(message);
      expect(numbers()).toEqual(['5', '0', '5']);
      expect(root().querySelector<HTMLInputElement>('[formControlName=quantity]')!.value).toBe(
        '2000',
      );
    });
  });
});
