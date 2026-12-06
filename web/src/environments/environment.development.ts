import { Environment } from './environment-type';

/** The public test users that the Api creates only in Development (README). */
export const environment: Environment = {
  testUsers: [
    { userName: 'gestor', description: 'Empresa 1, faz tudo' },
    { userName: 'comprador', description: 'Empresa 1, cuida de produtos e compras' },
    { userName: 'operador', description: 'Empresa 1, cuida do estoque e dos pedidos' },
    { userName: 'gestor2', description: 'Empresa 2, faz tudo' },
  ],
  testPassword: 'StockFlow-demo-2026',
  apiUrl: '',
  sleeps: false,
};
