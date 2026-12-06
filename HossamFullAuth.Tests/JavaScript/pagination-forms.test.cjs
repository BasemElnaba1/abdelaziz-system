const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { JSDOM } = require('jsdom');

const script = fs.readFileSync(path.join(__dirname, '../../wwwroot/js/pagination-forms.js'), 'utf8');
const tick = () => new Promise(resolve => setTimeout(resolve, 0));

function pageHtml({ page = 1, pageSize = 20, rowText = `Unit-${page}`, countText = `${pageSize} units` } = {}) {
    return `
        <!DOCTYPE html>
        <html>
        <body>
            <header id="shell">Units Header</header>
            <main>
                <input id="unitSearch" data-list-filter="q" type="search" />
                <p id="unitResultCount">${countText}</p>
                <div class="table-scroll">
                    <table>
                        <tbody><tr><td>${rowText}</td></tr></tbody>
                    </table>
                </div>
                <div id="unitNoResults" class="hidden"></div>
                <nav data-pagination>
                    <p role="status">Showing 1–${pageSize} of 66</p>
                    <a href="/Unit?page=${page + 1}&pageSize=${pageSize}" data-page-link>Next</a>
                    <select data-page-size>
                        <option value="/Unit?page=1&pageSize=20"${pageSize === 20 ? ' selected' : ''}>20</option>
                        <option value="/Unit?page=1&pageSize=50"${pageSize === 50 ? ' selected' : ''}>50</option>
                        <option value="/Unit?page=1&pageSize=100"${pageSize === 100 ? ' selected' : ''}>100</option>
                    </select>
                </nav>
            </main>
        </body>
        </html>`;
}

function setup(initialUrl = 'https://example.test/Unit?page=1&pageSize=20') {
    const dom = new JSDOM(pageHtml({ page: 1, pageSize: 20 }), { url: initialUrl, runScripts: 'outside-only' });
    const { window } = dom;
    const requests = [];
    window.fetch = (url, options) => new Promise((resolve, reject) => {
        if (options?.signal) {
            options.signal.addEventListener('abort', () => {
                const err = new Error('Aborted');
                err.name = 'AbortError';
                reject(err);
            });
        }
        requests.push({ url: new URL(url), options, resolve, reject });
    });
    window.eval(script);
    return {
        dom,
        window,
        document: window.document,
        requests,
        respond: async (index, opts) => {
            requests[index].resolve({
                ok: true,
                redirected: false,
                text: async () => pageHtml(opts)
            });
            await tick();
        }
    };
}

function click(window, element) {
    return element.dispatchEvent(new window.MouseEvent('click', { bubbles: true, cancelable: true, button: 0 }));
}

test('clicking Next updates only the table, result count, and pager in place', async () => {
    const app = setup();
    const { window, document, requests } = app;
    try {
        const header = document.querySelector('#shell');
        const searchInput = document.querySelector('#unitSearch');
        const table = document.querySelector('main table');

        const notCancelled = click(window, document.querySelector('a[data-page-link]'));
        assert.equal(notCancelled, false);
        assert.equal(requests.length, 1);
        assert.equal(requests[0].url.searchParams.get('page'), '2');
        assert.equal(table.getAttribute('aria-busy'), 'true');

        await app.respond(0, { page: 2, pageSize: 20, rowText: 'Unit-2', countText: '20 units on page 2' });

        assert.strictEqual(document.querySelector('#shell'), header);
        assert.strictEqual(document.querySelector('#unitSearch'), searchInput);
        assert.strictEqual(document.querySelector('main table'), table);
        assert.equal(table.hasAttribute('aria-busy'), false);
        assert.equal(document.querySelector('main table tbody td').textContent, 'Unit-2');
        assert.equal(document.querySelector('#unitResultCount').textContent, '20 units on page 2');
        assert.equal(new URL(window.location.href).searchParams.get('page'), '2');
        assert.equal(new URL(document.querySelector('a[data-page-link]').href).searchParams.get('page'), '3');
    } finally {
        window.close();
    }
});

