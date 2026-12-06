const test = require('node:test');
const assert = require('node:assert/strict');
const { JSDOM } = require('jsdom');
const { init } = require('../../wwwroot/js/contract-tenant-modal.js');

function buildDom({ tenantsUrl = '/Tenant/Options', fetchImpl } = {}) {
    const dom = new JSDOM(`<!DOCTYPE html><body>
        <form id="contractForm">
            <select data-contract-tenant-select>
                <option value="">Select a tenant</option>
                <option value="1">Existing Tenant</option>
            </select>
            <button type="button" data-tenant-modal-open data-app-modal-open="tenantCreateModal">Add</button>
        </form>
        <div id="tenantCreateModal" class="modal-overlay hidden flex" data-app-modal data-tenants-url="${tenantsUrl}">
            <div data-tenant-create-content>
                <form action="/Tenant/Create" method="post" data-tenant-create-form>
                    <div data-tenant-modal-error role="alert" class="hidden"></div>
                    <select id="tenantType" name="Type"><option value="1">Individual</option><option value="0">Company</option></select>
                    <div data-person-fields><input id="PassportNo" name="PassportNo" value="P-100" /><input id="IdNo" name="IdNo" value="ID-100" /></div>
                    <div data-company-fields class="hidden"><input id="TrnNo" name="TrnNo" /><input id="LicinseNo" name="LicinseNo" /></div>
                    <input name="FirstName" value="Sara" autofocus />
                    <input name="LastName" value="Ali" />
                    <input name="Email" value="sara@example.com" />
                    <button type="button" data-app-modal-close>Cancel</button>
                    <button type="submit" data-tenant-create-submit>Create Tenant</button>
                </form>
            </div>
        </div>
    </body>`, { url: 'https://example.test/Contract/Create' });

    const { window } = dom;
    window.fetch = fetchImpl;
    const controller = init(window.document);
    return { dom, window, document: window.document, controller };
}

test('disables button with loading state while submitting and blocks concurrent duplicate submits', async () => {
    let resolveFetch;
    let postCalls = 0;
    const { document, window } = buildDom({
        fetchImpl: async (url, options = {}) => {
            if (options.method === 'POST') {
                postCalls += 1;
                return new Promise(resolve => { resolveFetch = resolve; });
            }
            return {
                ok: true,
                redirected: false,
                headers: new window.Headers({ 'content-type': 'application/json' }),
                json: async () => ([
                    { id: 1, name: 'Existing Tenant' },
                    { id: 42, name: 'Sara Ali' }
                ])
            };
        }
    });

    const modal = document.getElementById('tenantCreateModal');
    document.querySelector('[data-tenant-modal-open]').click();
    assert.equal(modal.classList.contains('hidden'), false);

    const form = document.querySelector('[data-tenant-create-form]');
    const submit = document.querySelector('[data-tenant-create-submit]');
    form.dispatchEvent(new window.Event('submit', { bubbles: true, cancelable: true }));

    assert.equal(postCalls, 1);
    assert.equal(submit.disabled, true);
    assert.equal(submit.getAttribute('aria-busy'), 'true');
    assert.ok(submit.querySelector('.spinner'));
    assert.match(submit.textContent, /Creating\.\.\./);

    // Second submit attempt while first request is in flight is blocked
    form.dispatchEvent(new window.Event('submit', { bubbles: true, cancelable: true }));
    assert.equal(postCalls, 1);

    // Modal cannot be closed while request is in flight
    document.querySelector('[data-app-modal-close]').click();
    assert.equal(modal.classList.contains('hidden'), false);

    resolveFetch({
        ok: true,
        redirected: false,
        headers: new window.Headers({ 'content-type': 'application/json' }),
        json: async () => ({ tenantId: 42, tenantName: 'Sara Ali' })
    });

    await new Promise(resolve => setTimeout(resolve, 10));

    assert.equal(modal.classList.contains('hidden'), true);
    const select = document.querySelector('[data-contract-tenant-select]');
    assert.equal(select.value, '42');
    assert.equal(select.options[select.selectedIndex].textContent, 'Sara Ali');

    const toast = document.querySelector('[data-app-toast]');
    assert.ok(toast);
    assert.match(toast.textContent, /Sara Ali/);

    assert.equal(submit.disabled, false);
    assert.equal(submit.textContent, 'Create Tenant');
});

