import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, Routes } from '@angular/router';
import { routes } from './app.routes';

@Component({ template: '' })
class EmptyPageComponent {}

const routesThatDoNotLoadThePages: Routes = routes.map((route) =>
  route.loadComponent ? { ...route, loadComponent: () => EmptyPageComponent } : route,
);

describe('routes', () => {
  it('falls back to the root route for a URL that matches nothing declared', async () => {
    TestBed.configureTestingModule({
      providers: [provideRouter(routesThatDoNotLoadThePages)],
    });
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/this-route-does-not-exist');

    expect(router.url).toBe('/');
  });
});
