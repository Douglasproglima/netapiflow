import { Injectable, computed, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class StorageStatusService {
  private readonly routesWithoutTables = signal<ReadonlySet<string>>(new Set());

  readonly schemaMissing = computed(() => this.routesWithoutTables().size > 0);

  reportMissingSchema(route: string): void {
    this.routesWithoutTables.update((routes) => new Set(routes).add(route));
  }

  reportAnswered(route: string): void {
    this.routesWithoutTables.update((routes) => {
      const remaining = new Set(routes);
      remaining.delete(route);
      return remaining;
    });
  }
}
