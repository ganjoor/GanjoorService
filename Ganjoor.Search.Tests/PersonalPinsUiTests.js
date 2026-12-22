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

toolbarTest().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
