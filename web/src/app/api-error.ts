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
  'stock.insufficient_stock':
    'Não há saldo disponível para essa retirada. O que está reservado é dos pedidos.',
  'stock.concurrency_conflict':
    'Outra movimentação aconteceu ao mesmo tempo. Confira o saldo e envie de novo.',
  'stock.balance_overflow': 'O saldo ficaria grande demais.',
};

const OUT_OF_REACH = 'O sistema não está respondendo. Confira se a Api está no ar e tente de novo.';

/** What to tell the person when a call fails. */
export function messageOf(error: unknown): string {
  if (!hasAnswer(error)) {
    return OUT_OF_REACH;
  }

  const problem = problemOf(error);

  return (
    MESSAGES[problem.code ?? ''] ??
    'Algo deu errado. Tente de novo.' +
      (problem.correlationId ? ` Se continuar, informe o código ${problem.correlationId}.` : '')
  );
}

/** False when nobody knows if the Api did what was asked. */
export function hasAnswer(error: unknown): error is HttpErrorResponse {
  if (!(error instanceof HttpErrorResponse) || error.status === 0) {
    return false; // The time limit of the call, or the network.
  }
  // Only the Api sends those fields, and not the proxy in front of it.
  const { code, correlationId } = problemOf(error);
  return error.status < 500 || code !== undefined || correlationId !== undefined;
}

export function codeOf(error: unknown): string | undefined {
  return error instanceof HttpErrorResponse ? problemOf(error).code : undefined;
}

function problemOf({ error }: HttpErrorResponse): Problem {
  return typeof error === 'object' && error !== null ? (error as Problem) : {};
}
