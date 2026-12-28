import { RadioGroupKeyboardDirective } from './shared/radio-group-keyboard.directive';
import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  OnDestroy,
  OnInit,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatButtonModule } from '@angular/material/button';
import { MatMenuModule } from '@angular/material/menu';
import { MatDialog } from '@angular/material/dialog';
import { LiveAnnouncer } from '@angular/cdk/a11y';
import { BreakpointObserver } from '@angular/cdk/layout';
import { auditTime, catchError, filter, map, merge, of, startWith, switchMap } from 'rxjs';
import { AboutDialogComponent } from './features/about/about-dialog.component';
import { TokenGateComponent } from './features/session/token-gate.component';
import { ActionDrawerService } from './core/action-drawer.service';
import { ApiService } from './core/api.service';
import { ConfigService } from './core/config.service';
import { ImportedTraceService } from './core/imported-trace.service';
import { SSE_REFRESH_AUDIT_MS, SseService } from './core/sse.service';
import { SessionGateService } from './core/session-gate.service';
import { StorageStatusService } from './core/storage-status.service';
import { formatDurationMicros } from './shared/duration-format';
import { statusLabelKey } from './shared/status-label';
import { LanguageService } from './core/i18n/language.service';
import { TranslatePipe } from './core/i18n/translate.pipe';
import { SupportedLanguage, TranslationKey } from './core/i18n/translations';
import { ThemeService } from './core/theme.service';
import { environment } from '../environments/environment';

const NARROW_BREAKPOINT = '(max-width: 1023px)';

/**
 * Shell: an 84px icon+label rail, plus a topbar with the current page's title, live-request
 * metadata and the SSE connection chip. Below 1024px the rail is an overlay on top of the
 * content, toggled by the topbar hamburger; at 1024px and up it's always docked open and the
 * hamburger is hidden, since there's nothing left to toggle.
 */
export const ANNOUNCEMENT_WINDOW_MS = 3000;

