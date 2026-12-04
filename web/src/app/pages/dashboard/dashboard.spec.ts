import { testApp } from '../../../testing/app';
import { AbcProduct, AbcReport, Replenishment, StockReport } from '../../shared/api';

const stock: StockReport = {
  stockValue: 125000.5,
  productCount: 1200,
  stockoutCount: 3,
  attentionCount: 8,
};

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
  abcCalculatedAt: null,
};

const drill: AbcProduct = {
  productId: 'p1',
  sku: 'FUR-01',
  name: 'Furadeira',
  quantitySold: 1500,
  consumptionValue: 9000,
  percentage: 90,
  cumulativePercentage: 90,
  class: 'A',
};
const bolt: AbcProduct = {
  productId: 'p2',
  sku: 'PAR-M8',
  name: 'Parafuso',
  quantitySold: 40,
  consumptionValue: 825,
  percentage: 8.25,
  cumulativePercentage: 98.25,
  class: 'B',
};
const idle: AbcProduct = {
  ...bolt,
  productId: 'p3',
  name: 'Parado',
  quantitySold: 0,
  consumptionValue: 0,
  percentage: 0,
  cumulativePercentage: 100,
  class: 'C',
};

function abc(...items: AbcProduct[]): AbcReport {
  return {
    from: '2025-12-04',
    to: '2026-12-03',
    consumptionValue: 10000,
    classes: [
      { class: 'A', productCount: 1, consumptionValue: 9000, percentage: 90 },
      { class: 'B', productCount: 1, consumptionValue: 825, percentage: 8.25 },
      { class: 'C', productCount: 1198, consumptionValue: 175, percentage: 1.75 },
    ],
    products: { items, page: 1, pageSize: 20, totalCount: items.length },
  };
}

