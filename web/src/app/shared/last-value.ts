import { ResourceRef, Signal, linkedSignal } from '@angular/core';

/**
 * The value of the resource, or the one before it while the next loads, so the page does not blink.
 * The one before is only good for the same owner, such as the product of a history.
 */
export function lastValue<T>(
  resource: ResourceRef<T | undefined>,
  owner: () => string = () => '',
): Signal<T | undefined> {
  interface Now {
    value: T | undefined;
    isLoading: boolean;
    owner: string;
  }

  return linkedSignal<Now, T | undefined>({
    source: () => ({
      value: resource.hasValue() ? resource.value() : undefined,
      isLoading: resource.isLoading(),
      owner: owner(),
    }),
    computation: (now, previous) =>
      now.value ??
      (now.isLoading && previous?.source.owner === now.owner ? previous.value : undefined),
  }).asReadonly();
}
