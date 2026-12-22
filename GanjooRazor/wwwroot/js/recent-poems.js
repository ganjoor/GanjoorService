(function () {
    'use strict';

    const shelf = document.getElementById('recent-poems-home');
    const list = document.getElementById('recent-poems-list');
    if (!shelf || !list) return;

    function clearShelf() {
        shelf.hidden = true;
        list.textContent = '';
    }

    function render(items) {
        clearShelf();
        if (!Array.isArray(items)) return;

        const seen = new Set();
        for (const item of items) {
            if (!item) continue;
            const url = item.fullUrl || item.FullUrl;
            const title = item.fullTitle || item.FullTitle;
            if (typeof url !== 'string' || typeof title !== 'string' ||
                !title.trim() || !url.startsWith('/') ||
                url.startsWith('//') || /[\\\x00-\x1f\x7f]/.test(url) ||
                seen.has(url)) continue;

            const link = document.createElement('a');
            link.href = url;
            link.textContent = title;

            const row = document.createElement('li');
            row.appendChild(link);
            list.appendChild(row);
            seen.add(url);
            if (seen.size === 6) break;
        }

        shelf.hidden = seen.size === 0;
    }

    let requestNumber = 0;

    async function load() {
        const currentRequest = ++requestNumber;
        clearShelf();
        try {
            const response = await fetch('/recent-poems', {
                credentials: 'same-origin',
                cache: 'no-store'
            });
            if (!response.ok) return;
            const items = await response.json();
            if (currentRequest === requestNumber) render(items);
        } catch {
            // A private optional shelf should never prevent the home page
            // from loading or expose old data when the request fails.
        }
    }

    // Do not display a stale private shelf after navigating back from a
    // different page (e.g. after changing settings or signing out).
    window.addEventListener('pagehide', function () {
        ++requestNumber;
        clearShelf();
    });
    window.addEventListener('pageshow', function (event) {
        if (event.persisted) load();
    });

    load();
}());
