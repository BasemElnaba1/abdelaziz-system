const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const {JSDOM} = require('jsdom');
const script = fs.readFileSync(path.join(__dirname, '../../wwwroot/js/payment-workspace.js'), 'utf8');
const logic = fs.readFileSync(path.join(__dirname, '../../wwwroot/js/payment-cheque-workflow.js'), 'utf8');
const tick = () => new Promise(resolve => setTimeout(resolve, 0));
function content(stage = 'ready') {
    return `<div data-stage="${stage}"><div data-server-paged data-workflow-list="cheques" data-initial-status="ReadyForBank">
        <input data-filter="q"><input data-filter="min"><input data-filter="max"><select data-filter="status"><option value="">All</option><option value="ReadyForBank">Ready</option></select>
        <p data-filter-error class="hidden"></p><button data-reset-filters>Reset</button>
        <form data-batch-selection action="/Payment/Cheques/CreateBankBatch"><div data-selection-panel>
        <input type="checkbox" data-select-visible><p data-selection-summary></p><p data-selection-error></p><button data-clear-selection type="button">Clear</button><button data-create-batch disabled>Create</button></div>
        <div data-workflow-row data-account="1" data-amount="100"><input type="checkbox" data-cheque-select name="chequeIds" value="1"></div>
        <div data-workflow-row data-account="1" data-amount="200"><input type="checkbox" data-cheque-select name="chequeIds" value="2"></div></form>
        <a data-page-link href="/Payment?stage=${stage}&page=2&pageSize=20">Next</a><select data-page-size><option value="/Payment?stage=${stage}&page=1&pageSize=50">50</option></select>
        </div></div>`;
}
function setup() {
    const dom = new JSDOM(`<header id="shell">Payments</header><div id="summary">Summary</div>
        <nav data-workflow-tabs><a href="/Payment?stage=ready">Ready</a><a href="/Payment?stage=batches">Batches</a><a href="/Payment?stage=returned">Returned</a></nav>
        <div id="PaymentWorkflow" aria-busy="false">${content()}</div>`, {url:'https://example.test/Payment?stage=ready&page=3&pageSize=20&q=Alice&sort=oldest', runScripts:'outside-only'});
    const {window} = dom;
    const requests = [];
    window.fetch = (url, options) => new Promise((resolve, reject) => requests.push({url:new URL(url), options, resolve, reject}));
    window.eval(logic); window.eval(script);
    return {dom, window, document:window.document, requests, respond:async(index, stage) => {
        requests[index].resolve({ok:true, redirected:false, text:async()=>content(stage)}); await tick();
    }};
}
function click(window, element) { element.dispatchEvent(new window.MouseEvent('click', {bubbles:true, cancelable:true, button:0})); }

test('tabs replace only workflow, preserve query, and initialize handlers once', async () => {
    const app = setup(); const {window, document, requests} = app;
    try {
        const shell = document.querySelector('#shell'), summary = document.querySelector('#summary');
        window.eval(script);
        click(window, document.querySelectorAll('[data-workflow-tabs] a')[1]);
        click(window, document.querySelectorAll('[data-workflow-tabs] a')[1]);
        assert.equal(requests.length, 1);
        assert.equal(requests[0].url.searchParams.get('partial'), 'true');
        assert.equal(requests[0].url.searchParams.get('q'), 'Alice');
        assert.equal(requests[0].url.searchParams.get('sort'), 'oldest');
        assert.equal(requests[0].url.searchParams.get('page'), '1');
        assert.equal(document.querySelector('#PaymentWorkflow').getAttribute('aria-busy'), 'true');
        await app.respond(0, 'batches');
        assert.strictEqual(document.querySelector('#shell'), shell);
        assert.strictEqual(document.querySelector('#summary'), summary);
        assert.equal(document.querySelector('[aria-current="page"]').textContent, 'Batches');
        assert.equal(new URL(window.location.href).searchParams.get('stage'), 'batches');
        assert.equal(new URL(window.location.href).searchParams.has('partial'), false);
        assert.equal(document.querySelectorAll('[data-workflow-loading]').length, 0);
        click(window, document.querySelectorAll('[data-workflow-tabs] a')[1]);
        assert.equal(requests.length, 1);
    } finally { window.close(); }
});

