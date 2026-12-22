const assert = require('node:assert/strict');
const {
    localPath, findPinByUrl, availablePinIds, reorderedIds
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
        const item = {
            tag, handlers, children: [], dataset: {}, style: {},
            className: '', hidden: false, disabled: false,
            setAttribute(key, value) { attrs.set(key, String(value)); },
            getAttribute(key) { return attrs.get(key); },
            hasAttribute(key) {
                return attrs.has(key) ||
                    key === 'data-pin-catalog-url' && !!this.dataset.pinCatalogUrl;
            },
            appendChild(child) {
                child.parent = this;
                this.children.push(child);
            },
            replaceChildren() { this.children = []; },
            addEventListener(key, handler) {
                (handlers[key] ||= []).push(handler);
            },
            scrollIntoView() {},
            matches(selector) {
                if (selector.includes(','))
                    return selector.split(',').some(part => this.matches(part.trim()));
                return selector === this.tag ||
                    selector === '[data-pin-catalog-url]' && !!this.dataset.pinCatalogUrl ||
                    selector === '.spine-cover-title' &&
                        this.classList.contains('spine-cover-title');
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
        'personal-pins-error': errorBox
    };
    const documentEvents = {};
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
        addEventListener(name, handler) { documentEvents[name] = handler; }
    };
    const window = {
        confirm: () => true,
        location: { href: '/' },
        addEventListener() {}
    };
    const context = vm.createContext({
        document, window, URLSearchParams, setTimeout() {}, clearTimeout() {},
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
                list = [];
            else throw new Error('Unexpected request');
            return { ok: true, json: async () => true };
        }
    });
    vm.runInContext(source, context);
    const bk = fs.readFileSync(path.join(__dirname, '..', 'GanjooRazor',
        'wwwroot', 'js', 'bk.js'), 'utf8');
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
}

(async () => {
    await toolbarTest();
    await bookSpineTest();
})().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
