import { inject } from '@angular/core';
import { CanActivateFn, RedirectCommand, Router } from '@angular/router';
import { Session } from './session';
import { Role } from './session-store';

export const signedIn: CanActivateFn = (_, state) =>
  inject(Session).user()
    ? true
    : inject(Router).createUrlTree(['/entrar'], {
        queryParams: state.url === '/' ? {} : { voltar: state.url },
      });

export const signedOut: CanActivateFn = () =>
  inject(Session).user() ? inject(Router).createUrlTree(['/']) : true;

/** Keeps the address, so the person sees what they tried to open. */
export function allowed(to: { roles: readonly Role[] }): CanActivateFn {
  return (_, state) => {
    return inject(Session).can(to)
      ? true
      : new RedirectCommand(inject(Router).createUrlTree(['/sem-acesso']), {
          browserUrl: state.url,
        });
  };
}
