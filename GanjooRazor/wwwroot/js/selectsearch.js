// A searchable replacement for the long poet / category drop-downs of the search box
// (#author and #cat in #searchform and #searchhorm). The <select> itself stays in the page
// (layout, form submission and onchange handlers are untouched); only its pop-up list is replaced
// by a panel with a filter box. Short lists (fewer than MIN_OPTIONS items) keep the native pop-up.
(function () {
    'use strict';

    var MIN_OPTIONS = 8;
    var panel = null, input = null, list = null, current = null, items = [], active = -1;

    function normalize(s) {
        return (s || '')
            .replace(/[ً-ٰٟـ]/g, '')   // harakat, small hamza (ezafe), tatweel
            .replace(/[‌‏‎]/g, ' ')          // ZWNJ and direction marks
            .replace(/[يى]/g, 'ی').replace(/ك/g, 'ک').replace(/ۀ/g, 'ه').replace(/ة/g, 'ه')
            .replace(/[آأإٱ]/g, 'ا')
            .replace(/[۰-۹]/g, function (c) { return String(c.charCodeAt(0) - 0x06F0); })
            .replace(/[٠-٩]/g, function (c) { return String(c.charCodeAt(0) - 0x0660); })
            .replace(/\s+/g, ' ')
            .trim()
            .toLowerCase();
    }

    function close() {
        if (!panel) return;
        panel.style.display = 'none';
        current = null;
    }

    function build() {
        panel = document.createElement('div');
        panel.className = 'ss-panel';
        panel.dir = 'rtl';
        input = document.createElement('input');
        input.type = 'text';
        input.className = 'ss-filter';
        input.placeholder = 'جستجو در فهرست…';
        input.autocomplete = 'off';
        list = document.createElement('div');
        list.className = 'ss-list';
        panel.appendChild(input);
        panel.appendChild(list);
        document.body.appendChild(panel);

        input.addEventListener('input', function () { active = 0; render(); });
        input.addEventListener('keydown', function (e) {
            if (e.key === 'ArrowDown') { move(1); e.preventDefault(); }
            else if (e.key === 'ArrowUp') { move(-1); e.preventDefault(); }
            else if (e.key === 'Enter') {
                e.preventDefault();      // never submit the search form from here
                var shown = visible();
                if (active >= 0 && shown[active]) choose(shown[active]);
                else if (shown.length === 1) choose(shown[0]);
            }
            else if (e.key === 'Escape') {
                var sel = current;
                close();
                if (sel) sel.focus();
                e.preventDefault();
            }
            else if (e.key === 'Tab') close();
        });
        list.addEventListener('mousedown', function (e) {
            e.preventDefault();
            var el = e.target.closest('.ss-item');
            if (el) choose(items[parseInt(el.getAttribute('data-i'), 10)]);
        });
        document.addEventListener('mousedown', function (e) {
            if (panel.style.display === 'none') return;
            if (panel.contains(e.target) || e.target === current) return;
            close();
        }, true);
        window.addEventListener('resize', close);
    }

    function visible() {
        return items.filter(function (it) { return !it.hidden; });
    }

    function render() {
        var tokens = normalize(input.value).split(' ').filter(Boolean);
        var html = [];
        var shownIndex = 0;
        items.forEach(function (it, i) {
            it.hidden = !tokens.every(function (t) { return it.norm.indexOf(t) >= 0; });
            if (it.hidden) return;
            var cls = 'ss-item' + (it.selected ? ' ss-selected' : '') + (shownIndex === active ? ' ss-active' : '');
            html.push('<div class="' + cls + '" data-i="' + i + '"></div>');
            shownIndex++;
        });
        list.innerHTML = html.join('') || '<div class="ss-empty">موردی پیدا نشد</div>';
        var nodes = list.querySelectorAll('.ss-item');
        var k = 0;
        items.forEach(function (it) {
            if (!it.hidden && nodes[k]) { nodes[k].textContent = it.text; k++; }
        });
    }

    function move(delta) {
        var shown = visible();
        if (shown.length === 0) return;
        active = Math.max(0, Math.min(shown.length - 1, active + delta));
        var nodes = list.querySelectorAll('.ss-item');
        for (var i = 0; i < nodes.length; i++)
            nodes[i].classList.toggle('ss-active', i === active);
        if (nodes[active] && nodes[active].scrollIntoView)
            nodes[active].scrollIntoView({ block: 'nearest' });
    }

    function choose(it) {
        var sel = current;
        close();
        if (!sel || !it) return;
        if (sel.value !== it.value) {
            sel.value = it.value;
            sel.dispatchEvent(new Event('change', { bubbles: true }));
        }
        sel.focus();
    }

    function open(sel) {
        if (sel.options.length < MIN_OPTIONS) return false;
        if (!panel) build();
        current = sel;
        items = Array.prototype.map.call(sel.options, function (o) {
            return { value: o.value, text: o.text, norm: normalize(o.text), selected: o.selected, hidden: false };
        });
        input.value = '';
        active = Math.max(0, items.findIndex(function (it) { return it.selected; }));
        render();

        var rect = sel.getBoundingClientRect();
        var width = Math.max(rect.width, 220);
        var left = rect.left + window.pageXOffset;
        if (rect.left + width > document.documentElement.clientWidth)
            left = Math.max(0, document.documentElement.clientWidth - width - 4) + window.pageXOffset;
        panel.style.width = width + 'px';
        panel.style.left = left + 'px';
        panel.style.top = (rect.bottom + window.pageYOffset + 2) + 'px';
        panel.style.display = 'block';
        var selectedNode = list.querySelector('.ss-selected');
        if (selectedNode && selectedNode.scrollIntoView) selectedNode.scrollIntoView({ block: 'center' });
        input.focus({ preventScroll: true });
        return true;
    }

    function enhance(sel) {
        if (sel.getAttribute('data-ss') === '1') return;
        sel.setAttribute('data-ss', '1');
        sel.addEventListener('mousedown', function (e) {
            if (e.button !== 0) return;
            if (sel.options.length < MIN_OPTIONS) return;
            e.preventDefault();
            if (panel && panel.style.display === 'block' && current === sel) { close(); return; }
            open(sel);
        });
        sel.addEventListener('keydown', function (e) {
            if (e.key === 'Enter' || e.key === ' ' || e.key === 'F4' || (e.altKey && e.key === 'ArrowDown')) {
                if (sel.options.length >= MIN_OPTIONS) {
                    e.preventDefault();
                    open(sel);
                }
            }
        });
    }

    // Mobile uses a real button over the native select, not intercepted touch events.
    // The select remains visible and participates in layout and form submission.
    var mobileDialog, mobileFilter, mobileList, mobileTitle, mobileClose, mobileSelect, mobileTrigger;

    function buildMobile() {
        var style = document.createElement('style');
        style.textContent = `
.ss-touch-wrap { position:relative; display:flex; flex:1 1 120px; min-width:0; max-width:220px; }
.ss-touch-wrap > select { width:100% !important; max-width:none !important; flex:1 1 auto !important; }
@media (min-width:641px) { .ss-touch-wrap { flex:0 1 200px; } }
@media (max-width:640px) { .ss-touch-wrap { flex:1 1 100%; max-width:none; } }
.ss-touch-trigger { position:absolute; inset:0; width:100%; height:100%; opacity:0; cursor:pointer; padding:0; border:0; margin:0; }
.ss-touch-wrap:focus-within { outline:2px solid var(--accent-border); outline-offset:-2px; }
.ss-mobile-dialog { box-sizing:border-box; width:calc(100% - 24px); max-width:480px; max-height:85vh; max-height:85dvh; padding:12px; border:1px solid var(--accent-border); border-radius:12px; background:var(--card-paper); color:var(--ink-black); font-family:Vazirmatn,sans-serif; margin:auto; overflow:hidden; }
.ss-mobile-dialog[open] { display:flex; flex-direction:column; gap:8px; }
.ss-mobile-dialog::backdrop { background:rgba(0,0,0,.45); }
.ss-mobile-head { display:flex; align-items:center; justify-content:space-between; gap:8px; }
.ss-mobile-dialog button { font:inherit; color:inherit; background:transparent; border:0; cursor:pointer; }
.ss-mobile-close { min-width:44px; min-height:44px; font-size:24px !important; }
.ss-mobile-filter { box-sizing:border-box; width:100%; min-height:44px; flex:none; padding:8px; font:inherit; font-size:16px; color:var(--ink-black); background:var(--card-paper); border:1px solid var(--accent-border); border-radius:8px; }
.ss-mobile-list { min-height:0; overflow-y:auto; overscroll-behavior:contain; }
.ss-mobile-dialog .ss-mobile-item { display:block; width:100%; min-height:44px; text-align:right; padding:10px 8px; border-bottom:1px solid var(--accent-border); }
.ss-mobile-dialog .ss-mobile-item[aria-current=true] { font-weight:700; background:var(--card-nested); }
`;
        document.head.appendChild(style);
        mobileDialog = document.createElement('dialog');
        mobileDialog.className = 'ss-mobile-dialog';
        mobileDialog.dir = 'rtl';
        mobileDialog.setAttribute('aria-labelledby', 'ss-mobile-title');
        mobileDialog.innerHTML = '<div class="ss-mobile-head"><strong id="ss-mobile-title"></strong><button type="button" class="ss-mobile-close" aria-label="بستن" autofocus>×</button></div><input type="search" class="ss-mobile-filter" placeholder="جستجو در فهرست…" aria-label="جستجو در فهرست" autocomplete="off"><div class="ss-mobile-list"></div>';
        document.body.appendChild(mobileDialog);
        mobileTitle = mobileDialog.querySelector('strong');
        mobileClose = mobileDialog.querySelector('button');
        mobileFilter = mobileDialog.querySelector('input');
        mobileList = mobileDialog.querySelector('.ss-mobile-list');
        mobileClose.addEventListener('click', function () { mobileDialog.close(); });
        mobileFilter.addEventListener('input', renderMobile);
        mobileDialog.addEventListener('click', function (e) {
            if (e.target !== mobileDialog) return;
            var r = mobileDialog.getBoundingClientRect();
            if (e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom) mobileDialog.close();
        });
        mobileDialog.addEventListener('close', function () {
            if (mobileTrigger && !mobileTrigger.hidden) mobileTrigger.focus({preventScroll:true});
            mobileSelect = mobileTrigger = null;
        });
        if (window.visualViewport) {
            var resizeMobile = function () {
                if (mobileDialog.open) mobileDialog.style.maxHeight = Math.floor(window.visualViewport.height * .85) + 'px';
            };
            window.visualViewport.addEventListener('resize', resizeMobile);
        }
    }

    function renderMobile() {
        if (!mobileSelect) return;
        var tokens = normalize(mobileFilter.value).split(' ').filter(Boolean);
        mobileList.textContent = '';
        Array.prototype.forEach.call(mobileSelect.options, function (o) {
            if (o.disabled || o.hidden || (o.parentElement.tagName === 'OPTGROUP' && o.parentElement.disabled)) return;
            if (!tokens.every(function (t) { return normalize(o.text).indexOf(t) >= 0; })) return;
            var b = document.createElement('button');
            b.type = 'button';
            b.className = 'ss-mobile-item';
            b.textContent = (o.selected ? '✓ ' : '') + o.text;
            if (o.selected) b.setAttribute('aria-current', 'true');
            b.addEventListener('click', function () {
                var sel = mobileSelect;
                if (!sel || sel.disabled || o.disabled || !sel.contains(o)) return;
                var changed = sel.selectedIndex !== o.index;
                sel.selectedIndex = o.index;
                mobileDialog.close();
                if (changed) sel.dispatchEvent(new Event('change', {bubbles:true}));
            });
            mobileList.appendChild(b);
        });
        if (!mobileList.children.length) {
            var empty = document.createElement('div');
            empty.className = 'ss-empty';
            empty.textContent = 'موردی پیدا نشد';
            mobileList.appendChild(empty);
        }
        mobileList.scrollTop = 0;
    }

    function enhanceMobile(sel) {
        if (sel.getAttribute('data-ss') === '1' || sel.multiple || sel.size > 1) return;
        sel.setAttribute('data-ss', '1');
        if (!mobileDialog) buildMobile();
        var wrap = document.createElement('span');
        wrap.className = 'ss-touch-wrap';
        sel.parentNode.insertBefore(wrap, sel);
        wrap.appendChild(sel);
        var trigger = document.createElement('button');
        trigger.type = 'button';
        trigger.className = 'ss-touch-trigger';
        trigger.setAttribute('aria-haspopup', 'dialog');
        wrap.appendChild(trigger);
        var oldTab = sel.getAttribute('tabindex');
        var oldAria = sel.getAttribute('aria-hidden');
        var title = sel.name === 'author' || sel.id === 'author' ? 'انتخاب شاعر' : 'انتخاب بخش';
        function restore(name, value) {
            if (value === null) sel.removeAttribute(name); else sel.setAttribute(name, value);
        }
        function sync() {
            var enabled = !sel.disabled && sel.options.length >= MIN_OPTIONS;
            trigger.hidden = !enabled;
            trigger.style.display = enabled ? '' : 'none';
            if (enabled) {
                sel.tabIndex = -1;
                sel.setAttribute('aria-hidden', 'true');
            } else {
                restore('tabindex', oldTab);
                restore('aria-hidden', oldAria);
            }
            var o = sel.options[sel.selectedIndex];
            trigger.setAttribute('aria-label', title + (o ? ': ' + o.text : ''));
            if (mobileDialog.open && mobileSelect === sel) {
                if (!enabled) mobileDialog.close(); else renderMobile();
            }
        }
        trigger.addEventListener('click', function () {
            if (sel.disabled || sel.options.length < MIN_OPTIONS || mobileDialog.open) return;
            mobileSelect = sel;
            mobileTrigger = trigger;
            mobileTitle.textContent = title;
            mobileFilter.value = '';
            renderMobile();
            mobileDialog.style.maxHeight = window.visualViewport ? Math.floor(window.visualViewport.height * .85) + 'px' : '';
            mobileDialog.showModal();
            mobileClose.focus({preventScroll:true});
            var selected = mobileList.querySelector('[aria-current=true]');
            if (selected) mobileList.scrollTop = Math.max(0, selected.offsetTop - mobileList.offsetTop - mobileList.clientHeight / 2);
        });
        sel.addEventListener('change', sync);
        new MutationObserver(sync).observe(sel, {childList:true, subtree:true, attributes:true, attributeFilter:['disabled','selected','hidden','label','value'], characterData:true});
        sync();
    }

    function init() {
        var touch = window.matchMedia && window.matchMedia('(pointer: coarse)').matches;
        var selects = document.querySelectorAll('#searchform select, #searchhorm select');
        for (var i = 0; i < selects.length; i++) {
            if (touch) {
                if (typeof HTMLDialogElement !== 'undefined' && HTMLDialogElement.prototype.showModal)
                    enhanceMobile(selects[i]);
            } else enhance(selects[i]);
        }
    }

    if (document.readyState === 'loading')
        document.addEventListener('DOMContentLoaded', init);
    else
        init();
})();
