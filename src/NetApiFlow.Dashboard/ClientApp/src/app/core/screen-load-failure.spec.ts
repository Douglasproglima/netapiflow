import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, withNavigationErrorHandler } from '@angular/router';
import { LOAD_PAGE, loadTheWholePageWhenAScreenFailsToLoad } from './screen-load-failure';

@Component({ template: '' })
class ScreenComponent {}

describe('a screen that fails to load', () => {
  const loadPage = vi.fn();
  const serverAnswers = vi.fn();
  let base: HTMLBaseElement;

  beforeEach(() => {
    base = document.createElement('base');
    base.href = '/loja/flow/';
    document.head.appendChild(base);
    loadPage.mockReset();
    serverAnswers.mockReset().mockResolvedValue({ ok: true, status: 200, type: 'basic' });
    vi.stubGlobal('fetch', serverAnswers);
    TestBed.configureTestingModule({
      providers: [
        { provide: LOAD_PAGE, useValue: loadPage },
        provideRouter(
          [
            { path: '', component: ScreenComponent },
            { path: 'history', loadComponent: () => Promise.reject(new Error('no screen')) },
          ],
          withNavigationErrorHandler(loadTheWholePageWhenAScreenFailsToLoad),
        ),
      ],
    });
  });

  afterEach(() => {
    base.remove();
    vi.unstubAllGlobals();
  });

  async function openTheFailingScreen(afterAnotherScreen: boolean): Promise<void> {
    const router = TestBed.inject(Router);
    if (afterAnotherScreen) {
      await router.navigateByUrl('/');
    }

    await router.navigateByUrl('/history?trace=abc').catch(() => undefined);
    await new Promise((resolve) => setTimeout(resolve));
  }

  it('loads the whole destination, with the base path and the query', async () => {
    await openTheFailingScreen(true);

    expect(loadPage).toHaveBeenCalledExactlyOnceWith(
      new URL('/loja/flow/history?trace=abc', document.baseURI).href,
    );
  });

  it.each([
    {
      answer: 'a redirect to the login page',
      response: { ok: false, status: 0, type: 'opaqueredirect' },
    },
    { answer: 'a 401', response: { ok: false, status: 401, type: 'basic' } },
    { answer: 'a 403', response: { ok: false, status: 403, type: 'basic' } },
  ])('leaves the decision to the server after $answer', async ({ response }) => {
    serverAnswers.mockResolvedValue(response);

    await openTheFailingScreen(true);

    expect(loadPage).toHaveBeenCalledOnce();
  });

  it('does not load anything when it is the first navigation of the page', async () => {
    await openTheFailingScreen(false);

    expect(loadPage).not.toHaveBeenCalled();
  });

  it.each([404, 502, 503])('keeps the page when the server answers %i', async (status) => {
    serverAnswers.mockResolvedValue({ ok: false, status, type: 'basic' });

    await openTheFailingScreen(true);

    expect(loadPage).not.toHaveBeenCalled();
  });

  it('keeps the page when the server does not answer', async () => {
    serverAnswers.mockRejectedValue(new TypeError('Failed to fetch'));

    await openTheFailingScreen(true);

    expect(loadPage).not.toHaveBeenCalled();
  });
});
