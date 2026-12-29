import { Observable, catchError, map, of } from 'rxjs';
import { ApiService } from '../core/api.service';

const SHARE_OF_THE_WINDOW_LEFT_UNCOVERED = 0.05;

export function oldestStoredSince(api: ApiService, from: string): Observable<string | null> {
  return api.getTraces({ from, sort: 'startedAt', order: 'asc', page: 1, pageSize: 1 }).pipe(
    map((page) => page.items[0]?.startedAt ?? null),
    catchError(() => of(null)),
  );
}

export function startOfTheCoveredPart(
  from: string,
  oldestStored: string | null,
  now: number,
): string | null {
  if (oldestStored === null) {
    return null;
  }

  const windowStart = Date.parse(from);
  const uncovered = Date.parse(oldestStored) - windowStart;
  return uncovered > (now - windowStart) * SHARE_OF_THE_WINDOW_LEFT_UNCOVERED ? oldestStored : null;
}