test('changing Page Size fetches new pageSize and updates table and pager in place', async () => {
    const app = setup();
    const { window, document, requests } = app;
    try {
        const header = document.querySelector('#shell');
        const select = document.querySelector('select[data-page-size]');
        select.value = '/Unit?page=1&pageSize=50';
        select.dispatchEvent(new window.Event('change', { bubbles: true }));

        assert.equal(requests.length, 1);
        assert.equal(requests[0].url.searchParams.get('pageSize'), '50');

        await app.respond(0, { page: 1, pageSize: 50, rowText: 'Unit-Page50', countText: '50 units' });

        assert.strictEqual(document.querySelector('#shell'), header);
        assert.equal(document.querySelector('main table tbody td').textContent, 'Unit-Page50');
        assert.equal(document.querySelector('#unitResultCount').textContent, '50 units');
        assert.equal(new URL(window.location.href).searchParams.get('pageSize'), '50');
    } finally {
        window.close();
    }
});

test('popstate reloads table and pager without pushing another history entry', async () => {
    const app = setup('https://example.test/Unit?page=2&pageSize=20');
    const { window, document, requests } = app;
    try {
        const pushCalls = [];
        const origPush = window.history.pushState.bind(window.history);
        window.history.pushState = (...args) => { pushCalls.push(args); return origPush(...args); };

        window.history.replaceState(null, '', 'https://example.test/Unit?page=1&pageSize=20');
        window.dispatchEvent(new window.PopStateEvent('popstate'));

        assert.equal(requests.length, 1);
        assert.equal(requests[0].url.searchParams.get('page'), '1');

        await app.respond(0, { page: 1, pageSize: 20, rowText: 'Unit-BackTo1' });

        assert.equal(document.querySelector('main table tbody td').textContent, 'Unit-BackTo1');
        assert.equal(pushCalls.length, 0);
    } finally {
        window.close();
    }
});

test('stale out-of-order fetch response does not overwrite newer page click', async () => {
    const app = setup();
    const { window, document, requests } = app;
    try {
        click(window, document.querySelector('a[data-page-link]'));
        document.querySelector('a[data-page-link]').href = '/Unit?page=3&pageSize=20';
        click(window, document.querySelector('a[data-page-link]'));

        assert.equal(requests.length, 2);
        await app.respond(1, { page: 3, pageSize: 20, rowText: 'Unit-3' });
        await tick();

        assert.equal(document.querySelector('main table tbody td').textContent, 'Unit-3');
        assert.equal(new URL(window.location.href).searchParams.get('page'), '3');
    } finally {
        window.close();
    }
});

test('controls inside #PaymentWorkflow are ignored by pagination-forms.js', async () => {
    const dom = new JSDOM(`
        <main>
            <div id="PaymentWorkflow">
                <table><tbody><tr><td>Row</td></tr></tbody></table>
                <nav data-pagination>
                    <a href="/Payment?page=2" data-page-link>Next</a>
                    <select data-page-size><option value="/Payment?page=1&pageSize=50">50</option></select>
                </nav>
            </div>
        </main>`, { url: 'https://example.test/Payment?page=1', runScripts: 'outside-only' });
    const { window } = dom;
    const requests = [];
    window.fetch = (url) => { requests.push(url); return Promise.resolve({ ok: true, text: async () => '' }); };
    window.eval(script);
    try {
        const notCancelled = click(window, window.document.querySelector('a[data-page-link]'));
        assert.equal(notCancelled, true);
        const select = window.document.querySelector('select[data-page-size]');
        select.value = '/Payment?page=1&pageSize=50';
        select.dispatchEvent(new window.Event('change', { bubbles: true }));
        assert.equal(requests.length, 0);
    } finally {
        window.close();
    }
});
