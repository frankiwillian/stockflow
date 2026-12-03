import { ResourceRef, Signal, linkedSignal } from '@angular/core';

/** The value of the resource, or the one before it while the next loads, so the page does not blink. */
export function lastValue<T>(resource: ResourceRef<T | undefined>): Signal<T | undefined> {
  return linkedSignal<T | undefined, T | undefined>({
    source: () => (resource.hasValue() ? resource.value() : undefined),
    computation: (value, previous) => value ?? (resource.isLoading() ? previous?.value : undefined),
  }).asReadonly();
}