test('stale responses cannot overwrite newer navigation', async () => {
    const app = setup(); const {window, document, requests} = app;
    try {
        click(window, document.querySelectorAll('[data-workflow-tabs] a')[1]);
        click(window, document.querySelectorAll('[data-workflow-tabs] a')[2]);
        assert.equal(requests[0].options.signal.aborted, true);
        await app.respond(1, 'returned');
        await app.respond(0, 'batches');
        assert.equal(document.querySelector('[data-stage]').dataset.stage, 'returned');
        assert.equal(new URL(window.location.href).searchParams.get('stage'), 'returned');
    } finally { window.close(); }
});

test('filter edits debounce, reset page and keep URL state; changing pages clears selection', async () => {
    const app = setup(); const {window, document, requests} = app;
    try {
        const all = document.querySelector('[data-select-visible]'); all.checked = true;
        all.dispatchEvent(new window.Event('change', {bubbles:true}));
        assert.match(document.querySelector('[data-selection-summary]').textContent, /2 selected.*300\.00/);
        assert.equal(document.querySelector('[data-create-batch]').disabled, false);
        const q = document.querySelector('[data-filter="q"]');
        q.value = 'Bob'; q.dispatchEvent(new window.Event('input', {bubbles:true}));
        q.value = 'Bobby'; q.dispatchEvent(new window.Event('input', {bubbles:true}));
        await new Promise(resolve => setTimeout(resolve, 400));
        assert.equal(requests.length, 1);
        assert.equal(requests[0].url.searchParams.get('q'), 'Bobby');
        assert.equal(requests[0].url.searchParams.get('page'), '1');
        await app.respond(0, 'ready');
        assert.equal(document.querySelectorAll('[data-cheque-select]:checked').length, 0);
        assert.equal(document.querySelector('[data-create-batch]').disabled, true);
        click(window, document.querySelector('[data-page-link]'));
        assert.equal(requests[1].url.searchParams.get('page'), '2');
        await app.respond(1, 'ready');
        const size = document.querySelector('[data-page-size]'); size.dispatchEvent(new window.Event('change', {bubbles:true}));
        assert.equal(requests[2].url.searchParams.get('pageSize'), '50');
        assert.equal(requests[2].url.searchParams.get('page'), '1');
    } finally { window.close(); }
});

test('Back and Forward reload only workflow without pushing additional history', async () => {
    const app = setup(); const {window, document, requests} = app;
    try {
        click(window, document.querySelectorAll('[data-workflow-tabs] a')[1]); await app.respond(0, 'batches');
        const length = window.history.length;
        window.history.back();
        for (let i=0;i<20 && requests.length<2;i++) await new Promise(resolve => setTimeout(resolve, 5));
        assert.equal(requests[1].url.searchParams.get('stage'), 'ready');
        assert.equal(requests[1].url.searchParams.get('page'), '3');
        await app.respond(1, 'ready');
        assert.equal(window.history.length, length);
        window.history.forward();
        for (let i=0;i<20 && requests.length<3;i++) await new Promise(resolve => setTimeout(resolve, 5));
        await app.respond(2, 'batches');
        assert.equal(document.querySelector('[data-stage]').dataset.stage, 'batches');
        assert.equal(window.history.length, length);
    } finally { window.close(); }
});

test('failed requests retain content and allow a scoped retry', async () => {
    const app = setup(); const {window, document, requests} = app;
    try {
        click(window, document.querySelectorAll('[data-workflow-tabs] a')[1]);
        requests[0].resolve({ok:false}); await tick();
        assert.equal(document.querySelector('[data-stage]').dataset.stage, 'ready');
        assert.equal(document.querySelector('#PaymentWorkflow').getAttribute('aria-busy'), 'false');
        click(window, document.querySelector('[data-workflow-loading] button'));
        assert.equal(requests.length, 2); await app.respond(1, 'batches');
        assert.equal(document.querySelector('[data-stage]').dataset.stage, 'batches');
    } finally { window.close(); }
});
