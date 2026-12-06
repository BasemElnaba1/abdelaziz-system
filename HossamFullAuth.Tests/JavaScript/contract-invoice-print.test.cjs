const test = require('node:test');
const assert = require('node:assert/strict');
const { JSDOM } = require('jsdom');
const {
    buildInvoiceData,
    renderInvoice,
    preparePrintableMarkup,
    init
} = require('../../wwwroot/js/contract-invoice-print.js');

function makeRowHtml(n, date, amount, bank, cheque) {
    return `<tr>
        <td><input type="date" name="item.Date" value="${date}"></td>
        <td><input type="number" name="item.Amount" value="${amount}"></td>
        <td>
            <input name="item.Chqeue.BankName" value="${bank}">
            <input name="item.Chqeue.ChequeNo" value="${cheque}">
        </td>
    </tr>`;
}

function buildCreateDom({ tenantPhoneAttr = false, rowCount = 2 } = {}) {
    const rowsHtml = Array.from({ length: rowCount }, (_, i) =>
        makeRowHtml(i + 1, '2026-12-01', 10000 + i * 1000, `Bank ${i + 1}`, `CHQ-${101 + i}`)
    ).join('');

    const dom = new JSDOM(`<!DOCTYPE html><body>
        <main role="main" class="app-shell-main">
            <button type="button" data-contract-preview-invoice>Preview Invoice</button>
            <button type="button" data-contract-print-invoice>Print Invoice</button>
            <input id="CreateDate" value="2026-12-01" type="hidden">
            <select id="TenantId" data-contract-tenant-select>
                <option value="">Select a tenant</option>
                <option value="7" ${tenantPhoneAttr ? 'data-phone="+971501112233"' : ''} selected>Omar Ali</option>
            </select>
            <select id="contractProject">
                <option value="5" selected>Al Falah Tower</option>
            </select>
            <select id="contractUnit">
                <option value="12" selected>104</option>
            </select>
            <input id="StartDate" value="2026-12-01">
            <input id="EndDate" value="2027-11-30">
            <select id="TypeOfPayment"><option value="0" selected>Cheque</option><option value="1">Cash</option></select>
            <div id="paymentSchedule"><table><tbody>${rowsHtml}</tbody></table></div>

            <div id="invoice-print-root" class="modal-overlay hidden">
                <div class="modal-panel">
                    <div class="modal-header" data-invoice-no-print>
                        <input type="checkbox" checked data-invoice-pad-toggle />
                        <button type="button" data-invoice-add-row>+ Add Row</button>
                        <button type="button" data-invoice-lang-toggle data-current-lang="en">العربية (RTL)</button>
                        <button type="button" data-contract-invoice-print-trigger>Print Invoice</button>
                        <button type="button" data-contract-invoice-close>Close</button>
                    </div>
                    <div data-contract-invoice-container>
                        <article dir="ltr" data-contract-invoice-sheet data-invoice-lang="en" class="contract-invoice-sheet">
                            <header>
                                <p data-invoice-field="companyName" contenteditable="true"></p>
                                <h1 data-invoice-i18n="title">Rental Contract &amp; Acknowledgement</h1>
                                <p data-invoice-i18n="subtitle">Contract Confirmation &amp; Cheques Receipt Document (Without Tax Number)</p>
                            </header>
                            <table><tbody>
                                <tr><th data-invoice-i18n="ownerNameLabel">Owner</th><td data-invoice-field="ownerName" contenteditable="true"></td><th data-invoice-i18n="ownerPhoneLabel">Owner Phone</th><td data-invoice-field="ownerPhone" contenteditable="true"></td></tr>
                                <tr><th data-invoice-i18n="tenantNameLabel">Tenant</th><td data-invoice-field="tenantName" contenteditable="true"></td><th data-invoice-i18n="tenantPhoneLabel">Tenant Phone</th><td data-invoice-field="tenantPhone" contenteditable="true"></td></tr>
                                <tr><th data-invoice-i18n="unitNumberLabel">Unit</th><td data-invoice-field="unitNumber" contenteditable="true"></td><th data-invoice-i18n="propertyLocationLabel">Property</th><td data-invoice-field="propertyLocation" contenteditable="true"></td></tr>
                                <tr><th data-invoice-i18n="startDateLabel">Start</th><td data-invoice-field="startDate" contenteditable="true"></td><th data-invoice-i18n="endDateLabel">End</th><td data-invoice-field="endDate" contenteditable="true"></td></tr>
                                <tr><th data-invoice-i18n="issueDateLabel">Issue</th><td data-invoice-field="issueDate" contenteditable="true"></td></tr>
                            </tbody></table>
                            <table><tbody data-invoice-cheques></tbody></table>
                            <p><strong data-invoice-i18n="declarationLabel">Declaration:</strong><span data-invoice-declaration-body contenteditable="true">Default</span></p>
                        </article>
                    </div>
                </div>
            </div>
        </main>
        <script type="application/json" id="contractInvoiceLookupData">${JSON.stringify({
            companyName: 'Horizon Properties LLC',
            projects: {
                '5': {
                    name: 'Al Falah Tower',
                    location: 'Al Falah Tower — Abu Dhabi',
                    ownerName: 'Khalid Al Mansoori',
                    ownerPhone: '+971509998877'
                }
            },
            tenants: tenantPhoneAttr ? {} : {
                '7': { name: 'Omar Ali', phone: '+971504445566' }
            }
        })}</script>
    </body>`, { url: 'https://example.test/Contract/Create' });

    const { window } = dom;
    let printCalls = 0;
    let lastPrintedHtml = '';
    const originalCreateElement = window.document.createElement.bind(window.document);
    window.document.createElement = tagName => {
        const el = originalCreateElement(tagName);
        if (String(tagName).toLowerCase() === 'iframe') {
            const fakeWin = {
                focus: () => {},
                print: () => {
                    printCalls += 1;
                    lastPrintedHtml = el.contentDocument ? el.contentDocument.documentElement.outerHTML : '';
                }
            };
            Object.defineProperty(el, 'contentWindow', {
                configurable: true,
                get: () => fakeWin
            });
        }
        return el;
    };
    window.print = () => { printCalls += 1; };
    window.setTimeout = fn => { fn(); return 1; };
    window.requestAnimationFrame = cb => cb();
    init(window.document);
    return {
        window,
        document: window.document,
        getPrintCalls: () => printCalls,
        getLastPrintedHtml: () => lastPrintedHtml
    };
}