@Component({
  imports: [
    RadioGroupKeyboardDirective,
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatSidenavModule,
    MatButtonModule,
    MatMenuModule,
    TranslatePipe,
    TokenGateComponent,
  ],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App implements OnInit, OnDestroy {
  private readonly router = inject(Router);
  private readonly breakpointObserver = inject(BreakpointObserver);
  private readonly dialog = inject(MatDialog);
  private readonly api = inject(ApiService);
  private readonly config = inject(ConfigService);
  private readonly sse = inject(SseService);
  private readonly language = inject(LanguageService);
  private readonly theme = inject(ThemeService);
  readonly actionDrawer = inject(ActionDrawerService);
  readonly storageStatus = inject(StorageStatusService);
  readonly sessionGate = inject(SessionGateService);
  private readonly importedTrace = inject(ImportedTraceService);
  private readonly announcer = inject(LiveAnnouncer);

  readonly isDemoMode = environment.isDemoMode;
  readonly version = signal<string | null>(null);
  readonly connectionState = this.sse.state;
  readonly activeLanguage = this.language.language;
  readonly isDarkTheme = this.theme.isDark;

  readonly isNarrow = toSignal(
    this.breakpointObserver.observe(NARROW_BREAKPOINT).pipe(map((state) => state.matches)),
    { initialValue: false },
  );

  readonly sidenavOpened = signal(true);

  // Route `data.title`/`data.subtitle` are translation keys (app.routes.ts), looked up through
  // the `t` pipe in the template, not literal text.
  readonly pageTitle = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      startWith(null),
      map(() => this.currentRouteData()['title'] as TranslationKey | undefined),
    ),
    { initialValue: this.currentRouteData()['title'] as TranslationKey | undefined },
  );

  readonly pageSubtitle = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      startWith(null),
      map(() => this.currentRouteData()['subtitle'] as TranslationKey | undefined),
    ),
    { initialValue: this.currentRouteData()['subtitle'] as TranslationKey | undefined },
  );

  private readonly pageHeading = viewChild<ElementRef<HTMLElement>>('pageHeading');
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private pathShown: string | null = null;

  readonly slowThresholdValue = signal<string | null>(null);
  readonly inProgressCount = signal(0);

  readonly onFlowRoute = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      startWith(null),
      map(() => this.router.url.split('?')[0] === '/'),
    ),
    { initialValue: this.router.url.split('?')[0] === '/' },
  );

  readonly showingImportedTrace = computed(() => this.onFlowRoute() && this.importedTrace.active());

  constructor() {
    this.router.events
      .pipe(
        filter((event): event is NavigationEnd => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe((event) => this.moveTheFocusToTheTitleWhenThePathChanged(event.urlAfterRedirects));

    // Open by default on a wide screen, closed by default below 1024px — but only when crossing
    // the breakpoint, so a manual toggle isn't immediately overridden on the next resize tick.
    effect(() => {
      this.sidenavOpened.set(!this.isNarrow());
    });

    // `lang` follows the active language so assistive tech applies the right pronunciation
    // (guide dashboard-preferences, section 7).
    effect(() => {
      document.documentElement.lang = this.activeLanguage();
    });
  }

  private announceFinishedRequests(): void {
    this.sse.events$
      .pipe(
        filter((event) => event.type === 'TraceCompleted' && event.trace !== undefined),
        auditTime(ANNOUNCEMENT_WINDOW_MS),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((event) => {
        const trace = event.trace!;
        void this.announcer.announce(
          this.language.translate('announce.traceCompleted', {
            method: trace.method,
            route: trace.routeTemplate,
            status: this.language.translate(statusLabelKey(trace.status)),
          }),
        );
      });
  }

  skipToTheContent(event: Event): void {
    event.preventDefault();
    document.getElementById('main-content')?.focus();
  }

  private moveTheFocusToTheTitleWhenThePathChanged(url: string): void {
    const path = url.split(/[?#]/)[0];
    const pathChanged = this.pathShown !== null && path !== this.pathShown;
    this.pathShown = path;
    if (pathChanged) {
      afterNextRender(() => this.pageHeading()?.nativeElement.focus(), {
        injector: this.injector,
      });
    }
  }

  ngOnInit(): void {
    this.sse.connect();
    this.announceFinishedRequests();
    this.config.config$.subscribe((config) => {
      this.slowThresholdValue.set(formatDurationMicros(config.slowThresholdMicros));
      this.version.set(config.version);
    });

    merge(
      of(undefined),
      this.sse.events$.pipe(
        filter((event) => event.type === 'TraceStarted' || event.type === 'TraceCompleted'),
        auditTime(SSE_REFRESH_AUDIT_MS),
      ),
    )
      .pipe(switchMap(() => this.api.getLiveTraces().pipe(catchError(() => of(null)))))
      .subscribe((traces) => {
        if (traces) {
          this.inProgressCount.set(traces.length);
        }
      });
  }

  ngOnDestroy(): void {
    this.sse.disconnect();
  }

  toggleSidenav(): void {
    this.sidenavOpened.update((opened) => !opened);
  }

  closeSidenavIfNarrow(): void {
    if (this.isNarrow()) {
      this.sidenavOpened.set(false);
    }
  }

  openAbout(): void {
    this.dialog.open(AboutDialogComponent, { width: '460px', maxWidth: '90vw' });
  }

  setLanguage(language: SupportedLanguage): void {
    this.language.setLanguage(language);
  }

  toggleTheme(): void {
    this.theme.toggle();
  }

  themeToggleLabel(): TranslationKey {
    return this.isDarkTheme() ? 'theme.toggle.toLight' : 'theme.toggle.toDark';
  }

  private currentRouteData(): Record<string, unknown> {
    let route = this.router.routerState.root;
    while (route.firstChild) {
      route = route.firstChild;
    }

    return route.snapshot.data;
  }
}
