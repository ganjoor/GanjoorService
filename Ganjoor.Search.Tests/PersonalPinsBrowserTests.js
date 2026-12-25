/*
 * Browser integration test with real UI scripts/styles and a mocked API bridge.
 * Run with: node Ganjoor.Search.Tests/PersonalPinsBrowserTests.js
 * Requires Playwright and Chromium (CHROMIUM_PATH may select an installed binary).
 */
const { chromium } = require('playwright');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const root = path.join(__dirname, '..', 'GanjooRazor', 'wwwroot');

const poet = {
    pageId: 10, displayOrder: 0, isAvailable: true,
    ganjoorPageType: 1, title: 'حافظ', fullTitle: 'حافظ', fullUrl: '/hafez'
};
const book = {
    pageId: 20, displayOrder: 1, isAvailable: true,
    ganjoorPageType: 2, catType: 1, catId: 24, title: 'غزلیات',
    fullTitle: 'حافظ » غزلیات', fullUrl: '/hafez/ghazal', poetName: 'حافظ'
};
const poem = {
    pageId: 30, displayOrder: 2, isAvailable: true,
    ganjoorPageType: 3, title: 'غزل شمارهٔ ۱', poetName: 'حافظ',
    fullUrl: '/hafez/ghazal/sh1'
};
const unavailable = { pageId: 40, displayOrder: 3, isAvailable: false };

function homeHtml(signedIn) {
    return `<!doctype html><html dir="rtl" lang="fa"><head>
      <meta name="viewport" content="width=device-width, initial-scale=1">
      <meta name="csrf-token" content="test-csrf">
      <link rel="stylesheet" href="/css/p8.css">
      <link rel="stylesheet" href="/css/personal-pins.css">
      <script src="/lib/jquery/dist/jquery.min.js"></script>
      <script src="/js/bk.js"></script></head><body>
      <div id="fa"><input id="s" oninput="onHomeSearchInput(this.value)">
      <span id="home-search-clear"></span><div id="home-found-poets" class="spacer"></div>
      <p id="home-search-hint"></p><div id="main"><div id="guides">
      ${signedIn ? `<section id="personal-pins-home" data-image-root="" hidden>
        <div class="century" id="personal-pins-title">سنجاق‌شده‌های من</div>
        <div id="personal-pins-grid" class="personal-pins-grid"></div>
        <div id="personal-pins-error" class="personal-pins-error" hidden>
        <span></span><button type="button" data-pins-retry>تلاش دوباره</button></div>
        </section>` : ''}
      <div id="home-popular-poets-row"><div class="century">سخنوران پرمخاطب</div>
      <div class="spacer"><div class="poet" data-value="حافظ"><a href="/hafez"></a>
      <div class="caption"><a href="/hafez">حافظ</a></div></div></div></div>
      <div id="real-centuries"><div class="spacer"><div class="poet" data-value="حافظ">
      <a href="/hafez"></a><div class="caption"><a href="/hafez">حافظ</a></div></div></div></div>
      <div id="books-shelf-outer"><div id="books-shelf-wrap"><div id="books-shelf"></div></div></div>
      </div></div></div>
      ${signedIn ? '<script src="/js/personal-pins.js"></script>' : ''}
      <script>initHomeBooksShelf();</script></body></html>`;
}

function pageHtml(pin) {
    // Use the real Razor button markup so regressions in size/position
    // are not hidden by a simplified test-only button.
    const partial = fs.readFileSync(path.join(__dirname, '..', 'GanjooRazor',
        'Pages', 'Partials', 'GanjoorPage', '_InlinePageUtilsPartial.cshtml'),
    'utf8');
    const markup = partial.match(
        /<button[^>]*personal-pin-toolbar[\s\S]*?<\/button>/)[0]
        .replace('@Model.GanjoorPage.Id', String(pin.pageId))
        .replace('@Model.GanjoorPage.Title', pin.title);
    return `<!doctype html><html dir="rtl"><head>
      <meta name="csrf-token" content="test-csrf">
      <link rel="stylesheet" href="/css/p8.css">
      <link rel="stylesheet" href="/css/personal-pins.css">
      <script src="/js/personal-pins.js" defer></script></head><body>
      <div id="utils-navbar"><div class="clear-both utilbar">
        <a role="button" class="cursor-pointer" title="ویرایش">
          <div class="circled-number">
            <svg class="noindent-info-button" width="24" height="24"
              viewBox="0 0 24 24"><path d="M3 17h4v4H3z"/></svg>
          </div>
        </a>
        ${markup}
        <a role="button" class="cursor-pointer" title="قبلی">
          <div class="circled-number">
            <svg class="noindent-info-button" width="24" height="24"
              viewBox="0 0 24 24"><path d="M3 17h4v4H3z"/></svg>
          </div>
        </a>
      </div></div></body></html>`;
}

