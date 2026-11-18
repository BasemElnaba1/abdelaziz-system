const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { JSDOM } = require('jsdom');
const script = fs.readFileSync(path.join(__dirname, '../../wwwroot/js/supplier-contract-create.js'), 'utf8');
const tick = () => new Promise(resolve => setTimeout(resolve, 0));
const modalForm = `<form action="/Supplier/Create" data-supplier-create-form><input name="Name" value="Supplier draft"><input name="__RequestVerificationToken" value="token"><button type="submit">Create Supplier</button></form>`;
function setup() {
    const dom = new JSDOM(`<form id="contract"><select id="supplier-contract-supplier" name="SupplierId"><option value="1">Existing</option></select>
        <button type="button" data-app-modal-open="supplierCreateModal">+</button>
        <input name="Amount" value="100.00"><input name="NumberOfPayments" value="3"><input name="StartDate" value="2026-01-01"><input name="EndDate" value="2026-12-31"><input name="ProjectId" value="12"><input name="Attachment" type="file">
        <section data-contract-payments><button type="button" data-distribute-payments>Distribute</button><div data-payment-rows></div><p data-payment-total></p></section></form>
        <div id="supplierCreateModal" data-create-url="/Supplier/Create"><button data-app-modal-close>Close</button><p data-supplier-modal-error></p><div data-supplier-create-content></div></div>`, { url: 'https://example.test', runScripts: 'outside-only' });
    dom.window.eval(script);
    return dom;
}
function change(window, name, value, event = 'input') {
    const input = window.document.getElementsByName(name)[0]; input.value = value;
    input.dispatchEvent(new window.Event(event, { bubbles: true })); return input;
}
test('splits the full amount to exact cents and preserves edited rows when payment count changes', () => {
    const dom = setup(); const { window } = dom; const doc = window.document;
    try {
        assert.deepEqual(Array.from(doc.querySelectorAll('[data-payment-amount]'), i => i.value), ['33.34', '33.33', '33.33']);
        change(window, 'Payments[0].BankAccountNumber', '0000123');
        change(window, 'Payments[0].DueDate', '2026-02-02');
        change(window, 'StartDate', '2026-03-01', 'change');
        assert.equal(doc.getElementsByName('Payments[0].DueDate')[0].value, '2026-02-02');
        change(window, 'Payments[1].Amount', '40.00');
        change(window, 'NumberOfPayments', '4', 'change');
        assert.equal(doc.getElementsByName('Payments[1].Amount')[0].value, '40.00');
        assert.equal(doc.getElementsByName('Payments[0].BankAccountNumber')[0].value, '0000123');
        change(window, 'Payments[3].ChequeNumber', '000044');
        change(window, 'NumberOfPayments', '2', 'change');
        change(window, 'NumberOfPayments', '4', 'change');
        assert.equal(doc.getElementsByName('Payments[3].ChequeNumber')[0].value, '000044');
        assert.equal(doc.querySelector('[data-payment-amount]').validity.customError, true);
        doc.querySelector('[data-distribute-payments]').click();
        assert.deepEqual(Array.from(doc.querySelectorAll('[data-payment-amount]'), i => i.value), ['25.00', '25.00', '25.00', '25.00']);
        assert.equal(doc.querySelector('[data-payment-amount]').validity.customError, false);
        assert.equal(doc.getElementsByName('Payments[3].ChequeNumber')[0].value, '000044');
    } finally { window.close(); }
});
test('quick-create selects supplier safely and preserves all contract controls including file input', async () => {
    const dom = setup(); const { window } = dom; const doc = window.document;
    try {
        const attachment = doc.getElementsByName('Attachment')[0];
        change(window, 'Payments[0].ChequeNumber', '00123');
        let changes = 0; doc.querySelector('#supplier-contract-supplier').addEventListener('change', () => changes++);
        window.fetch = async (_, options) => options.method === 'POST'
            ? (assert.equal(options.body.get('__RequestVerificationToken'), 'token'), { ok: true, headers: new window.Headers({ 'content-type': 'application/json' }), json: async () => ({ supplierId: 22, supplierName: '<b>New Supplier</b>' }) })
            : { ok: true, headers: new window.Headers({ 'content-type': 'text/html' }), text: async () => modalForm };
        doc.querySelector('[data-app-modal-open]').click(); await tick();
        doc.querySelector('[data-supplier-create-form]').dispatchEvent(new window.Event('submit', { bubbles: true, cancelable: true })); await tick();
        assert.equal(doc.querySelector('#supplier-contract-supplier').value, '22');
        assert.equal(changes, 1);
        assert.equal(doc.querySelector('#supplier-contract-supplier b'), null);
        assert.equal(doc.getElementsByName('Amount')[0].value, '100.00');
        assert.equal(doc.getElementsByName('ProjectId')[0].value, '12');
        assert.equal(doc.getElementsByName('Payments[0].ChequeNumber')[0].value, '00123');
        assert.equal(doc.getElementsByName('Attachment')[0], attachment);
        assert.equal(doc.querySelector('[data-supplier-create-content]').children.length, 0);
    } finally { window.close(); }
});
test('validation failure stays in modal and leaves selected supplier and installment drafts unchanged', async () => {
    const dom = setup(); const { window } = dom; const doc = window.document;
    try {
        change(window, 'Payments[0].BankName', 'Draft bank');
        window.fetch = async (_, options) => ({ ok: options.method !== 'POST', status: options.method === 'POST' ? 422 : 200, headers: new window.Headers({ 'content-type': 'text/html' }), text: async () => modalForm });
        doc.querySelector('[data-app-modal-open]').click(); await tick();
        doc.querySelector('[data-supplier-create-form]').dispatchEvent(new window.Event('submit', { bubbles: true, cancelable: true })); await tick();
        assert.equal(doc.querySelector('#supplier-contract-supplier').value, '1');
        assert.equal(doc.getElementsByName('Payments[0].BankName')[0].value, 'Draft bank');
        assert.equal(doc.querySelector('[data-supplier-create-form] [name="Name"]').value, 'Supplier draft');
        assert.equal(doc.querySelector('[data-supplier-create-form] button').disabled, false);
    } finally { window.close(); }
});
