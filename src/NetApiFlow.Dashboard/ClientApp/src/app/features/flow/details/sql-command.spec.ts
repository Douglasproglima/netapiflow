import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { LANGUAGE_STORAGE_KEY, LanguageService } from '../../../core/i18n/language.service';
import { ComponentType, FlowTraceDetail, SpanDetail } from '../../../core/models';
import { parseTraceFile } from '../trace-file';
import { FlowDetailsPanelComponent } from './flow-details-panel.component';
import { TRACE_EXPORTED_BY_0_8_0 } from './trace-exported-by-0.8.0.fixture';

const COMMAND = 'SELECT "o"."Id"\nFROM "Orders" AS "o"';

function exportedTrace(): FlowTraceDetail {
  const parsed = parseTraceFile(TRACE_EXPORTED_BY_0_8_0);
  if (!parsed.ok) {
    throw new Error(parsed.reason);
  }
  return parsed.trace;
}

function detailOf(type: ComponentType, tags: Record<string, string>, spanId = 'one'): SpanDetail {
  return {
    span: { ...exportedTrace().spans[0], spanId, type, tags },
    ancestors: [],
    children: [],
    medianDurationMicros: null,
    deltaFromMedianMicros: null,
  };
}

function stubClipboard(writeText: ((text: string) => Promise<void>) | null): void {
  Object.defineProperty(navigator, 'clipboard', {
    configurable: true,
    value: writeText ? { writeText } : undefined,
  });
}

describe('SQL command in the step details', () => {
  afterEach(() => {
    Reflect.deleteProperty(navigator, 'clipboard');
    localStorage.removeItem(LANGUAGE_STORAGE_KEY);
  });

  async function show(detail: SpanDetail) {
    TestBed.configureTestingModule({
      imports: [FlowDetailsPanelComponent],
      providers: [provideRouter([])],
    });
    TestBed.inject(LanguageService).setLanguage('en');
    const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
    fixture.componentRef.setInput('trace', exportedTrace());
    fixture.componentRef.setInput('slowThresholdMicros', 250_000);
    fixture.componentRef.setInput('selectedSpan', detail);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const text = () => element.querySelector('.sql-command__text');
    const outcome = () => element.querySelector('.sql-command__outcome')?.textContent?.trim();
    const copy = async () => {
      element.querySelector<HTMLButtonElement>('.sql-command__actions button')!.click();
      await fixture.whenStable();
    };
    return { fixture, element, text, outcome, copy };
  }

  it('shows the command of a database step as stored, with its length', async () => {
    const view = await show(detailOf('Database', { sql: COMMAND }));

    expect(view.text()?.textContent).toBe(COMMAND);
    expect(view.element.textContent).toContain(
      `${COMMAND.length} characters. A command longer than the configured limit may show up cut.`,
    );
  });

  it('shows the command of a trace exported by the 0.8.0', async () => {
    const database = exportedTrace().spans.find((span) => span.type === 'Database')!;

    const view = await show(detailOf('Database', database.tags));

    expect(view.text()?.textContent).toContain('FROM "Orders" AS "o"');
  });

  it.each<[string, ComponentType, Record<string, string>]>([
    ['a database step without the tag', 'Database', {}],
    ['a database step with an empty tag', 'Database', { sql: '' }],
    ['a database step with a blank tag', 'Database', { sql: ' \n ' }],
    ['a step of another type with the tag', 'Service', { sql: COMMAND }],
  ])('shows no command section for %s', async (_, type, tags) => {
    const view = await show(detailOf(type, tags));

    expect(view.element.querySelector('app-sql-command')).toBeNull();
  });

  it('never turns markup inside the command into elements', async () => {
    const markup = 'SELECT 1 -- <img src=x onerror=alert(1)><script>x()</script> {{ 7 * 7 }}';

    const view = await show(detailOf('Database', { sql: markup }));

    expect(view.text()?.textContent).toBe(markup);
    expect(view.element.querySelector('img, script')).toBeNull();
  });

  it('copies the stored command and says so', async () => {
    const copied: string[] = [];
    stubClipboard(async (text) => void copied.push(text));
    const view = await show(detailOf('Database', { sql: COMMAND }));

    await view.copy();

    expect(copied).toEqual([COMMAND]);
    expect(view.outcome()).toBe('Command copied.');
  });

  it.each<[string, ((text: string) => Promise<void>) | null]>([
    ['the browser refuses the copy', () => Promise.reject(new Error('denied'))],
    ['the browser has no clipboard', null],
  ])('says the copy failed when %s', async (_, writeText) => {
    stubClipboard(writeText);
    const view = await show(detailOf('Database', { sql: COMMAND }));

    await view.copy();

    expect(view.outcome()).toBe('Could not copy. Select the text and copy it by hand.');
  });

  it('drops the copy notice when another step opens', async () => {
    stubClipboard(async () => undefined);
    const view = await show(detailOf('Database', { sql: COMMAND }));
    await view.copy();

    view.fixture.componentRef.setInput(
      'selectedSpan',
      detailOf('Database', { sql: COMMAND }, 'two'),
    );
    await view.fixture.whenStable();

    expect(view.outcome()).toBe('');
  });
});