async function assertToolbarSize(page) {
    const geometry = await page.locator('.utilbar').evaluate(bar => {
        const pin = bar.querySelector('.personal-pin-toolbar');
        const other = bar.querySelector('a .circled-number');
        const measure = el => {
            const rect = el.getBoundingClientRect();
            const icon = el.querySelector('svg').getBoundingClientRect();
            return { width: rect.width, height: rect.height, top: rect.top,
                iconWidth: icon.width, iconHeight: icon.height };
        };
        return { pin: measure(pin), other: measure(other) };
    });
    for (const key of ['width', 'height', 'iconWidth', 'iconHeight', 'top']) {
        assert(Math.abs(geometry.pin[key] - geometry.other[key]) <= 1,
            `Toolbar ${key}: ${JSON.stringify(geometry)}`);
    }
}

async function fixture(page, initialPins, signedIn = true) {
    let list = initialPins.map(pin => ({ ...pin }));
    let failReorder = false;
    const calls = [];
    await page.route('http://ganjoor.test/**', async route => {
        const req = route.request();
        const url = new URL(req.url());
        const json = (body, status = 200) =>
            route.fulfill({ json: body, status });

        if (url.pathname === '/personal-pins') {
            const handler = url.searchParams.get('handler');
            const id = Number(url.searchParams.get('pageId'));
            const fullUrl = url.searchParams.get('fullUrl');
            calls.push({ method: req.method(), handler, id, fullUrl,
                body: req.postData() });
            if (req.method() === 'GET') {
                return json(id ? list.some(pin => pin.pageId === id) : list);
            }
            assert.equal(req.headers()['x-csrf-token'], 'test-csrf');
            if (handler === 'Pin') {
                const pin = [poet, book, poem].find(p =>
                    p.pageId === id || p.fullUrl === fullUrl);
                assert(pin);
                if (!list.some(p => p.pageId === pin.pageId))
                    list.unshift({ ...pin });
            } else if (handler === 'Unpin') {
                list = list.filter(p => p.pageId !== id);
            } else if (handler === 'Order') {
                const ids = req.postDataJSON();
                assert.deepEqual([...ids].sort(),
                    list.filter(p => p.isAvailable).map(p => p.pageId).sort());
                if (failReorder) {
                    failReorder = false;
                    return json('فهرست تغییر کرده است.', 400);
                }
                const order = ids.map(id => list.find(p => p.pageId === id));
                list = list.map(p => p.isAvailable ? order.shift() : p);
            }
            list = list.map((p, index) => ({ ...p, displayOrder: index }));
            return json(true);
        }
        if (url.pathname === '/' && url.searchParams.get('Handler') === 'BookCatalog')
            return json([{ id: book.catId, name: book.title,
                poetName: book.poetName, fullUrl: book.fullUrl }]);
        if (url.pathname === '/')
            return route.fulfill({ contentType: 'text/html', body: homeHtml(signedIn) });
        if (url.pathname === poem.fullUrl || url.pathname === book.fullUrl)
            return route.fulfill({ contentType: 'text/html',
                body: pageHtml(url.pathname === poem.fullUrl ? poem : book) });

        const file = path.join(root, url.pathname);
        if (fs.existsSync(file) && fs.statSync(file).isFile())
            return route.fulfill({ path: file });
        return route.fulfill({ status: 404, body: '' });
    });
    return { calls, list: () => list, failNextReorder: () => { failReorder = true; } };
}

