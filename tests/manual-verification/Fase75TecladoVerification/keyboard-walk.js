async (page) => {
  const stage = 'depois';
  const outDir = 'tests/manual-verification/Fase75TecladoVerification/';
  const base = 'http://localhost:4871';
  const traceId = '571b83462c505f154553babd02d9923f';
  const combos = [
    { name: 'desktop-escuro', theme: 'dark', width: 1440, height: 900, shoot: true },
    { name: 'desktop-claro', theme: 'light', width: 1440, height: 900, shoot: false },
    { name: '390x844-escuro', theme: 'dark', width: 390, height: 844, shoot: false },
    { name: '390x844-claro', theme: 'light', width: 390, height: 844, shoot: true },
  ];

  const describe = () =>
    page.evaluate(() => {
      const a = document.activeElement;
      if (!a || a === document.body) return 'BODY';
      const label = (a.getAttribute('aria-label') || a.id || a.textContent || '').trim().replace(/\s+/g, ' ').slice(0, 40);
      return a.tagName.toLowerCase() + '.' + String(a.className.baseVal ?? a.className ?? '').split(' ')[0] + ' [' + label + ']';
    });

  const loadPage = async (path, ready) => {
    await page.goto(base + path);
    await page.waitForSelector(ready);
    await page.waitForTimeout(900);
    await page.evaluate(() => document.activeElement && document.activeElement.blur());
  };

  const results = {};
  for (const combo of combos) {
    const r = {};
    await page.emulateMedia({ colorScheme: combo.theme });
    await page.goto(base + '/');
    await page.evaluate((t) => localStorage.setItem('naf-theme', t), combo.theme);
    await page.setViewportSize({ width: combo.width, height: combo.height });

    await loadPage('/history', '.history__results');
    await page.keyboard.press('Tab');
    r.firstTab = {
      focus: await describe(),
      skipLinkOnScreen: await page.evaluate(() => {
        const link = document.querySelector('.app-skip-link');
        if (!link) return false;
        const box = link.getBoundingClientRect();
        return box.top >= 0 && box.bottom > 0 && box.left >= 0;
      }),
    };
    if (combo.shoot) await page.screenshot({ path: outDir + stage + '-pular-para-o-conteudo-' + combo.name + '.png' });

    const statusRadios = '[aria-labelledby="history-status-label"] [role=radio]';
    await page.focus(statusRadios);
    const tabStops = await page.evaluate(
      (selector) => [...document.querySelectorAll(selector)].map((radio) => radio.tabIndex),
      statusRadios,
    );
    await page.keyboard.press('ArrowRight');
    await page.waitForTimeout(400);
    r.statusRadiogroup = {
      tabStops,
      afterArrowRight: await page.evaluate(
        (selector) => [...document.querySelectorAll(selector)].map((radio) => radio.getAttribute('aria-checked')),
        statusRadios,
      ),
      focus: await describe(),
    };
    if (combo.shoot) await page.screenshot({ path: outDir + stage + '-radiogroup-setas-' + combo.name + '.png' });

    await page.evaluate(() => document.activeElement && document.activeElement.blur());
    await page.focus('a.app-rail__item[href="/components"]');
    await page.keyboard.press('Enter');
    await page.waitForTimeout(700);
    r.afterRouteChange = await describe();
    if (combo.shoot) await page.screenshot({ path: outDir + stage + '-foco-no-titulo-' + combo.name + '.png' });

    await loadPage('/?trace=' + traceId, '.flow-graph__node');
    await page.focus('.flow-graph__node');
    await page.keyboard.press('Enter');
    await page.waitForTimeout(700);
    const pressed = () => page.evaluate(() => document.querySelector('.flow-graph__node--selected') !== null);
    r.stepPanel = { selectedAfterEnter: await pressed(), focusAfterEnter: await describe() };
    if (combo.shoot) await page.screenshot({ path: outDir + stage + '-painel-da-etapa-aberto-' + combo.name + '.png' });
    await page.keyboard.press('Escape');
    await page.waitForTimeout(500);
    r.stepPanel.selectedAfterEscape = await pressed();
    r.stepPanel.focusAfterEscape = await describe();

    r.liveRegionInDom = await page.evaluate(() => !!document.querySelector('.cdk-live-announcer-element'));
    results[combo.name] = r;
  }
  return JSON.stringify(results, null, 1);
}
