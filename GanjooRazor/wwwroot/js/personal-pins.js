/* Personal shortcuts. No client-side authentication cookies or persistent cache. */
(function () {
    'use strict';

    function localPath(value) {
        return typeof value === 'string' && value.startsWith('/') &&
            !value.startsWith('//') && !value.includes('\\') &&
            !/[\x00-\x1f\x7f]/.test(value);
    }

    function urlKey(value) {
        return localPath(value)
            ? value.replace(/\/$/, '').toLowerCase()
            : '';
    }

    function findPinByUrl(items, url) {
        const key = urlKey(url);
        return key ? items.find(pin => pin.isAvailable &&
            urlKey(pin.fullUrl) === key) : undefined;
    }

    function availablePinIds(items) {
        return items.filter(pin => pin.isAvailable).map(pin => pin.pageId);
    }

    // Only available IDs are sent to the server, which preserves the slots
    // of unavailable pins. The input list is never mutated.
    function reorderedIds(items, sourceId, targetId) {
        const ids = availablePinIds(items);
        const from = ids.indexOf(sourceId);
        const to = ids.indexOf(targetId);
        if (from < 0 || to < 0 || from === to) return null;
        ids.splice(from, 1);
        ids.splice(to, 0, sourceId);
        return ids;
    }

    // Match Persian/Arabic keyboard variants, digits and diacritics.
    // The full title also lets a reader find a poem by its poet or section.
    function normalizePinSearch(value) {
        return String(value || '').normalize('NFKC').toLowerCase()
            .replace(/[يى]/g, 'ی')
            .replace(/ك/g, 'ک')
            .replace(/ۀ/g, 'ه')
            .replace(/[۰-۹٠-٩]/g, digit =>
                String(digit.charCodeAt(0) -
                    (digit >= '۰' ? 0x06F0 : 0x0660)))
            .replace(/[\u200c\u200d\u0640]/g, '')
            .replace(/\p{M}/gu, '')
            .trim();
    }

    function pinSearchTerms(value) {
        const normalized = normalizePinSearch(value);
        return normalized ? normalized.split(/\s+/) : [];
    }

    function matchesPinSearch(pin, terms) {
        if (!terms.length) return true;
        if (!pin.isAvailable) return false;
        const text = normalizePinSearch(
            [pin.title, pin.fullTitle, pin.poetName].filter(Boolean).join(' '));
        return terms.every(term => text.includes(term));
    }

    if (typeof module !== 'undefined' && module.exports) {
        module.exports = {
            localPath, findPinByUrl, availablePinIds, reorderedIds,
            pinSearchTerms, matchesPinSearch
        };
        return;
    }

    const home = document.getElementById('personal-pins-home');
    const grid = document.getElementById('personal-pins-grid');
    const errorBox = document.getElementById('personal-pins-error');
    const pinPath = 'M16 3 21 8 17 10 14 15 14 18 6 10 9 10 14 7 16 3ZM10 14 3 21';
    // A single filled silhouette with integer-grid corners reads better
    // than a small outlined pin on standard-density book shelves.
    const bookPinPath = 'M15 3 21 9 19 11 17 10 14 15 14 18 ' +
        '11 15 5 21 3 19 9 13 6 10 9 10 14 7 13 5Z';
    const gripPath = 'M8 5h.01M16 5h.01M8 12h.01M16 12h.01M8 19h.01M16 19h.01';
    let pins = [];
    let homeSearchTerms = [];
    let ready = false;
    let busy = false;
    let drag = null;
    let toastTimer;
    let pageBusy = false;

    function el(tag, className, value) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (value !== undefined) node.textContent = value;
        return node;
    }

    function icon(path, width = 1.8, filled = false) {
        const ns = 'http://www.w3.org/2000/svg';
        const svg = document.createElementNS(ns, 'svg');
        svg.setAttribute('viewBox', '0 0 24 24');
        svg.setAttribute('aria-hidden', 'true');
        svg.setAttribute('fill', filled ? 'currentColor' : 'none');
        svg.setAttribute('stroke', filled ? 'none' : 'currentColor');
        svg.setAttribute('stroke-width', String(width));
        svg.setAttribute('stroke-linecap', 'round');
        svg.setAttribute('stroke-linejoin', 'round');
        const line = document.createElementNS(ns, 'path');
        line.setAttribute('d', path);
        svg.appendChild(line);
        return svg;
    }

    function button(className, label, path, width, filled = false) {
        const item = el('button', className);
        item.type = 'button';
        item.title = label;
        item.setAttribute('aria-label', label);
        item.appendChild(icon(path, width, filled));
        return item;
    }

    function availablePinByUrl(url) {
        return findPinByUrl(pins, url);
    }

    function labelFor(pin) {
        return pin.isAvailable
            ? (pin.title || pin.fullTitle || 'صفحه')
            : 'صفحهٔ در دسترس نیست';
    }

    function setPressed(control, pressed) {
        const title = control.dataset.pinTitle || '';
        const action = pressed
            ? 'برداشتن سنجاق از صفحهٔ اول'
            : 'سنجاق کردن در صفحهٔ اول';
        control.setAttribute('aria-pressed', String(pressed));
        control.title = action + (title ? ': ' + title : '');
        control.setAttribute('aria-label', control.title);
    }

    function toast(message, error = false) {
        let node = document.getElementById('personal-pins-toast');
        if (!node) {
            node = el('div', 'personal-pins-toast');
            node.id = 'personal-pins-toast';
            node.setAttribute('role', 'status');
            node.setAttribute('aria-live', 'polite');
            document.body.appendChild(node);
        }
        node.classList.toggle('is-error', error);
        node.hidden = false;
        node.textContent = message;
        clearTimeout(toastTimer);
        toastTimer = setTimeout(() => { node.hidden = true; },
            error ? 8000 : 3500);
    }

    async function request(handler, parameters, body) {
        const query = new URLSearchParams(parameters || {});
        if (handler) query.set('handler', handler);
        const headers = { 'Accept': 'application/json' };
        const options = {
            method: handler ? 'POST' : 'GET',
            headers,
            credentials: 'same-origin',
            cache: 'no-store'
        };
        if (handler) {
            const csrf = document.querySelector('meta[name="csrf-token"]');
            if (!csrf || !csrf.content)
                throw new Error('لطفاً صفحه را دوباره بارگیری کنید.');
            headers['X-CSRF-TOKEN'] = csrf.content;
        }
        if (body !== undefined) {
            headers['Content-Type'] = 'application/json';
            options.body = JSON.stringify(body);
        }

        const response = await fetch('/personal-pins?' + query, options);
        if (!response.ok) {
            if (response.status === 401)
                throw new Error('لطفاً از گنجور خارج و دوباره وارد شوید.');
            let message;
            if (response.status === 400 || response.status === 503) {
                try {
                    const value = await response.json();
                    if (typeof value === 'string' && value.length < 300)
                        message = value;
                } catch (_) { /* use the friendly fallback */ }
            }
            throw new Error(message || 'عملیات سنجاق انجام نشد. دوباره تلاش کنید.');
        }
        return response.json();
    }

    async function mutate(handler, parameters, body) {
        const result = await request(handler, parameters, body);
        if (result !== true)
            throw new Error('عملیات سنجاق انجام نشد.');
    }

    function confirmRemoval(title) {
        return window.confirm('سنجاق «' + title + '» از صفحهٔ اول برداشته شود؟');
    }

    function updateCatalogButton(control) {
        control.hidden = !ready;
        control.disabled = !ready || busy;
        setPressed(control, Boolean(availablePinByUrl(
            control.dataset.pinCatalogUrl)));
    }

    function updateControls() {
        document.querySelectorAll('[data-pin-catalog-url]')
            .forEach(updateCatalogButton);
        updateGridControls();
    }

    function updateGridControls() {
        if (!grid) return;
        grid.querySelectorAll('button').forEach(item => {
            item.disabled = busy || !ready ||
                (homeSearchTerms.length > 0 &&
                    item.hasAttribute('data-pin-drag'));
        });
        if (errorBox) {
            const retry = errorBox.querySelector('button');
            retry.disabled = busy;
        }
        grid.setAttribute('aria-busy', String(busy));
    }

    function catalogButton(url, title, filled = false) {
        if (!localPath(url)) return null;
        const control = button('personal-pin-button personal-pin-catalog',
            'سنجاق کردن در صفحهٔ اول', filled ? bookPinPath : pinPath,
            2, filled);
        control.dataset.pinCatalogUrl = url;
        control.dataset.pinTitle = title || '';
        updateCatalogButton(control);
        return control;
    }

    function decoratePoets() {
        if (!home) return;
        // Limit this to actual catalog cards (not map, pins, or other pages).
        const selector = '#home-popular-poets-row .poet[data-value], ' +
            '#real-centuries .poet[data-value]';
        document.querySelectorAll(selector).forEach(card => {
            if (card.querySelector('[data-pin-catalog-url]')) return;
            const link = card.querySelector('a');
            if (!link) return;
            const control = catalogButton(link.getAttribute('href'),
                card.dataset.value);
            if (!control) return;
            card.classList.add('personal-pin-poet');
            card.appendChild(control);
        });
    }

    function decorateBookSpine(spine, book) {
        if (!home || spine.querySelector('[data-pin-catalog-url]')) return;
        const control = catalogButton(book.fullUrl, book.name, true);
        if (!control) return;
        // Handle the pin on the button itself, before the enclosing book
        // receives the click. Both compact and expanded covers share this
        // exact control and canonical URL.
        control.addEventListener('click', event => {
            event.preventDefault();
            event.stopPropagation();
            toggleCatalog(control);
        });
        spine.classList.add('personal-pin-spine');
        spine.appendChild(control);
    }

    function decorateBookResult(link, book) {
        if (!home) return link;
        const control = catalogButton(book.fullUrl, book.name);
        if (!control) return link;
        const wrapper = el('div', 'personal-pin-book-result');
        wrapper.append(link, control);
        return wrapper;
    }

    function thumbnail(pin) {
        const item = el('span', 'personal-pin-thumbnail');
        if (pin.ganjoorPageType === 1 && pin.poetImageUrl &&
                pin.poetImageUrl.startsWith('/api/ganjoor/poet/image')) {
            const image = el('img');
            image.src = (home.dataset.imageRoot || '').replace(/\/$/, '') +
                pin.poetImageUrl;
            image.alt = '';
            image.loading = 'lazy';
            image.addEventListener('error', () => image.remove(), { once: true });
            item.appendChild(image);
            item.classList.add('is-portrait');
            item.appendChild(icon('M4 20v-2a5 5 0 0 1 5-5h6a5 5 0 0 1 5 5v2M12 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8'));
        } else if (pin.ganjoorPageType === 2 && pin.catType === 1) {
            item.classList.add('is-book');
            const hue = typeof hashBookColorHue === 'function'
                ? hashBookColorHue(pin.catId)
                : Math.abs(Number(pin.catId) || 0) % 360;
            item.style.backgroundColor = 'hsl(' + hue + ', 42%, 32%)';
            item.appendChild(icon('M5 4h13v16H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2ZM5 4v13h13'));
        } else {
            const path = pin.ganjoorPageType === 3
                ? 'M6 3h12v18H6zM9 8h6M9 12h6M9 16h6'
                : pin.ganjoorPageType === 1
                    ? 'M4 20v-2a5 5 0 0 1 5-5h6a5 5 0 0 1 5 5v2M12 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8'
                    : 'M3 5h6l2 3h10v12H3z';
            item.appendChild(icon(path));
        }
        return item;
    }

    function renderCard(pin) {
        const card = el('div', 'personal-pin-card');
        card.dataset.pinId = String(pin.pageId);
        card.dataset.available = String(Boolean(pin.isAvailable));
        card.setAttribute('role', 'listitem');

        const title = labelFor(pin);
        const controls = el('div', 'personal-pin-card-controls');
        if (pin.isAvailable) {
            const grip = button('personal-pin-grip',
                'جابه‌جایی ' + title + ' (کشیدن یا کلیدهای جهت‌نما)',
                gripPath, 3.5);
            grip.dataset.pinDrag = String(pin.pageId);
            controls.appendChild(grip);
        }
        const remove = button('personal-pin-button personal-pin-remove',
            'برداشتن سنجاق: ' + title, pinPath);
        remove.dataset.pinRemove = String(pin.pageId);
        remove.setAttribute('aria-pressed', 'true');
        controls.appendChild(remove);
        card.appendChild(controls);

        const canLink = pin.isAvailable && localPath(pin.fullUrl);
        const link = el(canLink ? 'a' : 'div', 'personal-pin-link');
        if (canLink) {
            link.href = pin.fullUrl;
            link.title = pin.fullTitle || title;
            link.appendChild(thumbnail(pin));
        }
        const text = el('span', 'personal-pin-text');
        text.appendChild(el('span', 'personal-pin-name', title));
        if (pin.isAvailable && pin.ganjoorPageType !== 1) {
            const parent = (pin.fullTitle || '').split('»')
                .slice(0, -1).map(part => part.trim()).join(' » ');
            const subtitle = parent || pin.poetName;
            if (subtitle)
                text.appendChild(el('span', 'personal-pin-subtitle', subtitle));
        }
        if (canLink) link.setAttribute('aria-label', pin.fullTitle || title);
        link.appendChild(text);
        card.appendChild(link);
        return card;
    }

    function applyHomeFilter() {
        if (!home) return;
        const matchingIds = new Set(pins
            .filter(pin => matchesPinSearch(pin, homeSearchTerms))
            .map(pin => String(pin.pageId)));
        grid.querySelectorAll('[data-pin-id]').forEach(card => {
            card.hidden = !matchingIds.has(card.dataset.pinId);
        });
        // Keep the retry control available, even when no pins match.
        home.hidden = matchingIds.size === 0 && errorBox.hidden;
    }

    function filterHome(value) {
        if (!home) return;
        homeSearchTerms = pinSearchTerms(value);
        if (homeSearchTerms.length) cancelActiveDrag();
        applyHomeFilter();
        updateGridControls();
    }

    function filterFromHomeInput() {
        const input = document.getElementById('s');
        filterHome(input ? input.value : '');
    }

    function renderHome(focusId) {
        if (!home) return;
        grid.replaceChildren();
        const fragment = document.createDocumentFragment();
        pins.forEach(pin => fragment.appendChild(renderCard(pin)));
        grid.appendChild(fragment);
        applyHomeFilter();
        updateControls();
        if (focusId && !homeSearchTerms.length) {
            const handle = grid.querySelector('[data-pin-drag="' + focusId + '"]');
            if (handle) handle.focus({ preventScroll: true });
        }
    }

    function showHomeError(message) {
        errorBox.hidden = !message;
        errorBox.querySelector('span').textContent = message || '';
        applyHomeFilter();
    }

    async function fetchHomePins() {
        const list = await request();
        if (!Array.isArray(list))
            throw new Error('فهرست سنجاق‌شده‌ها دریافت نشد.');
        pins = list.slice().sort((a, b) => a.displayOrder - b.displayOrder);
        ready = true;
        showHomeError('');
    }

    async function loadHome() {
        if (busy) return;
        busy = true;
        updateControls();
        try {
            await fetchHomePins();
        } catch (error) {
            ready = false;
            showHomeError(error.message);
        } finally {
            busy = false;
            renderHome();
        }
    }

    async function changeHome(handler, parameters, body, focusId) {
        if (!ready || busy || drag) return;
        busy = true;
        updateControls();
        let message = '';
        let changed = false;
        try {
            await mutate(handler, parameters, body);
            changed = true;
        } catch (error) {
            message = error.message;
        }

        // Always reload authoritative order; a second tab may have changed it.
        try {
            await fetchHomePins();
        } catch (error) {
            ready = false;
            showHomeError(changed
                ? 'تغییر ذخیره شد؛ فهرست را دوباره بارگیری کنید.'
                : error.message);
            if (changed) message = 'تغییر ذخیره شد؛ فهرست تازه دریافت نشد.';
            else if (!message) message = error.message;
        } finally {
            busy = false;
            renderHome(focusId);
        }
        if (message) toast(message, true);
        else toast(handler === 'Order' ? 'ترتیب سنجاق‌ها ذخیره شد.'
            : handler === 'Unpin' ? 'سنجاق برداشته شد.'
                : 'به سنجاق‌شده‌های صفحهٔ اول افزوده شد.');
    }

    function movePin(sourceId, targetId) {
        if (homeSearchTerms.length) return;
        const ids = reorderedIds(pins, sourceId, targetId);
        if (ids) changeHome('Order', {}, ids, sourceId);
    }

    function dropTargetAt(x, y) {
        const hit = document.elementFromPoint(x, y);
        const card = hit && hit.closest('.personal-pin-card[data-available="true"]');
        return card && grid.contains(card) ? card : null;
    }

    function markDropTarget() {
        if (!drag) return;
        const hit = dropTargetAt(drag.x, drag.y);
        const target = hit === drag.source ? null : hit;
        if (target === drag.target) return;
        if (drag.target) drag.target.classList.remove('is-drop-target');
        drag.target = target;
        if (drag.target) drag.target.classList.add('is-drop-target');
    }

    function positionDragPreview(state) {
        if (!state.preview) return;
        const x = Math.round(state.x - state.offsetX);
        const y = Math.round(state.y - state.offsetY);
        state.preview.style.transform = 'translate3d(' + x + 'px, ' +
            y + 'px, 0)';
    }

    function createDragPreview(state) {
        // Leave the original card in the grid as a placeholder so its
        // layout, hit testing and pointer capture stay intact.
        const preview = state.source.cloneNode(true);
        preview.classList.add('personal-pin-drag-preview');
        preview.removeAttribute('data-pin-id');
        preview.removeAttribute('data-available');
        preview.removeAttribute('role');
        preview.setAttribute('aria-hidden', 'true');
        preview.setAttribute('inert', '');
        preview.querySelectorAll('[data-pin-drag], [data-pin-remove], [id]')
            .forEach(node => {
                node.removeAttribute('data-pin-drag');
                node.removeAttribute('data-pin-remove');
                node.removeAttribute('id');
            });
        preview.style.width = state.width + 'px';
        preview.style.height = state.height + 'px';
        state.preview = preview;
        positionDragPreview(state);
        // Fixed to the viewport, including while auto-scrolling.
        document.body.appendChild(preview);
    }

    function scrollDuringDrag() {
        if (!drag || !drag.moved) return;
        const edge = 64;
        const y = drag.y;
        let delta = 0;
        if (y < edge) delta = -Math.min(14, (edge - y) / 3);
        else if (y > window.innerHeight - edge)
            delta = Math.min(14, (y - window.innerHeight + edge) / 3);
        if (delta) {
            window.scrollBy(0, delta);
            markDropTarget();
        }
        drag.frame = requestAnimationFrame(scrollDuringDrag);
    }

    function beginDrag(event) {
        const grip = event.target.closest('[data-pin-drag]');
        if (!grip || grip.disabled || busy || !ready || drag ||
                homeSearchTerms.length || event.button !== 0 ||
                !event.isPrimary) return;
        const source = grip.closest('.personal-pin-card');
        const rect = source.getBoundingClientRect();
        drag = {
            grip, source, pointerId: event.pointerId,
            startX: event.clientX, startY: event.clientY,
            x: event.clientX, y: event.clientY, moved: false,
            offsetX: event.clientX - rect.left,
            offsetY: event.clientY - rect.top,
            width: rect.width, height: rect.height,
            preview: null, target: null, frame: 0
        };
        grip.setPointerCapture(event.pointerId);
        event.preventDefault();
    }

    function trackDrag(event) {
        if (!drag || drag.pointerId !== event.pointerId) return;
        drag.x = event.clientX;
        drag.y = event.clientY;
        if (!drag.moved && Math.hypot(drag.x - drag.startX,
                drag.y - drag.startY) >= 5) {
            drag.moved = true;
            createDragPreview(drag);
            drag.source.classList.add('is-dragging');
            drag.frame = requestAnimationFrame(scrollDuringDrag);
        }
        if (drag.moved) {
            positionDragPreview(drag);
            markDropTarget();
        }
    }

    function finishDrag(event, cancelled) {
        if (!drag || drag.pointerId !== event.pointerId) return;
        const saved = drag;
        if (!cancelled && saved.moved) {
            saved.x = event.clientX;
            saved.y = event.clientY;
            markDropTarget();
        }
        drag = null;
        cancelAnimationFrame(saved.frame);
        if (saved.preview) saved.preview.remove();
        saved.source.classList.remove('is-dragging');
        if (saved.target) saved.target.classList.remove('is-drop-target');
        if (saved.grip.hasPointerCapture(saved.pointerId))
            saved.grip.releasePointerCapture(saved.pointerId);
        if (!cancelled && saved.moved && saved.target) {
            movePin(Number(saved.source.dataset.pinId),
                Number(saved.target.dataset.pinId));
        }
    }

    function cancelActiveDrag() {
        if (drag) finishDrag({ pointerId: drag.pointerId }, true);
    }

    function keyboardMove(event) {
        const handle = event.target.closest('[data-pin-drag]');
        if (!handle || handle.disabled || drag ||
                homeSearchTerms.length) return;
        const direction = {
            ArrowRight: -1, ArrowUp: -1,
            ArrowLeft: 1, ArrowDown: 1
        }[event.key];
        if (!direction) return;
        event.preventDefault();
        const ids = availablePinIds(pins);
        const source = Number(handle.dataset.pinDrag);
        const target = ids[ids.indexOf(source) + direction];
        if (target !== undefined) movePin(source, target);
    }

    async function loadPageButton(control) {
        try {
            const result = await request(null,
                { pageId: control.dataset.pinPageId });
            if (typeof result !== 'boolean')
                throw new Error('وضعیت سنجاق دریافت نشد.');
            setPressed(control, result);
            control.dataset.pinLoaded = 'true';
        } catch (_) {
            control.title = 'دریافت وضعیت سنجاق؛ دوباره تلاش کنید';
        } finally {
            control.disabled = false;
        }
    }

    async function togglePage(control) {
        if (pageBusy || control.disabled) return;
        pageBusy = true;
        control.disabled = true;
        try {
            if (control.dataset.pinLoaded !== 'true') {
                await loadPageButton(control);
                if (control.dataset.pinLoaded !== 'true')
                    throw new Error('وضعیت سنجاق دریافت نشد.');
                control.disabled = true;
            }
            const pressed = control.getAttribute('aria-pressed') === 'true';
            if (pressed && !confirmRemoval(control.dataset.pinTitle || 'صفحه'))
                return;
            await mutate(pressed ? 'Unpin' : 'Pin',
                { pageId: control.dataset.pinPageId });
            setPressed(control, !pressed);
            toast(pressed ? 'سنجاق برداشته شد.'
                : 'به سنجاق‌شده‌های صفحهٔ اول افزوده شد.');
        } catch (error) {
            // Recover from a lost response rather than assume the mutation failed.
            delete control.dataset.pinLoaded;
            await loadPageButton(control);
            toast(error.message, true);
        } finally {
            control.disabled = false;
            pageBusy = false;
        }
    }

    function handleClick(event) {
        const control = event.target.closest(
            '[data-pin-catalog-url], [data-pin-page-id], [data-pin-remove], [data-pins-retry]');
        if (!control) return;
        event.preventDefault();
        event.stopPropagation();
        if (control.disabled) return;

        if (control.hasAttribute('data-pins-retry')) {
            loadHome();
        } else if (control.dataset.pinPageId) {
            togglePage(control);
        } else if (control.dataset.pinRemove) {
            const id = Number(control.dataset.pinRemove);
            const pin = pins.find(item => item.pageId === id);
            if (pin && confirmRemoval(labelFor(pin)))
                changeHome('Unpin', { pageId: id });
        } else {
            toggleCatalog(control);
        }
    }

    function toggleCatalog(control) {
        if (control.disabled || !ready || busy) return;
        const pin = availablePinByUrl(control.dataset.pinCatalogUrl);
        if (pin) {
            if (confirmRemoval(labelFor(pin)))
                changeHome('Unpin', { pageId: pin.pageId });
        } else {
            changeHome('Pin', { fullUrl: control.dataset.pinCatalogUrl });
        }
    }

    document.addEventListener('click', handleClick);
    window.GanjoorPins = {
        decorateBookSpine, decorateBookResult, filterHome
    };

    if (home) {
        grid.setAttribute('role', 'list');
        grid.addEventListener('pointerdown', beginDrag);
        grid.addEventListener('pointermove', trackDrag);
        grid.addEventListener('pointerup', event => finishDrag(event, false));
        grid.addEventListener('pointercancel', event => finishDrag(event, true));
        grid.addEventListener('lostpointercapture', event => finishDrag(event, true));
        grid.addEventListener('keydown', keyboardMove);
        document.addEventListener('keydown', event => {
            if (event.key === 'Escape' && drag) {
                event.preventDefault();
                cancelActiveDrag();
            }
        });
        window.addEventListener('blur', cancelActiveDrag);
        window.addEventListener('pagehide', cancelActiveDrag);
        decoratePoets();
        filterFromHomeInput();
        loadHome();
    }

    // The full page is not reloaded just to determine its personal pin status.
    document.querySelectorAll('[data-pin-page-id]').forEach(loadPageButton);

    // A reader may pin a poem and return to the home page using Back.
    window.addEventListener('pageshow', event => {
        if (!event.persisted) return;
        if (home) {
            filterFromHomeInput();
            loadHome();
        }
        document.querySelectorAll('[data-pin-page-id]').forEach(control => {
            control.disabled = true;
            delete control.dataset.pinLoaded;
            loadPageButton(control);
        });
    });
})();
