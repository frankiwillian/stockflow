import { OrderStatus } from '../../shared/api';
import { FilterOption } from '../../shared/status-filter';
import { Status } from '../../shared/status-tag';

export const ORDER_STATUS: Record<OrderStatus, Status & { meaning: string }> = {
  Created: {
    text: 'Criado',
    icon: 'waiting',
    tone: 'quiet',
    meaning: 'A reserva está demorando mais que o normal. Atualize daqui a pouco.',
  },
  AwaitingStock: {
    text: 'Aguardando estoque',
    icon: 'attention',
    tone: 'warn',
    meaning:
      'Falta saldo de algum produto, então nada foi reservado. A reserva acontece sozinha quando houver saldo para o pedido inteiro.',
  },
  Reserved: {
    text: 'Reservado',
    icon: 'ok',
    tone: 'good',
    meaning: 'O estoque está separado para este pedido. Falta expedir.',
  },
  Shipped: {
    text: 'Expedido',
    icon: 'shipped',
    tone: 'good',
    meaning: 'O estoque saiu, e a venda está no histórico de cada produto.',
  },
  Cancelled: {
    text: 'Cancelado',
    icon: 'cancelled',
    tone: 'quiet',
    meaning: 'Nada está reservado para este pedido.',
  },
};

export const ORDER_FILTERS: readonly FilterOption<OrderStatus>[] = [
  { param: null, text: 'Todos' },
  { param: 'criados', text: 'Criados', status: 'Created' },
  { param: 'aguardando', text: 'Aguardando estoque', status: 'AwaitingStock' },
  { param: 'reservados', text: 'Reservados', status: 'Reserved' },
  { param: 'expedidos', text: 'Expedidos', status: 'Shipped' },
  { param: 'cancelados', text: 'Cancelados', status: 'Cancelled' },
];
