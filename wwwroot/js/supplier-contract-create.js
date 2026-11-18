(() => {
    'use strict';
    const schedule = document.querySelector('[data-contract-payments]');
    if (!schedule || schedule.dataset.initialized) return;
    schedule.dataset.initialized = 'true';
    const form = schedule.closest('form');
    const amount = form.querySelector('[name="Amount"]');
    const count = form.querySelector('[name="NumberOfPayments"]');
    const start = form.querySelector('[name="StartDate"]');
    const end = form.querySelector('[name="EndDate"]');
    const rows = schedule.querySelector('[data-payment-rows]');
    const totalLabel = schedule.querySelector('[data-payment-total]');
    const cache = Array.from(rows.children);
    let customAmounts = cache.length > 0;
    cache.forEach(row => { const due = row.querySelector('[name$=".DueDate"]'); if (due) due.dataset.edited = 'true'; });
    const refreshDates = () => {
        const first = Date.parse(start.value + 'T00:00:00Z'); const last = Date.parse(end.value + 'T00:00:00Z');
        const dueDates = Array.from(rows.querySelectorAll('[name$=".DueDate"]'));
        if (!Number.isFinite(first) || !Number.isFinite(last) || last < first) return;
        dueDates.forEach((input, index) => {
            if (!input.dataset.edited) input.value = new Date(first + (last - first) * index / dueDates.length).toISOString().slice(0, 10);
        });
    };
    const cents = value => /^\d+(\.\d{1,2})?$/.test(value) ? Math.round(Number(value) * 100) : NaN;
    const updateTotal = () => {
        const values = Array.from(rows.querySelectorAll('[data-payment-amount]'));
        const total = values.reduce((sum, input) => sum + cents(input.value), 0);
        const matches = total === cents(amount.value);
        totalLabel.textContent = `Installment total: ${Number.isFinite(total) ? (total / 100).toFixed(2) : '—'} AED${matches ? '' : ' — must equal the contract amount.'}`;
        values[0]?.setCustomValidity(matches ? '' : 'Installment amounts must equal the contract amount.');
    };
    const distribute = () => {
        const values = Array.from(rows.querySelectorAll('[data-payment-amount]'));
        const total = cents(amount.value);
        if (!Number.isFinite(total) || !values.length) return updateTotal();
        const base = Math.floor(total / values.length);
        values.forEach((input, index) => { input.value = ((base + (index < total % values.length ? 1 : 0)) / 100).toFixed(2); });
        updateTotal();
    };
    const render = () => {
        const number = Number(count.value);
        if (!Number.isInteger(number) || number < 1 || number > 120) return;
        for (let index = cache.length; index < number; index++) {
            const row = document.createElement('fieldset');
            row.className = 'rounded-xl border border-slate-200 p-4';
            row.dataset.paymentRow = '';
            const legend = document.createElement('legend'); legend.className = 'font-semibold'; legend.textContent = `Payment ${index + 1}`;
            const grid = document.createElement('div'); grid.className = 'grid gap-3 sm:grid-cols-2';
            for (const [key, labelText, type, max] of [['Amount', 'Amount', 'number'], ['DueDate', 'Due Date', 'date'], ['BankName', 'Bank Name', 'text', 200], ['BankAccountNumber', 'Bank Account Number', 'text', 100], ['ChequeNumber', 'Cheque Number', 'text', 100]]) {
                const label = document.createElement('label'); label.className = 'form-field'; label.textContent = labelText;
                const input = document.createElement('input'); input.name = `Payments[${index}].${key}`; input.type = type; input.className = 'input';
                if (max) input.maxLength = max;
                if (key === 'Amount') { input.dataset.paymentAmount = ''; input.min = '0.01'; input.max = '999999999999.99'; input.step = '0.01'; input.required = true; }
                if (key === 'DueDate') {
                    input.required = true;
                    input.value = start.value;
                }
                label.append(input); grid.append(label);
            }
            row.append(legend, grid); cache.push(row);
        }
        rows.replaceChildren(...cache.slice(0, number));
        refreshDates();
        if (!customAmounts) distribute(); else updateTotal();
    };
    start.addEventListener('change', refreshDates);
    end.addEventListener('change', refreshDates);
    count.addEventListener('change', render);
    amount.addEventListener('input', () => customAmounts ? updateTotal() : distribute());
    rows.addEventListener('input', event => { if (event.target.matches('[name$=".DueDate"]')) event.target.dataset.edited = 'true'; if (event.target.matches('[data-payment-amount]')) { customAmounts = true; updateTotal(); } });
    schedule.querySelector('[data-distribute-payments]').addEventListener('click', () => { customAmounts = false; distribute(); });
    form.addEventListener('submit', event => { updateTotal(); if (!form.reportValidity()) event.preventDefault(); });
    render();

    const modal = document.getElementById('supplierCreateModal');
    const content = modal.querySelector('[data-supplier-create-content]');
    const error = modal.querySelector('[data-supplier-modal-error]');
    const supplier = document.getElementById('supplier-contract-supplier');
    const opener = document.querySelector('[data-app-modal-open="supplierCreateModal"]');
    let loading = false;
    const prepare = () => {
        if (window.jQuery?.validator?.unobtrusive) window.jQuery.validator.unobtrusive.parse(content);
        content.querySelector('[autofocus]')?.focus();
    };
    opener?.addEventListener('click', async () => {
        if (content.querySelector('form') || loading) return;
        loading = true; error.textContent = '';
        try {
            const response = await fetch(modal.dataset.createUrl, { headers: { 'X-Requested-With': 'XMLHttpRequest' }, credentials: 'same-origin' });
            if (!response.ok || !response.headers.get('content-type')?.includes('text/html')) throw new Error();
            content.innerHTML = await response.text(); prepare();
        } catch { error.textContent = 'Unable to load supplier creation. Close and reopen to retry.'; }
        finally { loading = false; }
    });
    content.addEventListener('submit', async event => {
        const supplierForm = event.target.closest('[data-supplier-create-form]');
        if (!supplierForm) return;
        event.preventDefault();
        const button = supplierForm.querySelector('[type="submit"]');
        if (button.disabled) return;
        if (window.jQuery?.fn.valid && !window.jQuery(supplierForm).valid()) return;
        button.disabled = true; error.textContent = '';
        try {
            const response = await fetch(supplierForm.action, { method: 'POST', body: new FormData(supplierForm), credentials: 'same-origin', headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (response.ok && response.headers.get('content-type')?.includes('application/json')) {
                const result = await response.json();
                if (!result.supplierId) throw new Error();
                supplier.add(new Option(result.supplierName, String(result.supplierId), true, true));
                supplier.value = String(result.supplierId);
                supplier.dispatchEvent(new Event('change', { bubbles: true }));
                modal.querySelector('[data-app-modal-close]').click();
                content.replaceChildren(); opener.focus();
            } else if (response.status === 422) { content.innerHTML = await response.text(); prepare(); }
            else throw new Error();
        } catch { error.textContent = 'Supplier creation could not be completed. Please try again.'; }
        finally { button.disabled = false; }
    });
})();
