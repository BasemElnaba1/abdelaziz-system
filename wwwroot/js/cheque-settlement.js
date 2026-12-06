(function (root) {
    'use strict';

    function initReturnForm(form) {
        if (!form) return;
        const category = form.querySelector('[data-return-reason-category]');
        const customWrapper = form.querySelector('[data-return-reason-custom-wrapper]');
        const customInput = form.querySelector('[data-return-reason-custom]');
        if (!category || !customWrapper || !customInput) return;

        function sync() {
            const isOther = category.value === 'Other';
            customWrapper.hidden = !isOther;
            customWrapper.classList.toggle('hidden', !isOther);
            customInput.required = isOther;
            if (!isOther) {
                customInput.setCustomValidity('');
            }
        }

        category.addEventListener('change', sync);
        sync();
    }

    function initSettlementForm(form) {
        if (!form) return;
        const radios = Array.from(form.querySelectorAll('[data-settlement-method-radio]'));
        const cards = Array.from(form.querySelectorAll('[data-settlement-method-card]'));
        const panels = Array.from(form.querySelectorAll('[data-settlement-panel]'));
        const accountSelect = form.querySelector('[data-settlement-account]');
        const submitLabel = form.querySelector('[data-settlement-submit]');
        const defaultBankId = form.dataset.defaultBankAccountId || '';
        const defaultCashId = form.dataset.defaultCashAccountId || defaultBankId;
        let userTouchedAccount = false;

        accountSelect?.addEventListener('change', () => {
            userTouchedAccount = true;
        });

        function selectedMethod() {
            const checked = radios.find(radio => radio.checked);
            return checked ? checked.value : 'BankTransfer';
        }

        function syncPanels(isMethodChange) {
            const method = selectedMethod();

            cards.forEach(card => {
                const active = card.dataset.settlementMethodCard === method;
                card.classList.toggle('border-navy-900', active);
                card.classList.toggle('bg-blue-50/70', active);
                card.classList.toggle('ring-2', active);
                card.classList.toggle('ring-navy-900/15', active);
                card.classList.toggle('border-slate-200', !active);
                card.classList.toggle('bg-white', !active);
            });

            panels.forEach(panel => {
                const allowed = (panel.dataset.settlementPanel || '').split(',').map(s => s.trim());
                const visible = allowed.includes(method);
                panel.hidden = !visible;
                panel.classList.toggle('hidden', !visible);

                panel.querySelectorAll('input, select, textarea').forEach(control => {
                    control.disabled = !visible;
                    if (control.dataset.requiredWhenVisible === 'true') {
                        control.required = visible;
                    }
                });
            });

            if (isMethodChange && accountSelect && !userTouchedAccount) {
                if (method === 'Cash' && defaultCashId) {
                    accountSelect.value = defaultCashId;
                } else if (method === 'BankTransfer' && defaultBankId) {
                    accountSelect.value = defaultBankId;
                }
            }

            if (submitLabel) {
                submitLabel.textContent = method === 'BankTransfer' ? 'Record Bank Transfer Settlement'
                    : method === 'Cash' ? 'Record Cash Settlement'
                    : method === 'ReplacementCheque' ? 'Create Replacement Cheque'
                    : 'Re-deposit Cheque to Bank';
            }
        }

        radios.forEach(radio => {
            radio.addEventListener('change', () => syncPanels(true));
        });

        syncPanels(false);
    }

    if (root.document) {
        root.document.querySelectorAll('[data-cheque-return-form]').forEach(initReturnForm);
        root.document.querySelectorAll('[data-cheque-settlement-form]').forEach(initSettlementForm);
    }
}(typeof window === 'undefined' ? globalThis : window));
