import { ReplenishmentStatus } from './api';
import { Status } from './status-tag';

export const REPLENISHMENT_STATUS: Record<ReplenishmentStatus, Status> = {
  Stockout: { text: 'Ruptura', icon: 'stockout', tone: 'bad' },
  Attention: { text: 'Atenção', icon: 'attention', tone: 'warn' },
  Ok: { text: 'OK', icon: 'ok', tone: 'good' },
};