describe('dashboard', () => {
  const { answer, click, fail, openAs, root, show, text } = testApp();
  const STOCK = '/api/reports/stock';
  const RISK = '/api/replenishment?page=1&pageSize=5';
  const ABC = '/api/reports/abc?page=1&pageSize=20';

  const list = (...items: Replenishment[]) => ({
    items,
    page: 1,
    pageSize: 5,
    totalCount: items.length,
  });
  const section = (index: number) => root().querySelectorAll('section')[index];
  const textOf = (element: Element | null) => element?.textContent?.replace(/\s+/g, ' ').trim();
  const rowsOf = (table: Element) =>
    [...table.querySelectorAll('tbody tr')].map((row) => [...row.children].map(textOf));

  it('shows the value of the stock and the products at risk', async () => {
    await openAs('Manager', '/painel');
    await answer(STOCK, stock);
    await answer(RISK, list(item, { ...item, productId: 'p2', status: 'Attention', available: 7 }));
    await answer(ABC, abc(drill));

    const numbers = [...section(0).querySelectorAll('dl > div')].map((part) =>
      [...part.children].slice(0, 2).map(textOf),
    );
    expect(numbers).toEqual([
      ['Valor em estoque', 'R$ 125.000,50'],
      ['Ruptura', '3'],
      ['Atenção', '8'],
    ]);
    expect(textOf(section(0))).toContain('de 1.200 produtos');
    expect([...section(0).querySelectorAll('a')].map((a) => a.getAttribute('href'))).toEqual([
      '/reposicao',
      '/reposicao',
    ]);
    expect(rowsOf(section(1))).toEqual([
      ['Ruptura', 'ParafusoPAR-M8', '0', '1.100'],
      ['Atenção', 'ParafusoPAR-M8', '7', '1.100'],
    ]);
    expect(section(1).querySelector('tbody a')?.getAttribute('href')).toBe('/produtos/p1');
    expect(section(1).querySelector('.heading a')?.getAttribute('href')).toBe('/reposicao');
  });

  it('leaves out of the risk what is fine', async () => {
    await openAs('Manager', '/painel');
    await answer(RISK, list(item, { ...item, productId: 'p2', status: 'Ok' }));

    expect(rowsOf(section(1))).toHaveLength(1);
  });

  it.each([
    ['Nenhum produto em risco agora.', list({ ...item, status: 'Ok' })],
    ['Ainda não há produtos cadastrados.', list()],
  ])('says "%s"', async (message, body) => {
    await openAs('Manager', '/painel');
    await answer(RISK, body);

    expect(textOf(section(1))).toContain(message);
    expect(section(1).querySelector('table')).toBeNull();
  });

  it('shows the curve by class and by product, without the ones that did not sell', async () => {
    await openAs('Manager', '/painel');
    await answer(ABC, abc(drill, bolt, idle));

    const [classes, products] = section(2).querySelectorAll('table');
    expect(textOf(section(2))).toContain('de 04/12/2025 a 03/12/2026');
    expect(rowsOf(classes)).toEqual([
      ['A', '1', 'R$ 9.000,00', '90%'],
      ['B', '1', 'R$ 825,00', '8,3%'],
      ['C', '1.198', 'R$ 175,00', '1,8%'],
    ]);
    expect(rowsOf(products)).toEqual([
      ['1', 'FuradeiraFUR-01', '1.500', 'R$ 9.000,00', '90%', '90%', 'A'],
      ['2', 'ParafusoPAR-M8', '40', 'R$ 825,00', '8,3%', '98,3%', 'B'],
    ]);
  });

  it('draws a single product, with the point of the sum and no line', async () => {
    await openAs('Manager', '/painel');
    await answer(ABC, abc({ ...drill, percentage: 100, cumulativePercentage: 100 }));

    expect(root().querySelectorAll('.bars rect')).toHaveLength(1);
    expect(root().querySelectorAll('.cumulative')).toHaveLength(0);
    expect(root().querySelector('circle')?.getAttribute('cy')).toBe('0%');
    expect(textOf(root().querySelector('h3'))).toBe('O produto vendido');
  });

  it('says that nothing was sold in place of the chart', async () => {
    await openAs('Manager', '/painel');
    await answer(ABC, abc(idle));

    expect(textOf(section(2))).toContain('Nenhuma venda expedida no período.');
    expect(section(2).querySelector('table, app-abc-chart')).toBeNull();
  });

  it('fails in one part without taking the others', async () => {
    await openAs('Manager', '/painel');
    await fail(STOCK, 500, { correlationId: 'abc-1' });
    await answer(RISK, list(item));
    await answer(ABC, abc(drill));

    expect(root().querySelectorAll('[role=alert]')).toHaveLength(1);
    expect(textOf(section(0))).toContain('abc-1');
    expect(text()).toContain('Furadeira');

    click('Tentar de novo');
    await answer(STOCK, stock);

    expect(root().querySelector('[role=alert]')).toBeNull();
    expect(textOf(section(0))).toContain('R$ 125.000,50');
  });

  describe('chart', () => {
    const chart = () => root().querySelector<HTMLElement>('.chart')!;
    const tip = () => textOf(chart().querySelector('.tip'));
    const all = (selector: string, name: string) =>
      [...chart().querySelectorAll(selector)].map((found) => found.getAttribute(name));

    async function press(key: string): Promise<void> {
      chart().dispatchEvent(new KeyboardEvent('keydown', { key }));
      await show();
    }

    async function point(type: string, target: Element, pointerType: string): Promise<void> {
      // jsdom has no PointerEvent with a type of pointer.
      target.dispatchEvent(Object.assign(new Event(type), { pointerType }));
      await show();
    }

    beforeEach(async () => {
      await openAs('Manager', '/painel');
      await answer(ABC, abc(drill, bolt));
    });

    it('draws the part of each product and the sum, both in the same scale', () => {
      expect(all('.bars rect', 'y')).toEqual(['10%', '91.75%']);
      expect(['x1', 'y1', 'x2', 'y2'].map((name) => all('.cumulative', name)[0])).toEqual([
        '25%',
        '10%',
        '75%',
        '1.75%',
      ]);
      expect(textOf(chart().querySelector('.end'))).toBe('98,3%');
    });

    it('tells the numbers of the product under the mouse', async () => {
      const second = chart().querySelectorAll('.target')[1];
      await point('pointerenter', second, 'mouse');
      expect([...chart().querySelectorAll('.tip p')].map(textOf)).toEqual([
        'Parafuso',
        '8,3% do valor vendido',
        '98,3% acumulado',
        'Classe B',
      ]);

      await point('pointerleave', chart(), 'mouse');
      expect(tip()).toBeUndefined();
    });

    it('keeps the numbers after a tap', async () => {
      await point('pointerenter', chart().querySelector('.target')!, 'touch');
      await point('pointerleave', chart(), 'touch');

      expect(tip()).toContain('Furadeira');
    });

    it('forgets the numbers when the finger was only scrolling the page', async () => {
      await point('pointerenter', chart().querySelector('.target')!, 'touch');
      await point('pointercancel', chart(), 'touch');

      expect(tip()).toBeUndefined();
    });

    it.each(['altKey', 'ctrlKey', 'metaKey', 'shiftKey'])(
      'leaves the shortcuts with %s to the browser',
      async (modifier) => {
        const event = new KeyboardEvent('keydown', {
          key: 'ArrowLeft',
          cancelable: true,
          [modifier]: true,
        });
        chart().dispatchEvent(event);
        await show();

        expect(event.defaultPrevented).toBe(false);
        expect(tip()).toBeUndefined();
      },
    );

    it('is read out whole for each product', () => {
      expect(chart().querySelector('[aria-live]')?.getAttribute('aria-atomic')).toBe('true');
    });

    it('goes through the products with the keyboard', async () => {
      chart().focus();
      await show();
      expect(tip()).toContain('Furadeira');

      await press('ArrowRight');
      expect(tip()).toContain('Parafuso');
      await press('ArrowRight');
      expect(tip()).toContain('Parafuso');
      await press('Home');
      expect(tip()).toContain('Furadeira');
      await press('ArrowLeft');
      expect(tip()).toContain('Furadeira');
      await press('End');
      expect(tip()).toContain('Parafuso');
      await press('Escape');
      expect(tip()).toBeUndefined();

      await press('ArrowRight');
      chart().blur();
      await show();
      expect(tip()).toBeUndefined();
    });
  });
});
