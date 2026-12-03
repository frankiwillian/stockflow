import { DOCUMENT, InjectionToken, inject } from '@angular/core';

export type Lock = <T>(work: () => Promise<T>) => Promise<T>;

/** Runs one piece of work at a time among all the tabs of the browser. */
export const SESSION_LOCK = new InjectionToken<Lock>('SESSION_LOCK', {
  providedIn: 'root',
  factory: () => {
    // Only exists in HTTPS and in localhost. Without it, each tab is on its own and the Api answers 409.
    const locks = navigator.locks as LockManager | undefined;
    return async (work) => (locks ? await locks.request('stockflow.session', work) : await work());
  },
});

/** Loads a page from scratch, so nothing of the last user stays in memory. */
export const LOAD_PAGE = new InjectionToken<(url: string) => void>('LOAD_PAGE', {
  providedIn: 'root',
  factory: () => {
    const { location } = inject(DOCUMENT);
    return (url) => location.assign(url);
  },
});
