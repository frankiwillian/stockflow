import { HttpInterceptorFn } from '@angular/common/http';
import { Injectable, InjectionToken, computed, inject, signal } from '@angular/core';
import { Observable, defer, finalize } from 'rxjs';
import { environment } from '../environments/environment';

/** The public demonstration sleeps when nobody uses it, so it does not spend the free quota (ADR 0015). */
export const SLEEPS = new InjectionToken<boolean>('SLEEPS', { factory: () => environment.sleeps });

/** A call slower than this is probably waking the demonstration up. */
export const SLOW_AFTER_MS = 3_000;

/** Whether a call of the Api is taking long, so the screen can say why. */
@Injectable({ providedIn: 'root' })
export class WakeUp {
  private readonly slowCalls = signal(0);

  readonly isWaking = computed(() => this.slowCalls() > 0);

  track<T>(call: Observable<T>): Observable<T> {
    return defer(() => {
      let isSlow = false;
      const timer = setTimeout(() => {
        isSlow = true;
        this.slowCalls.update((count) => count + 1);
      }, SLOW_AFTER_MS);

      return call.pipe(
        finalize(() => {
          clearTimeout(timer);
          if (isSlow) {
            this.slowCalls.update((count) => count - 1);
          }
        }),
      );
    });
  }
}

export const wakeUpInterceptor: HttpInterceptorFn = (request, next) =>
  inject(SLEEPS) && request.url.startsWith('/api/')
    ? inject(WakeUp).track(next(request))
    : next(request);
