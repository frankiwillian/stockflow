import { HttpErrorResponse } from '@angular/common/http';

/** The body of the errors of the Api (RFC 9457). */
interface Problem {
  code?: string;
  correlationId?: string;
}

const MESSAGES: Record<string, string> = {
  'auth.invalid_credentials': 'Usuário ou senha incorretos.',
  'auth.too_many_attempts': 'Muitas tentativas. Espere um minuto e tente de novo.',
};

const OUT_OF_REACH = 'O sistema não está respondendo. Confira se a Api está no ar e tente de novo.';

/** What to tell the person when a call fails. */
export function messageOf(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) {
    return OUT_OF_REACH; // The time limit of the call.
  }

  const problem = problemOf(error);
  if (error.status === 0 || (error.status >= 500 && !problem.code && !problem.correlationId)) {
    return OUT_OF_REACH; // Only the Api sends those fields, and not the proxy in front of it.
  }

  return (
    MESSAGES[problem.code ?? ''] ??
    'Algo deu errado. Tente de novo.' +
      (problem.correlationId ? ` Se continuar, informe o código ${problem.correlationId}.` : '')
  );
}

function problemOf({ error }: HttpErrorResponse): Problem {
  return typeof error === 'object' && error !== null ? (error as Problem) : {};
}
