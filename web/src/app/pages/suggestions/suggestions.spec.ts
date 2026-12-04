import { testApp } from '../../../testing/app';
import { save } from '../../../testing/auth';
import { Paged, Suggestion } from '../../shared/api';

const open: Suggestion = {
  id: 's1',
  productId: 'p1',
  sku: 'PAR-M8',
  productName: 'Parafuso',
  quantity: 1276,
  available: 90,
  reorderPoint: 110,
  status: 'Open',
  createdAt: '2026-12-03T10:30:00',
  decidedAt: null,
  decidedBy: null,
};
const approved: Suggestion = {
  ...open,
  status: 'Approved',
  decidedAt: '2026-12-03T11:00:00',
  decidedBy: 'comprador',
};

function pageOf(items: Suggestion[], page = 1, totalCount = items.length): Paged<Suggestion> {
  return { items, page, pageSize: 20, totalCount };
}

describe('purchase suggestions', () => {
  const {
    answer,
    api,
    dialog,
    fail,
    follow,
    open: openPage,
    openAs,
    root,
    show,
    text,
    title,
    url,
  } = testApp();
  const OPEN = '/api/purchase-suggestions?page=1&status=Open';

  function press(label: string): void {
    root().querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!.click();
  }

  it('starts with the open ones and says why to buy', async () => {
    await openAs('Buyer', '/sugestoes');
    await answer(OPEN, pageOf([open]));

    expect(text()).toContain('Comprar 1.276');
    expect(text()).toContain(
      'Em 03/12/2026 10:30, o disponível era 90 e o ponto de pedido era 110.',
    );
    expect(root().querySelector('li a')?.getAttribute('href')).toBe('/produtos/p1');
  });

  it('approves only after the confirmation, and says what comes next', async () => {
    await openAs('Buyer', '/sugestoes');
    await answer(OPEN, pageOf([open]));

    press('Aprovar a compra de Parafuso');
    const asked = await dialog('Voltar');
    expect(asked).toContain('1.276 unidades de Parafuso. A decisão é final.');
    api().expectNone('/api/purchase-suggestions/s1/approve');

    press('Aprovar a compra de Parafuso');
    await dialog('Aprovar');
    await answer('/api/purchase-suggestions/s1/approve', approved, 'POST');
    await answer(OPEN, pageOf([]));

    expect(text()).toContain('Compra de 1.276 de Parafuso aprovada.');
    expect(text()).toContain('Nenhuma compra para decidir agora.');
    expect(document.activeElement?.className).toContain('outcome');
  });

  it('rejects', async () => {
    await openAs('Manager', '/sugestoes');
    await answer(OPEN, pageOf([open]));
    press('Rejeitar a compra de Parafuso');
    await dialog('Rejeitar');
    await answer(
      '/api/purchase-suggestions/s1/reject',
      { ...approved, status: 'Rejected' },
      'POST',
    );
    await answer(OPEN, pageOf([]));

    expect(text()).toContain('Compra de Parafuso rejeitada.');
  });

  it.each([
    [422, 'purchase_suggestion.already_decided', 'já tinha sido decidida'],
    [409, 'purchase_suggestion.concurrency_conflict', 'já tinha sido decidida'],
    [0, undefined, 'Não deu para confirmar'],
    [500, 'any', 'Não deu para confirmar'],
  ])('reads the list again after the failure %s %s', async (status, code, message) => {
    await openAs('Buyer', '/sugestoes');
    await answer(OPEN, pageOf([open]));
    press('Aprovar a compra de Parafuso');
    await dialog('Aprovar');
    await fail('/api/purchase-suggestions/s1/approve', status, code, 'POST');
    await answer(OPEN, pageOf([]));

    expect(root().querySelector('[role=alert]')?.textContent).toContain(message);
    expect(text()).not.toContain('aprovada.');
  });

  it('shows who decided, with nothing left to decide', async () => {
    await openAs('Buyer', '/sugestoes');
    await answer(OPEN, pageOf([]));
    follow('Aprovadas');
    await answer('/api/purchase-suggestions?page=1&status=Approved', pageOf([approved]));

    expect(url()).toBe('/sugestoes?situacao=aprovadas');
    expect(text()).toContain('Aprovada em 03/12/2026 11:00, por comprador.');
    expect(root().querySelector('li button')).toBeNull();
  });

  it('shows all of them, page by page', async () => {
    await openAs('Buyer', '/sugestoes?situacao=todas&pagina=2');
    await answer('/api/purchase-suggestions?page=2', pageOf([open], 2, 21));

    expect(text()).toContain('Página 2 de 2');
  });

  it('explains the failure and tries again', async () => {
    await openAs('Buyer', '/sugestoes');
    await fail(OPEN, 0);

    expect(text()).toContain('não está respondendo');
    expect(text()).not.toContain('Nenhuma compra');
  });

  it('reads the list again even if it was loading when the decision arrived', async () => {
    await openAs('Buyer', '/sugestoes');
    await answer(OPEN, pageOf([open]));
    press('Aprovar a compra de Parafuso');
    await dialog('Aprovar');
    const sent = api().expectOne('/api/purchase-suggestions/s1/approve');
    follow('Todas');
    await show();
    const old = api().expectOne('/api/purchase-suggestions?page=1');
    sent.flush(approved);
    await show();

    expect(old.cancelled).toBe(true);
    await answer('/api/purchase-suggestions?page=1', pageOf([approved]));
    expect(root().querySelector('li button')).toBeNull();
  });

  it('forgets the last decision in another filter', async () => {
    await openAs('Buyer', '/sugestoes');
    await answer(OPEN, pageOf([open]));
    press('Aprovar a compra de Parafuso');
    await dialog('Aprovar');
    await answer('/api/purchase-suggestions/s1/approve', approved, 'POST');
    await answer(OPEN, pageOf([]));
    follow('Rejeitadas');
    await answer('/api/purchase-suggestions?page=1&status=Rejected', pageOf([]));

    expect(text()).not.toContain('aprovada.');
  });

  it('does nothing in the page that the person went to while it was sending', async () => {
    await openAs('Buyer', '/sugestoes');
    await answer(OPEN, pageOf([open]));
    press('Aprovar a compra de Parafuso');
    await dialog('Aprovar');
    const sent = api().expectOne('/api/purchase-suggestions/s1/approve');
    follow('Parafuso');
    await vi.waitFor(() => expect(url()).toBe('/produtos/p1'));
    sent.flush(approved);
    await show();

    expect(url()).toBe('/produtos/p1');
    api().expectNone(OPEN);
  });

  it('is closed to the operator', async () => {
    save('pessoa', 'Operator');
    await openPage('/sugestoes');

    expect(title()).toBe('Sem acesso');
  });
});