async function waitReady(page) {
    await page.locator('#real-centuries [data-pin-catalog-url]:not([hidden]):not(:disabled)')
        .waitFor({ state: 'visible' });
}

async function waitOrder(page, expected) {
    await page.waitForFunction(ids => {
        const cards = [...document.querySelectorAll('.personal-pin-card')];
        return document.querySelector('#personal-pins-grid')
            .getAttribute('aria-busy') === 'false' &&
            JSON.stringify(cards.map(c => Number(c.dataset.pinId))) ===
                JSON.stringify(ids);
    }, expected);
}

async function assertDragPreview(page, pointer, offset, targetId) {
    const preview = page.locator('.personal-pin-drag-preview');
    await preview.waitFor();
    assert.equal(await preview.getAttribute('aria-hidden'), 'true');
    assert(await preview.evaluate(el => el.hasAttribute('inert')));
    assert.equal(await preview.evaluate(el =>
        getComputedStyle(el).pointerEvents), 'none');
    assert.equal(await preview.locator('[data-pin-drag], [data-pin-remove]').count(), 0);
    const rect = await preview.boundingBox();
    assert(Math.abs(rect.x - (pointer.x - offset.x)) <= 1);
    assert(Math.abs(rect.y - (pointer.y - offset.y)) <= 1);
    assert(await page.locator(`[data-pin-id="${targetId}"]`)
        .evaluate(el => el.classList.contains('is-drop-target')));
}

async function mouseDrag(page, sourceId, targetId, cancel = false) {
    const source = page.locator(`[data-pin-drag="${sourceId}"]`);
    const sourceCard = page.locator(`[data-pin-id="${sourceId}"]`);
    const target = page.locator(`[data-pin-id="${targetId}"]`);
    await source.scrollIntoViewIfNeeded();
    const a = await source.boundingBox();
    const card = await sourceCard.boundingBox();
    const b = await target.boundingBox();
    const start = { x: a.x + a.width / 2, y: a.y + a.height / 2 };
    const end = { x: b.x + b.width / 2, y: b.y + b.height / 2 };
    const offset = { x: start.x - card.x, y: start.y - card.y };
    await page.mouse.move(start.x, start.y);
    await page.mouse.down();
    assert.equal(await page.locator('.personal-pin-drag-preview').count(), 0);
    await page.mouse.move(end.x, end.y, { steps: 12 });
    await assertDragPreview(page, end, offset, targetId);
    if (cancel) await page.keyboard.press('Escape');
    await page.mouse.up();
    await page.locator('.personal-pin-drag-preview').waitFor({ state: 'detached' });
    assert.equal(await page.locator('.is-dragging, .is-drop-target').count(), 0);
}

