import { testApp } from '../../../testing/app';
import { Replenishment } from '../../shared/api';

const item: Replenishment = {
  productId: 'p1',
  sku: 'PAR-M8',
  name: 'Parafuso',
  available: 0,
  reorderPoint: 1100,
  economicOrderQuantity: 276,
  status: 'Stockout',
  demandSource: 'SalesHistory',
  abcClass: 'A',
  abcCalculatedAt: '2026-12-02T02:00:07',
};

describe('replenishment', () => {
  const { answer, fail, follow, openAs, root, rows, text, url } = testApp();
  const LIST = '/api/replenishment?page=1';

  it('shows each status with text and icon, and not only with the color', async () => {
    await openAs('Buyer', '/reposicao');
    await answer(LIST, {
      items: [
        item,
        { ...item, productId: 'p2', status: 'Attention', available: 1100 },
        { ...item, productId: 'p3', status: 'Ok', available: 2000, abcClass: null },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 3,
    });

    expect(rows()).toEqual([
      ['Ruptura', 'ParafusoPAR-M8', '0', '1.100', '276', 'A'],
      ['Atenção', 'ParafusoPAR-M8', '1.100', '1.100', '276', 'A'],
      ['OK', 'ParafusoPAR-M8', '2.000', '1.100', '276', '—'],
    ]);
    const icons = [...root().querySelectorAll('.status path')].map((path) =>
      path.getAttribute('d'),
    );
    expect(new Set(icons).size).toBe(3);
    expect(text()).toContain('classe ABC calculada em 02/12/2026 02:00');
    expect(root().querySelector('tbody a')?.getAttribute('href')).toBe('/produtos/p1');
  });

  it('says why there is nothing to calculate', async () => {
    const zero = { ...item, reorderPoint: 0, economicOrderQuantity: 0 };
    await openAs('Manager', '/reposicao');
    await answer(LIST, {
      items: [zero, { ...zero, productId: 'p2', demandSource: 'None' }],
      page: 1,
      pageSize: 20,
      totalCount: 2,
    });

    expect(rows().map((row) => row[4])).toEqual([
      'Sem vendas em 90 dias',
      'Sem demanda para calcular',
    ]);
  });

  it('goes through the pages', async () => {
    await openAs('Buyer', '/reposicao');
    await answer(LIST, { items: [item], page: 1, pageSize: 20, totalCount: 21 });
    follow('Próxima');
    await answer('/api/replenishment?page=2', {
      items: [item],
      page: 2,
      pageSize: 20,
      totalCount: 21,
    });

    expect(url()).toBe('/reposicao?pagina=2');
    expect(text()).toContain('Página 2 de 2');
  });

  it('explains the failure', async () => {
    await openAs('Buyer', '/reposicao');
    await fail(LIST, 403, 'auth.forbidden');

    expect(text()).toContain('O seu perfil não pode fazer isso.');
  });

  it('says when there are no products', async () => {
    await openAs('Buyer', '/reposicao');
    await answer(LIST, { items: [], page: 1, pageSize: 20, totalCount: 0 });

    expect(text()).toContain('Ainda não há produtos para repor.');
  });
});
