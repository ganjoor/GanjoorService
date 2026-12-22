// Run with: node --test Ganjoor.Search.Tests/RecentPoemsUiTests.js
const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const source = fs.readFileSync(path.join(__dirname,
    '../GanjooRazor/wwwroot/js/recent-poems.js'), 'utf8');

function element() {
    return {
        hidden: true,
        children: [],
        set textContent(value) {
            this.text = value;
            this.children = [];
        },
        appendChild(child) { this.children.push(child); }
    };
}

function setup(fetch, hasShelf = true) {
    const shelf = element();
    const list = element();
    const listeners = {};
    vm.runInNewContext(source, {
        document: {
            getElementById(id) {
                if (!hasShelf) return null;
                return id === 'recent-poems-home' ? shelf : list;
            },
            createElement: element
        },
        window: {
            addEventListener(name, callback) {
                listeners[name] = callback;
            }
        },
        fetch
    });
    return { shelf, list, listeners };
}

const settle = () => new Promise(resolve => setImmediate(resolve));
const item = id => ({ fullUrl: '/poet/sh' + id, fullTitle: 'شعر ' + id });
const ok = items => ({ ok: true, json: async () => items });

test('only six safe links, correct order, no HTML and no cache', async () => {
    const items = [
        { fullUrl: '//evil.example', fullTitle: 'bad' },
        { fullUrl: '/\\evil.example', fullTitle: 'bad' },
        { fullUrl: '/\tevil.example', fullTitle: 'bad' },
        { fullUrl: '/poet/sh1', fullTitle: '<b>متن</b>' },
        item(1), item(2), item(3), item(4), item(5), item(6), item(7)
    ];
    const { shelf, list } = setup(async (url, options) => {
        assert.equal(url, '/recent-poems');
        assert.equal(options.cache, 'no-store');
        assert.equal(options.credentials, 'same-origin');
        return ok(items);
    });
    await settle();
    assert.equal(shelf.hidden, false);
    assert.deepEqual(list.children.map(row => row.children[0].href),
        [1, 2, 3, 4, 5, 6].map(id => '/poet/sh' + id));
    assert.equal(list.children[0].children[0].text, '<b>متن</b>');
});

test('disabled, anonymous, or failed requests never show a shelf', async () => {
    for (const fetch of [
        async () => ok([]),
        async () => ({ ok: false }),
        async () => { throw new Error('unavailable'); }
    ]) {
        const { shelf, list } = setup(fetch);
        await settle();
        assert.equal(shelf.hidden, true);
        assert.equal(list.children.length, 0);
    }
    let calls = 0;
    setup(async () => { calls++; return ok([]); }, false);
    assert.equal(calls, 0);
});

test('back/forward navigation clears old results and refreshes', async () => {
    let calls = 0;
    const { shelf, list, listeners } = setup(async () =>
        ok(++calls === 1 ? [item(1)] : []));
    await settle();
    assert.equal(shelf.hidden, false);
    listeners.pagehide();
    assert.equal(shelf.hidden, true);
    assert.equal(list.children.length, 0);
    listeners.pageshow({ persisted: true });
    await settle();
    assert.equal(calls, 2);
    assert.equal(shelf.hidden, true);
});

test('late response after leaving the page is ignored', async () => {
    let finish;
    const { shelf, list, listeners } = setup(() =>
        new Promise(resolve => { finish = resolve; }));
    listeners.pagehide();
    finish(ok([item(1)]));
    await settle();
    assert.equal(shelf.hidden, true);
    assert.equal(list.children.length, 0);
});
