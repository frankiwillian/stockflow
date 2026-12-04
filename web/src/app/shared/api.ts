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

export type AbcClass = 'A' | 'B' | 'C';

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
  abcClass: AbcClass | null;
  abcCalculatedAt: string | null;
}

export type OrderStatus = 'Created' | 'AwaitingStock' | 'Reserved' | 'Shipped' | 'Cancelled';

/** An order in the list. */
export interface OrderSummary {
  id: string;
  /** Such as SO-000123. */
  documentNumber: string;
  customerName: string;
  status: OrderStatus;
  itemCount: number;
  createdAt: string;
}

export interface Order {
  id: string;
  documentNumber: string;
  customerName: string;
  status: OrderStatus;
  items: { productId: string; sku: string; productName: string; quantity: number }[];
  createdAt: string;
  createdBy: string;
  statusChangedAt: string;
  /** "system" when it was the Worker. */
  statusChangedBy: string;
}

export type SuggestionStatus = 'Open' | 'Approved' | 'Rejected';

export interface Suggestion {
  id: string;
  productId: string;
  sku: string;
  productName: string;
  quantity: number;
  /** The two numbers that caused it. They do not follow the stock. */
  available: number;
  reorderPoint: number;
  status: SuggestionStatus;
  createdAt: string;
  decidedAt: string | null;
  decidedBy: string | null;
}

export interface StockReport {
  stockValue: number;
  productCount: number;
  stockoutCount: number;
  attentionCount: number;
}

/** A product of the ABC curve. The percentages are of the value sold of all products. */
export interface AbcProduct {
  productId: string;
  sku: string;
  name: string;
  quantitySold: number;
  consumptionValue: number;
  percentage: number;
  cumulativePercentage: number;
  class: AbcClass;
}

export interface AbcReport {
  /** Days, such as 2026-12-02. */
  from: string;
  to: string;
  consumptionValue: number;
  classes: {
    class: AbcClass;
    productCount: number;
    consumptionValue: number;
    percentage: number;
  }[];
  products: Paged<AbcProduct>;
}

export function orderUrl(id: string): string {
  return `/api/sales-orders/${encodeURIComponent(id)}`;
}

export function productUrl(id: string): string {
  return `/api/products/${encodeURIComponent(id)}`;
}