async function testHome(browser) {
    const page = await browser.newPage({ viewport: { width: 900, height: 900 } });
    const data = await fixture(page, []);
    await page.goto('http://ganjoor.test/');
    await waitReady(page);
    assert(await page.locator('#personal-pins-home').isHidden());

    await page.locator('#home-popular-poets-row [data-pin-catalog-url]').click();
    await waitOrder(page, [10]);
    assert.equal(data.calls.find(c => c.handler === 'Pin').fullUrl, '/hafez');
    assert.equal(await page.locator('#real-centuries [data-pin-catalog-url]')
        .getAttribute('aria-pressed'), 'true');

    // Search result clones retain functional controls, including books.
    await page.locator('#s').fill('غزلیات');
    assert(await page.locator('#personal-pins-home').isHidden());
    const result = page.locator('#home-found-poets [data-pin-catalog-url]');
    await result.click();
    await waitOrder(page, [20, 10]);
    assert(await page.locator('[data-pin-id="20"]').isVisible());
    assert(await page.locator('[data-pin-id="10"]').isHidden());
    assert(await page.locator('[data-pin-drag="20"]').isDisabled());
    assert(await page.locator('[data-pin-remove="20"]').isEnabled());
    assert.equal(await page.locator('[data-pin-id="10"]').evaluate(el =>
        getComputedStyle(el).display), 'none');
    assert.equal(await page.locator('.book-spine [data-pin-catalog-url]')
        .getAttribute('aria-pressed'), 'true');
    assert.equal(new URL(page.url()).pathname, '/');
    await page.locator('#s').fill('حافظ');
    assert(await page.locator('[data-pin-id="20"]').isVisible());
    assert(await page.locator('[data-pin-id="10"]').isVisible());
    assert(await page.locator('[data-pin-drag="10"]').isDisabled());
    await page.locator('#s').fill('ناموجود');
    assert(await page.locator('#personal-pins-home').isHidden());
    await page.locator('#s').fill('');
    assert(await page.locator('[data-pin-id="20"]').isVisible());
    assert(await page.locator('[data-pin-id="10"]').isVisible());
    assert(await page.locator('[data-pin-drag="20"]').isEnabled());
    await waitOrder(page, [20, 10]);

    // Removing a pin requires confirmation.
    page.once('dialog', dialog => dialog.dismiss());
    await page.locator('[data-pin-remove="20"]').click();
    assert.equal(data.calls.filter(c => c.handler === 'Unpin').length, 0);
    page.once('dialog', dialog => dialog.accept());
    await page.locator('.book-spine [data-pin-catalog-url]').click();
    await waitOrder(page, [10]);
    assert.equal(new URL(page.url()).pathname, '/');
    assert.equal(await page.locator('.book-spine.expanded').count(), 0);

    await page.locator('.book-spine [data-pin-catalog-url]').click();
    await waitOrder(page, [20, 10]);

    // The expanded cover uses the exact same pin button and URL,
    // with no click bubbling into navigation or collapse.
    const spine = page.locator('.book-spine');
    await spine.click({ position: { x: 28, y: 120 } });
    await page.locator('.book-spine.expanded').waitFor();
    assert.equal(await spine.locator('[data-pin-catalog-url]').count(), 1);
    page.once('dialog', dialog => dialog.accept());
    await spine.locator('[data-pin-catalog-url]').click();
    await waitOrder(page, [10]);
    assert.equal(await page.locator('.book-spine.expanded').count(), 1);
    await spine.locator('[data-pin-catalog-url]').click();
    await waitOrder(page, [20, 10]);
    assert.equal(new URL(page.url()).pathname, '/');
    assert.equal(await spine.locator('[data-pin-catalog-url]')
        .getAttribute('data-pin-catalog-url'), book.fullUrl);
    assert.equal(await spine.evaluate(el =>
        getComputedStyle(el).transform), 'none');
    assert.equal(await spine.locator('[data-pin-catalog-url] svg')
        .evaluate(el => el.getBoundingClientRect().width), 24);

    // Following the expanded cover opens the book's real page, where
    // the same stored pin is addressed by GanjoorPage.Id.
    await spine.click({ position: { x: 80, y: 125 } });
    await page.waitForURL('http://ganjoor.test' + book.fullUrl);
    const bookToolbar = page.locator('[data-pin-page-id]');
    await page.waitForFunction(() => document.querySelector('[data-pin-page-id]')
        .getAttribute('aria-pressed') === 'true');
    await assertToolbarSize(page);
    page.once('dialog', dialog => dialog.accept());
    await bookToolbar.click();
    await page.waitForFunction(() => document.querySelector('[data-pin-page-id]')
        .getAttribute('aria-pressed') === 'false');
    await bookToolbar.click();
    await page.waitForFunction(() => document.querySelector('[data-pin-page-id]')
        .getAttribute('aria-pressed') === 'true');
    await page.goto('http://ganjoor.test/');
    await waitOrder(page, [20, 10]);
    const beforeDrag = data.calls.filter(c => c.handler === 'Order').length;
    await mouseDrag(page, 10, 20, true);
    await waitOrder(page, [20, 10]);
    assert.equal(data.calls.filter(c => c.handler === 'Order').length, beforeDrag);
    await mouseDrag(page, 10, 20);
    await waitOrder(page, [10, 20]);

    // RTL keyboard reorder; right moves earlier, left moves later.
    await page.locator('[data-pin-drag="10"]').press('ArrowLeft');
    await waitOrder(page, [20, 10]);
    assert.equal(await page.locator('[data-pin-drag="10"]').evaluate(el =>
        el === document.activeElement), true);
    data.failNextReorder();
    await page.locator('[data-pin-drag="10"]').press('ArrowRight');
    await page.waitForFunction(() => document.getElementById('personal-pins-toast')
        ?.classList.contains('is-error'));
    await waitOrder(page, [20, 10]);

    await page.goto('http://ganjoor.test' + poem.fullUrl);
    const toolbar = page.locator('[data-pin-page-id]');
    await assertToolbarSize(page);
    await toolbar.click();
    await page.waitForFunction(() => document.querySelector('[data-pin-page-id]')
        .getAttribute('aria-pressed') === 'true');
    assert(data.list().some(p => p.pageId === 30));
    await page.goto('http://ganjoor.test/');
    await waitOrder(page, [30, 20, 10]);
    await page.close();
}

