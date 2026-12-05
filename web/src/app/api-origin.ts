import { HttpInterceptorFn } from '@angular/common/http';
import { InjectionToken, inject } from '@angular/core';
import { environment } from '../environments/environment';

/**
 * Where the Api is. Empty means the domain of the panel, through the proxy of `npm start` or of the image. The public
 * demonstration has the panel and the Api on different domains (ADR 0015).
 */
export const API_ORIGIN = new InjectionToken<string>('API_ORIGIN', {
  factory: () => environment.apiUrl,
});

/** Comes after the session one, which only sends the token to the paths of the Api. */
export const apiOriginInterceptor: HttpInterceptorFn = (request, next) => {
  const origin = inject(API_ORIGIN);
  return origin && request.url.startsWith('/api/')
    ? next(request.clone({ url: origin + request.url }))
    : next(request);
};
