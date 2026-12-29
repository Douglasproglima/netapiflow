import { DOCUMENT, inject, InjectionToken } from '@angular/core';
import { NavigationError } from '@angular/router';

export const LOAD_PAGE = new InjectionToken<(url: string) => void>('LOAD_PAGE', {
  providedIn: 'root',
  factory: () => {
    const document = inject(DOCUMENT);
    return (url) => document.location.assign(url);
  },
});

const FIRST_NAVIGATION_ID = 1;

export function loadTheWholePageWhenAScreenFailsToLoad(error: NavigationError): void {
  if (error.id === FIRST_NAVIGATION_ID) {
    return;
  }

  const target = new URL(error.url.replace(/^\//, ''), inject(DOCUMENT).baseURI).href;
  const loadPage = inject(LOAD_PAGE);
  void theServerDecidesThePage(target).then((decides) => {
    if (decides) {
      loadPage(target);
    }
  });
}

async function theServerDecidesThePage(url: string): Promise<boolean> {
  try {
    const response = await fetch(url, { redirect: 'manual', cache: 'no-store' });
    return (
      response.ok ||
      response.type === 'opaqueredirect' ||
      response.status === 401 ||
      response.status === 403
    );
  } catch {
    return false;
  }
}