test('reparents #invoice-print-root directly under body and supports >6 dynamic cheque rows', () => {
    const { document } = buildCreateDom({ rowCount: 8 });
    const rootModal = document.getElementById('invoice-print-root');
    assert.equal(rootModal.parentElement, document.body);

    const sheet = document.querySelector('[data-contract-invoice-sheet]');
    const data = buildInvoiceData(document);
    renderInvoice(document, sheet, data);

    const rows = Array.from(sheet.querySelectorAll('[data-invoice-cheques] tr'));
    assert.equal(rows.length, 8);
    assert.equal(rows[7].children[0].textContent, '8');
    assert.equal(rows[7].children[1].textContent, 'CHQ-108');
});

test('supports preview mode, add/remove rows, empty-row padding toggle, EN/AR switch, and direct print', () => {
    const { document, getPrintCalls, getLastPrintedHtml } = buildCreateDom({ tenantPhoneAttr: true, rowCount: 2 });

    // Open Preview & Edit mode
    document.querySelector('[data-contract-preview-invoice]').click();
    const modal = document.getElementById('invoice-print-root');
    const sheet = document.querySelector('[data-contract-invoice-sheet]');
    assert.equal(modal.classList.contains('hidden'), false);
    assert.equal(document.body.classList.contains('contract-invoice-printing'), true);
    assert.equal(document.querySelector('[data-invoice-field="tenantPhone"]').textContent, '+971501112233');
    assert.equal(sheet.querySelectorAll('[data-invoice-cheques] tr').length, 6);

    // Toggle "Pad to 6 rows" off -> trims empty trailing rows down to 2 filled rows
    const padToggle = document.querySelector('[data-invoice-pad-toggle]');
    padToggle.checked = false;
    padToggle.dispatchEvent(new document.defaultView.Event('change', { bubbles: true }));
    assert.equal(sheet.querySelectorAll('[data-invoice-cheques] tr').length, 2);

    // Add Row adds row 3, Remove Row removes row 1 and renumbers remaining rows to 1..2
    document.querySelector('[data-invoice-add-row]').click();
    assert.equal(sheet.querySelectorAll('[data-invoice-cheques] tr').length, 3);
    sheet.querySelector('[data-invoice-remove-row]').click();
    const afterRemove = Array.from(sheet.querySelectorAll('[data-invoice-cheques] tr'));
    assert.equal(afterRemove.length, 2);
    assert.equal(afterRemove[0].children[0].textContent, '1');
    assert.equal(afterRemove[0].children[1].textContent, 'CHQ-102');

    // Toggle EN -> AR (RTL) and back to EN (LTR)
    const langBtn = document.querySelector('[data-invoice-lang-toggle]');
    langBtn.click();
    assert.equal(sheet.getAttribute('dir'), 'rtl');
    assert.equal(sheet.querySelector('[data-invoice-i18n="title"]').textContent, 'عقد إيجار وإقرار استلام');
    langBtn.click();
    assert.equal(sheet.getAttribute('dir'), 'ltr');
    assert.equal(sheet.querySelector('[data-invoice-i18n="title"]').textContent, 'Rental Contract & Acknowledgement');

    // Printable markup strips contenteditable & remove buttons
    const printableHtml = preparePrintableMarkup(sheet);
    assert.equal(printableHtml.includes('contenteditable'), false);
    assert.equal(printableHtml.includes('data-invoice-remove-row'), false);

    // Trigger print from modal toolbar and direct Print Invoice button
    document.querySelector('[data-contract-invoice-print-trigger]').click();
    assert.equal(getPrintCalls(), 1);
    assert.match(getLastPrintedHtml(), /Rental Contract &amp; Acknowledgement/);
    assert.equal(getLastPrintedHtml().includes('contenteditable'), false);
    document.querySelector('[data-contract-invoice-close]').click();
    assert.equal(modal.classList.contains('hidden'), true);

    document.querySelector('[data-contract-print-invoice]').click();
    assert.equal(modal.classList.contains('hidden'), true);
    assert.equal(getPrintCalls(), 2);
});
