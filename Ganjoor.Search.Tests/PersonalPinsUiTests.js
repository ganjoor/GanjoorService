const assert = require('node:assert/strict');
const {
    localPath, findPinByUrl, availablePinIds, reorderedIds,
    pinSearchTerms, matchesPinSearch
} = require('../GanjooRazor/wwwroot/js/personal-pins.js');

const pins = Object.freeze([
    Object.freeze({ pageId: 10, isAvailable: true, fullUrl: '/hafez' }),
    Object.freeze({ pageId: 20, isAvailable: false }),
    Object.freeze({ pageId: 30, isAvailable: true, fullUrl: '/saadi/golestan' }),
    Object.freeze({ pageId: 40, isAvailable: true, fullUrl: '/hafez/ghazal/sh1' })
]);

assert.deepEqual(availablePinIds(pins), [10, 30, 40]);
assert.deepEqual(reorderedIds(pins, 10, 40), [30, 40, 10]);
assert.deepEqual(reorderedIds(pins, 40, 10), [40, 10, 30]);
assert.deepEqual(reorderedIds(pins, 30, 40), [10, 40, 30]);
assert.equal(reorderedIds(pins, 10, 20), null);
assert.equal(reorderedIds(pins, 20, 10), null);
assert.equal(reorderedIds(pins, 99, 10), null);
assert.equal(reorderedIds(pins, 10, 10), null);
assert.deepEqual(pins.map(pin => pin.pageId), [10, 20, 30, 40]);

assert.equal(findPinByUrl(pins, '/hafez').pageId, 10);
assert.equal(findPinByUrl(pins, '/Hafez/').pageId, 10);
assert.equal(findPinByUrl(pins, '/saadi/golestan').pageId, 30);
assert.equal(findPinByUrl(pins, '/saadi'), undefined);
assert.equal(findPinByUrl(pins, 'https://ganjoor.net/hafez'), undefined);
assert.equal(findPinByUrl(pins, ''), undefined);
assert.equal(findPinByUrl([{ pageId: 3, isAvailable: false,
    fullUrl: '/hafez' }], '/hafez'), undefined);

assert(localPath('/حافظ'));
for (const value of ['//example.com', '/\\example.com', '/\n/example.com',
    'javascript:alert(1)', '', null, undefined])
    assert.equal(localPath(value), false);

console.log('PASS: personal pin order, unavailable slots, URL matching and links');

const searchablePin = {
    isAvailable: true, title: 'غزل شمارهٔ ۱۲',
    fullTitle: 'وحشی بافقی » دیوان اشعار » غزلیات » غزل شمارهٔ ۱۲',
    poetName: 'وحشی بافقی'
};
const matches = query => matchesPinSearch(searchablePin, pinSearchTerms(query));
for (const query of ['وحشی', 'وحشي بافقي', 'غزل 12', 'غزل ١٢',
    'شماره ۱۲', 'دیوان اشعار', 'بافقی ۱۲', '  ', 'غزل شمارهٔ ۱۲'])
    assert(matches(query), 'Expected to match: ' + query);
for (const query of ['سعدی', 'غزل ۱۳', 'وحشی گلستان'])
    assert(!matches(query), 'Expected not to match: ' + query);
assert(matchesPinSearch({ isAvailable: true, title: 'حدائق‌السحر' },
    pinSearchTerms('حدائق السحر')));
assert(matchesPinSearch({ isAvailable: true, title: 'کمال' },
    pinSearchTerms('كمال')));
assert(!matchesPinSearch({ isAvailable: false }, pinSearchTerms('حافظ')));
assert(matchesPinSearch({ isAvailable: false }, pinSearchTerms('')));
console.log('PASS: home pin search by full title, poet, Persian/Arabic variants and digits');

// Exercise the real toolbar controller without installing a browser.
const vm = require('node:vm');
const fs = require('node:fs');
const path = require('node:path');
const source = fs.readFileSync(path.join(__dirname, '..', 'GanjooRazor',
    'wwwroot', 'js', 'personal-pins.js'), 'utf8');

