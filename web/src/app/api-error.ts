import { HttpErrorResponse } from '@angular/common/http';

/** The body of the errors of the Api (RFC 9457). */
interface Problem {
  code?: string;
  correlationId?: string;
}

const MESSAGES: Record<string, string> = {
  'auth.invalid_credentials': 'Usuário ou senha incorretos.',
  'auth.too_many_attempts': 'Muitas tentativas. Espere um minuto e tente de novo.',
  'auth.forbidden': 'O seu perfil não pode fazer isso.',
  'request.validation': 'Algum valor não foi aceito. Confira os campos.',
  'product.not_found': 'Este produto não existe.',
  'product.duplicate_sku': 'Já existe um produto com este SKU.',
  'sales_order.not_found': 'Este pedido não existe.',
  'stock.insufficient_stock':
    'Não há saldo disponível para essa retirada. O que está reservado é dos pedidos.',
  'stock.concurrency_conflict':
    'Outra movimentação aconteceu ao mesmo tempo. Confira o histórico e, se a sua não estiver lá, envie de novo.',
  'stock.balance_overflow': 'O saldo ficaria grande demais.',
};

const OUT_OF_REACH = 'O sistema não está respondendo. Confira se a Api está no ar e tente de novo.';

/** What to tell the person when a call fails. A screen can have its own words for some codes. */
export function messageOf(error: unknown, messages: Record<string, string> = {}): string {
  if (!(error instanceof HttpErrorResponse) || isOutOfReach(error)) {
    return OUT_OF_REACH; // Not a response: the time limit of the call.
  }

  const problem = problemOf(error);

  if (error.status === 404 && !problem.code) {
    return 'Não há nada neste endereço. Confira se ele está certo.';
  }

  return (
    messages[problem.code ?? ''] ??
    MESSAGES[problem.code ?? ''] ??
    'Algo deu errado. Tente de novo.' +
      (problem.correlationId ? ` Se continuar, informe o código ${problem.correlationId}.` : '')
  );
}

/**
 * True when the Api said no, so nothing changed. In any other failure, even an error 500, the change may have been
 * saved (ADR 0012).
 */
export function wasRefused(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status >= 400 && error.status < 500;
}

function isOutOfReach(error: HttpErrorResponse): boolean {
  // Only the Api sends those fields, and not the proxy in front of it.
  const { code, correlationId } = problemOf(error);
  return error.status === 0 || (error.status >= 500 && !code && !correlationId);
}

export function codeOf(error: unknown): string | undefined {
  return error instanceof HttpErrorResponse ? problemOf(error).code : undefined;
}

function problemOf({ error }: HttpErrorResponse): Problem {
  return typeof error === 'object' && error !== null ? (error as Problem) : {};
}
