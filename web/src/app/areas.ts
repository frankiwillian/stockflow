import { Role } from './auth/session-store';

export interface Area {
  path: string;
  title: string;
  icon: string;
  description: string;
  roles: readonly Role[];
}

const EVERYONE: readonly Role[] = ['Operator', 'Buyer', 'Manager'];

/** The menu, and who can open each area: the same table of docs/produto/visao.md. The Api has the last word. */
export const AREAS = {
  products: {
    path: 'produtos',
    title: 'Produtos e estoque',
    icon: 'products',
    description: 'Cadastro, saldo e movimentações',
    roles: EVERYONE,
  },
  replenishment: {
    path: 'reposicao',
    title: 'Reposição',
    icon: 'replenishment',
    description: 'O que está acabando e quando comprar',
    roles: ['Buyer', 'Manager'],
  },
  orders: {
    path: 'pedidos',
    title: 'Pedidos de venda',
    icon: 'orders',
    description: 'Criação, reserva e expedição',
    roles: EVERYONE,
  },
  suggestions: {
    path: 'sugestoes',
    title: 'Sugestões de compra',
    icon: 'suggestions',
    description: 'O que comprar, quanto e por quê',
    roles: ['Buyer', 'Manager'],
  },
  dashboard: {
    path: 'painel',
    title: 'Painel do gestor',
    icon: 'dashboard',
    description: 'Curva ABC, itens em risco e valor em estoque',
    roles: ['Manager'],
  },
} as const satisfies Record<string, Area>;

/** What only some roles do inside an area that more people open. */
export const ACTIONS = {
  manageProducts: { roles: ['Buyer', 'Manager'] },
  moveStock: { roles: ['Operator', 'Manager'] },
  manageOrders: { roles: ['Operator', 'Manager'] },
} as const satisfies Record<string, Pick<Area, 'roles'>>;

export const ROLE_NAMES: Record<Role, string> = {
  Operator: 'Operador',
  Buyer: 'Comprador',
  Manager: 'Gestor',
};

export function areasOf(role: Role): Area[] {
  return Object.values<Area>(AREAS).filter((area) => area.roles.includes(role));
}