async function toolbarTest() {
    const attrs = new Map([['aria-pressed', 'false']]);
    const control = {
        dataset: { pinPageId: '42', pinTitle: 'غزل' },
        disabled: true,
        closest() { return this; },
        hasAttribute(key) { return key === 'data-pin-page-id'; },
        setAttribute(key, value) { attrs.set(key, value); },
        getAttribute(key) { return attrs.get(key); }
    };
    const handlers = {};
    let accepted = false;
    let pinned = false;
    let calls = [];
    let toast = null;
    const fakeDocument = {
        getElementById(id) {
            return id === 'personal-pins-toast' ? toast : null;
        },
        querySelectorAll(selector) {
            return selector === '[data-pin-page-id]' ? [control] : [];
        },
        querySelector(selector) {
            assert.equal(selector, 'meta[name="csrf-token"]');
            return { content: 'csrf-fixture' };
        },
        addEventListener(name, handler) { handlers[name] = handler; },
        createElement() {
            return {
                setAttribute() {},
                classList: { toggle() {} }
            };
        },
        body: { appendChild(node) { toast = node; } }
    };
    const mockFetch = async (relative, options) => {
        const url = new URL(relative, 'https://ganjoor.test');
        assert.equal(url.pathname, '/personal-pins');
        assert.equal(url.searchParams.get('pageId'), '42');
        assert.equal(options.cache, 'no-store');
        assert.equal(options.credentials, 'same-origin');
        calls.push(options.method);
        if (options.method === 'POST') {
            assert.equal(options.headers['X-CSRF-TOKEN'], 'csrf-fixture');
            const handler = url.searchParams.get('handler');
            assert(['Pin', 'Unpin'].includes(handler));
            pinned = handler === 'Pin';
        }
        return { ok: true, json: async () => options.method === 'GET'
            ? pinned : true };
    };
    vm.runInNewContext(source, {
        document: fakeDocument,
        window: { addEventListener() {}, confirm: () => accepted },
        fetch: mockFetch,
        URLSearchParams,
        setTimeout() {}, clearTimeout() {}
    });

    const flush = () => new Promise(resolve => setImmediate(resolve));
    const click = async () => {
        handlers.click({ target: control, preventDefault() {}, stopPropagation() {} });
        await flush();
    };
    await flush();
    assert.equal(control.disabled, false);
    assert.deepEqual(calls, ['GET']);
    await click();
    assert.equal(attrs.get('aria-pressed'), 'true');
    assert.equal(pinned, true);
    assert.deepEqual(calls, ['GET', 'POST']);
    await click(); // cancellation: no DELETE/POST
    assert.deepEqual(calls, ['GET', 'POST']);
    assert.equal(pinned, true);
    accepted = true;
    await click();
    assert.equal(pinned, false);
    assert.equal(attrs.get('aria-pressed'), 'false');
    assert.deepEqual(calls, ['GET', 'POST', 'POST']);
    console.log('PASS: toolbar status, CSRF, pin and confirmed removal');
}