async function testTouch(browser) {
    const page = await browser.newPage({
        viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true
    });
    const data = await fixture(page, [poet, book, poem, unavailable]);
    await page.goto('http://ganjoor.test/');
    await waitOrder(page, [10, 20, 30, 40]);
    assert.equal(await page.locator('[data-pin-id="40"] a').count(), 0);
    assert.equal(await page.locator('[data-pin-id="40"] [data-pin-drag]').count(), 0);

    const a = await page.locator('[data-pin-drag="10"]').boundingBox();
    const sourceCard = await page.locator('[data-pin-id="10"]').boundingBox();
    const b = await page.locator('[data-pin-id="30"]').boundingBox();
    const client = await page.context().newCDPSession(page);
    const start = { x: a.x + a.width / 2, y: a.y + a.height / 2 };
    const end = { x: b.x + b.width / 2, y: b.y + b.height / 2 };
    await client.send('Input.dispatchTouchEvent', {
        type: 'touchStart', touchPoints: [start]
    });
    for (let i = 1; i <= 8; i++) {
        const point = { x: start.x + (end.x - start.x) * i / 8,
            y: start.y + (end.y - start.y) * i / 8 };
        await client.send('Input.dispatchTouchEvent', {
            type: 'touchMove', touchPoints: [point]
        });
    }
    await assertDragPreview(page, end, {
        x: start.x - sourceCard.x, y: start.y - sourceCard.y
    }, 30);
    await client.send('Input.dispatchTouchEvent', {
        type: 'touchEnd', touchPoints: []
    });
    await page.locator('.personal-pin-drag-preview').waitFor({ state: 'detached' });
    await waitOrder(page, [20, 30, 10, 40]);
    assert.deepEqual(JSON.parse(data.calls.find(c => c.handler === 'Order').body),
        [20, 30, 10]);
    assert(await page.evaluate(() =>
        document.documentElement.scrollWidth <= window.innerWidth));
    page.once('dialog', dialog => dialog.accept());
    await page.locator('[data-pin-remove="40"]').tap();
    await waitOrder(page, [20, 30, 10]);
    await page.close();
}

async function testAnonymous(browser) {
    const page = await browser.newPage();
    const data = await fixture(page, [], false);
    await page.goto('http://ganjoor.test/');
    await page.locator('.book-spine').waitFor();
    assert.equal(await page.locator('#personal-pins-home').count(), 0);
    assert.equal(await page.locator('[data-pin-catalog-url]').count(), 0);
    assert.equal(data.calls.length, 0);
    await page.close();
}

(async () => {
    const browser = await chromium.launch({
        executablePath: process.env.CHROMIUM_PATH || undefined,
        args: ['--no-sandbox']
    });
    try {
        await testHome(browser);
        console.log('PASS desktop: pin, collapsed/expanded book, book and poem toolbars, alignment, drag, keyboard, retry');
        await testTouch(browser);
        console.log('PASS mobile: touch reorder, unavailable pin, no overflow');
        await testAnonymous(browser);
        console.log('PASS anonymous: no pin UI or requests');
    } finally {
        await browser.close();
    }
})().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
