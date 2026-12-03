import { inject } from '@angular/core';
import { CanActivateFn, RedirectCommand, Router } from '@angular/router';
import { Area } from '../areas';
import { Session } from './session';

export const signedIn: CanActivateFn = (_, state) =>
  inject(Session).user()
    ? true
    : inject(Router).createUrlTree(['/entrar'], {
        queryParams: state.url === '/' ? {} : { voltar: state.url },
      });

export const signedOut: CanActivateFn = () =>
  inject(Session).user() ? inject(Router).createUrlTree(['/']) : true;

/** Keeps the address, so the person sees what they tried to open. */
export function allowed(area: Area): CanActivateFn {
  return (_, state) => {
    const user = inject(Session).user();
    return user && area.roles.includes(user.role)
      ? true
      : new RedirectCommand(inject(Router).createUrlTree(['/sem-acesso']), {
          browserUrl: state.url,
        });
  };
}
