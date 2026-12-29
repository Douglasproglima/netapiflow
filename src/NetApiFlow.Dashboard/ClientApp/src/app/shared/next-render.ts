import { Injector, afterNextRender } from '@angular/core';

export function nextRender(injector: Injector): Promise<void> {
  return new Promise((resolve) => afterNextRender(() => resolve(), { injector }));
}
