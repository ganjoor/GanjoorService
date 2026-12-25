// Run with: node --test Ganjoor.Search.Tests/CategoryTransferUiTests.js
// A lightweight test of the inline CatTrans script's request/preview
// workflow. Does not require a live API or a browser.
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const { test } = require('node:test');

const source = readFileSync(join(__dirname,
    '../GanjooRazor/Areas/Admin/Pages/CatTrans.cshtml'), 'utf8');
const script = source.match(/<script>([\s\S]*?)<\/script>/)[1]
    .replace('@Model.CatId', '2944').replace('@Model.DestCatId', '700');

function mockElement() {
    return {
        events: {}, dataset: {}, hidden: true, disabled: false, value: '',
        addEventListener(name, callback) { this.events[name] = callback; },
        querySelector() { return { value: 'test-token', disabled: false }; },
        focus() {}, select() {}, removeAttribute(name) { delete this[name]; },
        showModal() { this.open = true; },
        close() { this.open = false; this.events.close?.(); },
        click() { return this.events.click?.(); }
    };
}

function fixture({
    previewFails = false, emptySource = false, confirm = true
} = {}) {
    const elements = new Map();
    const get = id => {
        if (!elements.has(id)) elements.set(id, mockElement());
        return elements.get(id);
    };
    const edit = mockElement();
    edit.dataset = { editSource: '1001', sourceTitle: 'مبدأ',
        existingId: '' };
    const remove = mockElement();
    remove.dataset = { deleteMapping: '7' };
    const requests = [];
    const confirmations = [];
    const finalize = get('finalize-transfer');
    finalize.dataset.emptySource = String(emptySource);
    let submitted = false;
    finalize.submit = () => { submitted = true; };
    let redirect;
    const context = {
        URL, URLSearchParams, JSON, Error,
        document: {
            getElementById: get,
            querySelectorAll: selector => selector === '[data-edit-source]'
                ? [edit] : [remove]
        },
        window: { location: {
            href: 'https://ganjoor.net/Admin/CatTrans?id=2944&empty=1',
            replace: url => { redirect = url; }
        }},
        fetch: async (url, options) => {
            requests.push({ url, fields: Object.fromEntries(options.body) });
            const failure = previewFails && url.includes('PreviewDestination');
            return {
                ok: !failure, redirected: false,
                text: async () => 'شعر مقصد در بخش مقصد انتخاب‌شده نیست.',
                json: async () => ({
                    destPoemId: 2002, destPoemFullTitle: 'مقصد',
                    destPoemFirstVerse: 'مصرع نخست',
                    destPoemFullUrl: '/poet/book/sh2'
                })
            };
        },
        upConfirm: async message => {
            confirmations.push(message);
            return confirm;
        },
        upToast: () => { throw new Error('Unexpected error toast'); }
    };
    vm.runInNewContext(script, context);
    return { get, edit, remove, requests, confirmations,
        submitted: () => submitted, redirect: () => redirect };
}

test('preview then save; preserve category and only-empty filter', async () => {
    const f = fixture();
    f.edit.click();
    assert.equal(f.get('destination-save').disabled, true);
    f.get('destination-target').value = '/poet/book/sh2';
    await f.get('destination-preview').click();
    assert.equal(f.requests.length, 1);
    assert.equal(f.requests[0].fields.target, '/poet/book/sh2');
    assert.equal(f.requests[0].fields.srcPoemId, '1001');
    assert.equal(f.requests[0].fields.destCatId, '700');
    assert.equal(f.requests[0].fields.__RequestVerificationToken, 'test-token');
    assert.equal(f.get('destination-preview-title').textContent, 'مقصد');
    assert.equal(f.get('destination-preview-verse').textContent, 'مصرع نخست');
    assert.equal(f.get('destination-save').disabled, false);
    await f.get('destination-save').click();
    assert.equal(f.requests.length, 2);
    assert.equal(f.requests[1].fields.destPoemId, '2002');
    const url = new URL(f.redirect());
    assert.equal(url.searchParams.get('id'), '2944');
    assert.equal(url.searchParams.get('destCatId'), '700');
    assert.equal(url.searchParams.get('empty'), '1');
});

test('editing the target after a preview invalidates confirmation', async () => {
    const f = fixture();
    f.edit.click();
    f.get('destination-target').value = '2002';
    await f.get('destination-preview').click();
    f.get('destination-target').value = '2003';
    f.get('destination-target').events.input();
    assert.equal(f.get('destination-save').disabled, true);
    await f.get('destination-save').click();
    assert.equal(f.requests.length, 1);
});

test('a failed preview prevents saving', async () => {
    const f = fixture({ previewFails: true });
    f.edit.click();
    f.get('destination-target').value = '2002';
    await f.get('destination-preview').click();
    assert.equal(f.get('destination-save').disabled, true);
    assert.equal(f.get('destination-error').hidden, false);
    await f.get('destination-save').click();
    assert.equal(f.requests.length, 1);
});

test('clearing a destination keeps the source in the list', async () => {
    const f = fixture();
    await f.remove.click();
    assert.equal(f.requests[0].url, '?handler=DeleteDestination');
    assert.equal(f.requests[0].fields.mappingId, '7');
    assert.equal(new URL(f.redirect()).searchParams.get('destCatId'), '700');
});

test('empty category explains redirect before submitting', async () => {
    const f = fixture({ emptySource: true });
    let prevented = false;
    await f.get('finalize-transfer').events.submit({
        preventDefault: () => { prevented = true; }
    });
    assert.equal(prevented, true);
    assert.match(f.confirmations[0], /زیربخش/);
    assert.match(f.confirmations[0], /نشانی/);
    assert.equal(f.submitted(), true);
});

test('canceling empty-category confirmation does not submit', async () => {
    const f = fixture({ emptySource: true, confirm: false });
    await f.get('finalize-transfer').events.submit({ preventDefault() {} });
    assert.equal(f.submitted(), false);
});

test('nonempty category keeps the existing transfer confirmation', async () => {
    const f = fixture();
    await f.get('finalize-transfer').events.submit({ preventDefault() {} });
    assert.match(f.confirmations[0], /اشعار/);
    assert.equal(f.submitted(), true);
});