test('handles paginated tenant JSON fallback cleanly and still refreshes & selects new tenant', async () => {
    const { document, window } = buildDom({
        tenantsUrl: '/Tenant/GetAll',
        fetchImpl: async (url, options = {}) => {
            if (options.method === 'POST') {
                return {
                    ok: true,
                    redirected: false,
                    headers: new window.Headers({ 'content-type': 'application/json' }),
                    json: async () => ({ tenantId: 99, tenantName: 'Omar Noor' })
                };
            }
            return {
                ok: true,
                redirected: false,
                headers: new window.Headers({ 'content-type': 'application/json' }),
                json: async () => ({
                    items: [{ id: 1, name: 'Existing Tenant' }, { id: 99, name: 'Omar Noor' }],
                    currentPage: 1
                })
            };
        }
    });

    document.querySelector('[data-tenant-modal-open]').click();
    document.querySelector('[data-tenant-create-form]')
        .dispatchEvent(new window.Event('submit', { bubbles: true, cancelable: true }));
    await new Promise(resolve => setTimeout(resolve, 10));

    const select = document.querySelector('[data-contract-tenant-select]');
    assert.equal(select.value, '99');
    assert.equal(document.getElementById('tenantCreateModal').classList.contains('hidden'), true);
});

test('displays error and re-enables submit button on 422 duplicate validation HTML and network failures', async () => {
    let mode = 'validation';
    const { document, window } = buildDom({
        fetchImpl: async () => {
            if (mode === 'validation') {
                return {
                    ok: false,
                    status: 422,
                    redirected: false,
                    headers: new window.Headers({ 'content-type': 'text/html' }),
                    text: async () => `
                        <form action="/Tenant/Create" method="post" data-tenant-create-form>
                            <div data-tenant-modal-error role="alert" class="hidden"></div>
                            <input id="Email" name="Email" value="dup@example.com" class="input-validation-error" aria-invalid="true" />
                            <span class="field-validation-error">A tenant with this email address already exists.</span>
                            <button type="submit" data-tenant-create-submit>Create Tenant</button>
                        </form>`
                };
            }
            throw new Error('Network down');
        }
    });

    const modal = document.getElementById('tenantCreateModal');
    document.querySelector('[data-tenant-modal-open]').click();
    document.querySelector('[data-tenant-create-form]')
        .dispatchEvent(new window.Event('submit', { bubbles: true, cancelable: true }));
    await new Promise(resolve => setTimeout(resolve, 10));

    assert.equal(modal.classList.contains('hidden'), false);
    const errorAfter422 = document.querySelector('[data-tenant-modal-error]');
    assert.equal(errorAfter422.classList.contains('hidden'), false);
    assert.match(errorAfter422.textContent, /email address already exists/i);
    assert.equal(document.querySelector('[data-tenant-create-submit]').disabled, false);

    mode = 'network';
    document.querySelector('[data-tenant-create-form]')
        .dispatchEvent(new window.Event('submit', { bubbles: true, cancelable: true }));
    await new Promise(resolve => setTimeout(resolve, 10));

    assert.equal(modal.classList.contains('hidden'), false);
    const errorAfterNetwork = document.querySelector('[data-tenant-modal-error]');
    assert.equal(errorAfterNetwork.classList.contains('hidden'), false);
    assert.match(errorAfterNetwork.textContent, /could not be completed/i);
    const submitAfterNetwork = document.querySelector('[data-tenant-create-submit]');
    assert.equal(submitAfterNetwork.disabled, false);
    assert.equal(submitAfterNetwork.textContent, 'Create Tenant');
    assert.equal(document.querySelector('[data-app-toast]'), null);
});
