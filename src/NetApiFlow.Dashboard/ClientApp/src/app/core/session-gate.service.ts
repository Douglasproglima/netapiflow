import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class SessionGateService {
  private readonly tokenRequired = signal(false);

  readonly needsToken = this.tokenRequired.asReadonly();

  requireToken(): void {
    this.tokenRequired.set(true);
  }
}
