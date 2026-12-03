/** The shapes of the Api that the screens use. */
export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface ProductData {
  name: string;
  unitCost: number;
  leadTimeDays: number;
  /** In percent: 90, 95, 97.5 or 99. */
  serviceLevel: number;
  packMultiple: number;
  /** Used while the product has less than 30 days of sales. */
  manualDailyDemand: number | null;
}

export interface Product extends ProductData {
  id: string;
  sku: string;
}

export interface StockBalance {
  onHand: number;
  reserved: number;
  available: number;
}

export type MovementType = 'Inbound' | 'Outbound' | 'Adjustment';

export interface StockMovement {
  id: string;
  type: MovementType | 'Sale';
  /** With a sign. */
  quantity: number;
  balanceAfter: number;
  occurredAt: string;
  user: string;
  reason: string | null;
  sourceDocument: string | null;
}

export type ReplenishmentStatus = 'Stockout' | 'Attention' | 'Ok';

export interface Replenishment {
  productId: string;
  sku: string;
  name: string;
  available: number;
  reorderPoint: number;
  economicOrderQuantity: number;
  status: ReplenishmentStatus;
  demandSource: 'None' | 'Manual' | 'SalesHistory';
  abcClass: 'A' | 'B' | 'C' | null;
  abcCalculatedAt: string | null;
}

export function productUrl(id: string): string {
  return `/api/products/${encodeURIComponent(id)}`;
}