// Small DOM/event fixture for the actual book builder and pin client.
// Covers the closed spine and expanded cover without needing Chromium.
async function bookSpineTest() {
    function node(tag = 'div') {
        const attrs = new Map();
        const handlers = {};
        const dataKey = key => key.slice(5).replace(/-([a-z])/g,
            (_, letter) => letter.toUpperCase());
        const item = {
            tag, handlers, children: [], dataset: {}, style: {},
            className: '', hidden: false, disabled: false,
            setAttribute(key, value) { attrs.set(key, String(value)); },
            getAttribute(key) {
                if (key.startsWith('data-')) return this.dataset[dataKey(key)];
                if (key === 'id') return this.id;
                return attrs.get(key);
            },
            hasAttribute(key) { return this.getAttribute(key) !== undefined; },
            removeAttribute(key) {
                if (key.startsWith('data-')) delete this.dataset[dataKey(key)];
                if (key === 'id') delete this.id;
                attrs.delete(key);
            },
            appendChild(child) {
                child.parent = this;
                this.children.push(child);
            },
            replaceChildren() { this.children = []; },
            remove() {
                if (!this.parent) return;
                this.parent.children = this.parent.children
                    .filter(child => child !== this);
                delete this.parent;
            },
            cloneNode(deep) {
                const copy = node(this.tag);
                copy.className = this.className;
                copy.dataset = { ...this.dataset };
                copy.style = { ...this.style };
                copy.hidden = this.hidden;
                copy.disabled = this.disabled;
                copy.textContent = this.textContent;
                copy.id = this.id;
                attrs.forEach((value, key) => copy.setAttribute(key, value));
                if (deep) this.children.forEach(child =>
                    copy.appendChild(child.cloneNode(true)));
                return copy;
            },
            contains(other) {
                return this === other || this.children.some(child => child.contains(other));
            },
            addEventListener(key, handler) {
                (handlers[key] ||= []).push(handler);
            },
            scrollIntoView() {},
            focus() {},
            getBoundingClientRect() { return this.bounds; },
            setPointerCapture(id) { this.captured = id; },
            hasPointerCapture(id) { return this.captured === id; },
            releasePointerCapture() { delete this.captured; },
            matches(selector) {
                if (selector.includes(','))
                    return selector.split(',').some(part => this.matches(part.trim()));
                if (selector === this.tag) return true;
                const m = selector.match(/^(\.[\w-]+)?(?:\[([\w-]+)(?:="([^"]*)")?\])?$/);
                if (!m || (!m[1] && !m[2])) return false;
                if (m[1] && !this.classList.contains(m[1].slice(1))) return false;
                if (!m[2]) return true;
                return m[3] === undefined ? this.hasAttribute(m[2])
                    : this.getAttribute(m[2]) === m[3];
            },
            closest(selector) {
                if (this.matches(selector)) return this;
                return this.parent?.closest(selector) || null;
            },
            querySelectorAll(selector) {
                return this.children.flatMap(child =>
                    (child.matches(selector) ? [child] : [])
                        .concat(child.querySelectorAll(selector)));
            },
            querySelector(selector) {
                return this.querySelectorAll(selector)[0] || null;
            }
        };
        item.classList = {
            contains(name) { return item.className.split(' ').includes(name); },
            add(name) {
                if (!this.contains(name)) item.className += ' ' + name;
            },
            remove(name) {
                item.className = item.className.split(' ')
                    .filter(value => value !== name).join(' ');
            },
            toggle(name, force) {
                if (force) this.add(name); else this.remove(name);
            }
        };
        return item;
    }

    const home = node('section');
    const grid = node();
    const errorBox = node();
    errorBox.hidden = true;
    errorBox.appendChild(node('span'));
    errorBox.appendChild(node('button'));
    const body = node('body');
    home.appendChild(grid);
    home.appendChild(errorBox);
    body.appendChild(home);
    const ids = {
        'personal-pins-home': home,
        'personal-pins-grid': grid,
        'personal-pins-error': errorBox,
        's': Object.assign(node('input'), { value: '' }),
        'home-found-poets': node(),
        'home-search-clear': node(),
        'home-popular-poets-row': node(),
        'home-search-hint': node()
    };
    const documentEvents = {};
    const windowEvents = {};
    let hit = null;
    let bookSpine;
    let list = [];
    const mutations = [];
    const book = { id: 21, name: 'گلستان', fullUrl: '/saadi/golestan' };
    const bookPin = {
        pageId: 31, isAvailable: true, displayOrder: 0,
        ganjoorPageType: 2, catType: 1, catId: 21,
        title: book.name, fullUrl: book.fullUrl
    };

    const document = {
        body,
        createElement: node,
        createElementNS: (_, tag) => node(tag),
        createDocumentFragment: () => node(),
        getElementById(id) {
            return ids[id] || body.children.find(child => child.id === id);
        },
        querySelectorAll(selector) {
            return selector === '[data-pin-catalog-url]' && bookSpine
                ? bookSpine.querySelectorAll(selector) : [];
        },
        querySelector: () => ({ content: 'csrf-fixture' }),
        elementFromPoint: () => hit,
        addEventListener(name, handler) { documentEvents[name] = handler; }
    };
    const window = {
        confirm: () => true,
        location: { href: '/' },
        innerHeight: 900,
        scrollBy() {},
        addEventListener(name, handler) { windowEvents[name] = handler; }
    };
    const context = vm.createContext({
        document, window, URLSearchParams, setTimeout() {}, clearTimeout() {},
        requestAnimationFrame: () => 1, cancelAnimationFrame() {},
        fetch: async (relative, options) => {
            const url = new URL(relative, 'https://ganjoor.test');
            if (options.method === 'GET')
                return { ok: true, json: async () => list };
            const handler = url.searchParams.get('handler');
            const fullUrl = url.searchParams.get('fullUrl');
            const pageId = url.searchParams.get('pageId');
            mutations.push({ handler, fullUrl, pageId });
            if (handler === 'Pin' && fullUrl === book.fullUrl)
                list = [bookPin];
            else if (handler === 'Unpin' && pageId === '31')
                list = list.filter(pin => pin.pageId !== 31);
            else if (handler === 'Order') {
                const order = JSON.parse(options.body);
                mutations[mutations.length - 1].order = order;
                list = order.map((id, i) => ({
                    ...list.find(pin => pin.pageId === id), displayOrder: i
                }));
            } else throw new Error('Unexpected request');
            return { ok: true, json: async () => true };
        }
    });
    vm.runInContext(source, context);
    const bk = fs.readFileSync(path.join(__dirname, '..', 'GanjooRazor',
        'wwwroot', 'js', 'bk.js'), 'utf8');
    vm.runInContext(bk.slice(bk.indexOf('function persianizeNumerals('),
        bk.indexOf('var expandedBookSpine = null;')), context);
    vm.runInContext(bk.slice(bk.indexOf('var expandedBookSpine = null;'),
        bk.indexOf('// Called by the "<"/">" handles')), context);

    const flush = () => new Promise(resolve => setImmediate(resolve));
    await flush();
    bookSpine = context.buildBookSpine(book);
    const control = bookSpine.querySelector('[data-pin-catalog-url]');
    assert(control && !control.disabled);
    const glyph = control.children[0];
    assert.equal(glyph.getAttribute('fill'), 'currentColor');
    assert.equal(glyph.getAttribute('stroke'), 'none');
    window.GanjoorPins.decorateBookSpine(bookSpine, book);
    assert.equal(bookSpine.querySelectorAll('[data-pin-catalog-url]').length, 1);

    // Dispatch to the SVG child to exercise the button's bubbling guard
    // even if the click originates below the button itself.
    async function click(target) {
        let stopped = false;
        const event = { target, preventDefault() {},
            stopPropagation() { stopped = true; } };
        for (let item = target; item && !stopped; item = item.parent) {
            for (const handler of item.handlers.click || []) handler(event);
        }
        // Direct spine-button handling must prevent the enclosing book
        // and delegated document handler from seeing the same click.
        // Cover clicks are passed on to the document as in a real browser.
        if (!stopped)
            documentEvents.click(event);
        await flush();
        return stopped;
    }

    assert.equal(await click(control.children[0]), true);
    assert.equal(control.getAttribute('aria-pressed'), 'true');
    assert.equal(bookSpine.classList.contains('expanded'), false);
    await click(control);
    assert.equal(control.getAttribute('aria-pressed'), 'false');

    await click(bookSpine);
    assert.equal(bookSpine.classList.contains('expanded'), true);
    assert.equal(await click(control.children[0]), true);
    assert.equal(control.getAttribute('aria-pressed'), 'true');
    assert.equal(window.location.href, '/');
    assert.equal(bookSpine.classList.contains('expanded'), true);
    await click(control);
    assert.equal(control.getAttribute('aria-pressed'), 'false');
    assert.equal(bookSpine.classList.contains('expanded'), true);
    assert.deepEqual(mutations, [
        { handler: 'Pin', fullUrl: book.fullUrl, pageId: null },
        { handler: 'Unpin', fullUrl: null, pageId: '31' },
        { handler: 'Pin', fullUrl: book.fullUrl, pageId: null },
        { handler: 'Unpin', fullUrl: null, pageId: '31' }
    ]);
    await click(bookSpine);
    assert.equal(window.location.href, book.fullUrl);
    console.log('PASS: collapsed and expanded book use the same pin URL; no navigation on pin clicks');

    // Load two pinned cards, then drive the actual grid pointer handlers.
    list = [bookPin, {
        pageId: 32, isAvailable: true, displayOrder: 1,
        ganjoorPageType: 3, title: 'غزل', fullUrl: '/hafez/ghazal/sh1'
    }];
    mutations.length = 0;
    windowEvents.pageshow({ persisted: true });
    await flush();

    let first = grid.querySelector('[data-pin-id="31"]');
    let second = grid.querySelector('[data-pin-id="32"]');
    let grip = first.querySelector('[data-pin-drag]');
    first.bounds = { left: 300, top: 200, width: 132, height: 118 };
    const preview = () => body.querySelector('.personal-pin-drag-preview');
    const order = () => grid.querySelectorAll('[data-pin-id]')
        .map(card => Number(card.dataset.pinId));

    function pointer(type, clientX, clientY) {
        const event = { target: grip, clientX, clientY, pointerId: 7,
            button: 0, isPrimary: true, preventDefault() {} };
        for (const handler of grid.handlers[type]) handler(event);
    }

    pointer('pointerdown', 310, 210);
    pointer('pointermove', 312, 212);
    assert.equal(preview(), null); // a tap or tiny movement is not a drag
    hit = first;
    pointer('pointermove', 350, 250);
    assert.equal(preview().style.width, '132px');
    assert.equal(preview().style.height, '118px');
    assert.equal(preview().style.transform, 'translate3d(340px, 240px, 0)');
    assert.equal(preview().getAttribute('aria-hidden'), 'true');
    assert(preview().hasAttribute('inert'));
    assert.equal(preview().hasAttribute('data-pin-id'), false);
    assert.equal(preview().querySelector('[data-pin-remove]'), null);
    assert.equal(preview().querySelector('[data-pin-drag]'), null);
    assert(first.classList.contains('is-dragging'));

    hit = second;
    pointer('pointermove', 480, 260);
    assert(second.classList.contains('is-drop-target'));
    assert.equal(preview().style.transform, 'translate3d(470px, 250px, 0)');
    assert.deepEqual(order(), [31, 32]);
    assert.deepEqual(mutations, []);

    // Escape removes both visual states without storing anything.
    documentEvents.keydown({ key: 'Escape', preventDefault() {} });
    assert.equal(preview(), null);
    assert.equal(first.classList.contains('is-dragging'), false);
    assert.equal(second.classList.contains('is-drop-target'), false);
    assert.equal(grip.hasPointerCapture(7), false);
    assert.deepEqual(mutations, []);

    // Cancel a touch-pointer gesture as well.
    pointer('pointerdown', 310, 210);
    pointer('pointermove', 480, 260);
    assert(preview());
    pointer('pointercancel', 480, 260);
    assert.equal(preview(), null);
    assert.deepEqual(mutations, []);

    // A real drop persists only the original IDs in their new order.
    pointer('pointerdown', 310, 210);
    pointer('pointermove', 480, 260);
    pointer('pointerup', 480, 260);
    assert.equal(preview(), null);
    await flush();
    assert.deepEqual(order(), [32, 31]);
    assert.deepEqual(mutations.map(m => m.order), [[32, 31]]);
    console.log('PASS: drag preview follows pointer; Escape/cancel clean up; drop persists order');

    // Typing in the real home-page search callback must cancel a drag,
    // disable both reorder mechanisms, and leave the stored order untouched.
    first = grid.querySelector('[data-pin-id="31"]');
    second = grid.querySelector('[data-pin-id="32"]');
    grip = first.querySelector('[data-pin-drag]');
    first.bounds = { left: 300, top: 200, width: 132, height: 118 };
    hit = second;
    pointer('pointerdown', 310, 210);
    pointer('pointermove', 480, 260);
    assert(preview());
    function type(value) {
        ids.s.value = value;
        context.onHomeSearchInput(value);
    }
    const visible = () => grid.querySelectorAll('[data-pin-id]')
        .filter(card => !card.hidden).map(card => Number(card.dataset.pinId));

    const mutationsBeforeSearch = mutations.length;
    type('گلستان');
    assert.equal(preview(), null);
    assert.equal(grip.disabled, true);
    assert.deepEqual(visible(), [31]);
    assert.deepEqual(order(), [32, 31]);
    assert.equal(first.querySelector('[data-pin-remove]').disabled, false);
    pointer('pointerdown', 310, 210);
    pointer('pointermove', 480, 260);
    pointer('pointerup', 480, 260);
    for (const handler of grid.handlers.keydown)
        handler({ target: grip, key: 'ArrowRight', preventDefault() {} });
    assert.equal(preview(), null);
    assert.equal(mutations.length, mutationsBeforeSearch);
    type('ناموجود');
    assert(home.hidden);
    assert.deepEqual(visible(), []);
    context.clearHomeSearch();
    assert.equal(ids.s.value, '');
    assert.equal(home.hidden, false);
    assert.equal(grip.disabled, false);
    assert.deepEqual(visible(), [32, 31]);
    console.log('PASS: shared search box filters pins and cancels/disables reorder; clear restores order');

    // A user with 100 pins: type before the asynchronous list arrives.
    // The full unfiltered list remains intact; only matching cards are visible.
    list = [
        { ...bookPin, displayOrder: 0, fullTitle: 'سعدی » گلستان' },
        { pageId: 32, isAvailable: true, displayOrder: 1,
            ganjoorPageType: 3, title: 'غزل شمارهٔ ۱',
            fullTitle: 'حافظ » غزلیات » غزل شمارهٔ ۱',
            poetName: 'حافظ', fullUrl: '/hafez/ghazal/sh1' },
        { pageId: 33, isAvailable: true, displayOrder: 2,
            ganjoorPageType: 1, title: 'حافظ', fullTitle: 'حافظ',
            fullUrl: '/hafez' },
        { pageId: 34, isAvailable: false, displayOrder: 3 },
        ...Array.from({ length: 96 }, (_, i) => ({
            pageId: 100 + i, isAvailable: true, displayOrder: i + 4,
            ganjoorPageType: 1, title: 'سخنور ' + i,
            fullUrl: '/poet' + i
        }))
    ];
    windowEvents.pageshow({ persisted: true });
    type('حافظ');
    await flush();
    assert.equal(order().length, 100);
    assert.deepEqual(visible(), [32, 33]);
    assert(grid.querySelector('[data-pin-drag="32"]').disabled);
    assert(grid.querySelector('[data-pin-id="34"]').hidden);
    type('حافظ غزل 1');
    assert.deepEqual(visible(), [32]);
    type('گلستان');
    await click(grid.querySelector('[data-pin-remove="31"]'));
    assert.equal(order().length, 99);
    assert(home.hidden);
    assert.deepEqual(visible(), []);
    context.clearHomeSearch();
    assert.equal(home.hidden, false);
    assert.equal(visible().length, 99);
    assert.deepEqual(visible(), list.map(pin => pin.pageId));
    assert.equal(mutations.filter(m => m.handler === 'Order').length, 1);
    console.log('PASS: 100 pins, asynchronous load, removal while filtered, and order after clear');
}

(async () => {
    await toolbarTest();
    await bookSpineTest();
})().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
