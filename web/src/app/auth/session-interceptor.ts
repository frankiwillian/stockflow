import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { Session, WITHOUT_SESSION } from './session';

/** Sends the access token to the Api, and to nobody else. */
export const sessionInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith('/api/') || request.context.get(WITHOUT_SESSION)) {
    return next(request);
  }

  const session = inject(Session);
  const send = (token: string | null) =>
    token ? next(withToken(request, token)) : throwError(() => sessionIsOver(request));

  return from(session.accessToken()).pipe(
    switchMap((token) =>
      send(token).pipe(
        catchError((error: unknown) =>
          // The Api refused the token before doing anything, so the call can be repeated once.
          token && error instanceof HttpErrorResponse && error.status === 401
            ? from(session.replace(token)).pipe(switchMap(send))
            : throwError(() => error),
        ),
      ),
    ),
  );
};

function withToken(request: HttpRequest<unknown>, token: string): HttpRequest<unknown> {
  return request.clone({ setHeaders: { Authorization: `Bearer ${token}` } });
}

function sessionIsOver(request: HttpRequest<unknown>): HttpErrorResponse {
  return new HttpErrorResponse({ status: 401, url: request.url });
}
