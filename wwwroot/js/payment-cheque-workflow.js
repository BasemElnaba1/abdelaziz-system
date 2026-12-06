(function (root) {
    'use strict';
    const text = value => String(value ?? '').trim().toLocaleLowerCase();
    function filterError(filters) {
        if (filters.min !== '' && filters.max !== '' && Number(filters.min) > Number(filters.max))
            return 'Minimum amount must not exceed maximum amount.';
        if (filters.from && filters.to && filters.from > filters.to)
            return 'Due From must be on or before Due Through.';
        return '';
    }
    function matches(row, filters) {
        if (filterError(filters)) return false;
        for (const key of ['tenant', 'contract', 'location', 'cheque'])
            if (filters[key] && !text(row[key]).includes(text(filters[key]))) return false;
        if (filters.q && !text(filters.q).split(/\s+/).every(term => text(row.search).includes(term))) return false;
        if (filters.status && (filters.status === 'Upcoming' ? row.upcoming !== 'true'
            : filters.status === 'ReadyForBank' ? row.ready !== 'true'
            : filters.status === 'CashOnHand' ? row.cashOnHand !== 'true'
            : filters.status === 'TransferredToBank' ? row.cashTransferred !== 'true'
            : row.status !== filters.status)) return false;
        if (filters.method && row.method !== filters.method) return false;
        if (filters.property && row.property !== filters.property) return false;
        if (filters.unit && row.unit !== filters.unit) return false;
        if (filters.account && row.account !== filters.account) return false;
        if (filters.min !== '' && filters.min != null && Number(row.amount) < Number(filters.min)) return false;
        if (filters.max !== '' && filters.max != null && Number(row.amount) > Number(filters.max)) return false;
        if ((filters.from || filters.to) && !row.due) return false;
        if (filters.from && row.due < filters.from) return false;
        if (filters.to && row.due > filters.to) return false;
        return true;
    }
    function selectionSummary(rows) {
        const accounts = new Set(rows.map(row => row.account));
        return {
            count: rows.length,
            cents: rows.reduce((sum, row) => sum + Math.round(Number(row.amount) * 100), 0),
            error: rows.some(row => !row.account)
                ? 'A selected cheque has no project bank account. Assign its account before submission.'
                : accounts.size > 1 ? 'One batch must use one project bank account. Filter by account or adjust your selection.' : ''
        };
    }
    function retainVisibleSelection(rows) {
        rows.forEach(row => { if (!row.visible || row.ready !== 'true') row.selected = false; });
        return rows.filter(row => row.selected);
    }
    function selectVisible(rows, selected) {
        rows.forEach(row => { row.selected = selected && row.visible && row.ready === 'true'; });
        return rows.filter(row => row.selected);
    }
    function initialize(container) {
        const controls = Array.from(container.querySelectorAll('[data-filter]'));
        const rows = Array.from(container.querySelectorAll('[data-workflow-row]'));
        const inputs = Object.fromEntries(controls.map(control => [control.dataset.filter, control]));
        const accountOptions = container.querySelector('[data-account-options]');
        if (accountOptions) {
            const accounts = new Map(rows.filter(row => row.dataset.account).map(row => [row.dataset.account, row.dataset.accountName]));
            [...accounts].sort((a, b) => a[1].localeCompare(b[1])).forEach(([id, name]) => accountOptions.add(new Option(name || 'Account #' + id, id)));
        }
        const selectionPanel = container.querySelector('[data-selection-panel]');
        const selectAll = container.querySelector('[data-select-visible]');
        const createBatch = container.querySelector('[data-create-batch]');
        const checkboxes = Array.from(container.querySelectorAll('[data-cheque-select]'));
        const stages = Array.from(container.querySelectorAll('[data-status-target]'));
        let timer;
        const filters = () => Object.fromEntries(controls.map(control => [control.dataset.filter, control.value.trim()]));
        function loadUrl() {
            const params = new URLSearchParams(root.location.search);
            controls.forEach(control => {
                const key = control.dataset.filter;
                const value = params.get(key) ?? (key === 'status' ? container.dataset.initialStatus || '' : '');
                control.value = value === 'all' && key === 'status' ? '' : value;
                if (control.tagName === 'SELECT' && control.selectedIndex < 0) control.value = '';
            });
        }
        function updateSelection() {
            const readyView = inputs.status?.value === 'ReadyForBank';
            if (selectionPanel) selectionPanel.hidden = !readyView;
            const state = checkboxes.map(box => ({...box.closest('[data-workflow-row]').dataset, box,
                visible: !box.closest('[data-workflow-row]').hidden && readyView, selected: box.checked}));
            const selected = retainVisibleSelection(state);
            state.forEach(row => { row.box.checked = row.selected; row.box.disabled = !row.visible; });
            const summary = selectionSummary(selected);
            if (selectAll) {
                const visible = state.filter(row => row.visible);
                selectAll.disabled = visible.length === 0;
                selectAll.checked = visible.length > 0 && selected.length === visible.length;
                selectAll.indeterminate = selected.length > 0 && selected.length < visible.length;
                container.querySelector('[data-selection-summary]').textContent = `${summary.count} selected · AED ${(summary.cents / 100).toLocaleString(undefined, {minimumFractionDigits: 2, maximumFractionDigits: 2})}`;
                container.querySelector('[data-selection-error]').textContent = summary.error;
                createBatch.disabled = !summary.count || !!summary.error;
            }
        }
        function apply(updateUrl = true) {
            clearTimeout(timer);
            const current = filters();
            const error = filterError(current);
            const errorElement = container.querySelector('[data-filter-error]');
            errorElement.hidden = !error;
            errorElement.classList.toggle('hidden', !error);
            errorElement.textContent = error;
            let count = 0;
            rows.forEach(row => { row.hidden = !matches(row.dataset, current); if (!row.hidden) count++; });
            container.querySelector('[data-result-count]').textContent = `${count} of ${rows.length} ${container.dataset.workflowList} shown`;
            const empty = container.querySelector('[data-no-results]');
            if (empty) {
                const hideEmpty = count > 0 || empty.dataset.emptyList === 'true';
                empty.hidden = hideEmpty;
                empty.classList.toggle('hidden', hideEmpty);
            }
            stages.forEach(stage => {
                const active = stage.dataset.statusTarget === current.status;
                stage.setAttribute('aria-pressed', String(active));
                stage.classList.toggle('btn-primary', active);
                stage.classList.toggle('btn-outline', !active);
            });
            updateSelection();
            if (updateUrl) {
                const url = new URL(root.location.href);
                controls.forEach(control => {
                    const key = control.dataset.filter;
                    if (current[key]) url.searchParams.set(key, current[key]);
                    else if (key === 'status' && (container.dataset.workflowList === 'cheques' || container.dataset.initialStatus)) url.searchParams.set(key, 'all');
                    else url.searchParams.delete(key);
                });
                root.history.replaceState(null, '', url);
            }
        }
        controls.forEach(control => {
            control.addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(apply, 100); });
            control.addEventListener('change', () => apply());
        });
        stages.forEach(stage => stage.addEventListener('click', () => { inputs.status.value = stage.dataset.statusTarget; apply(); }));
        container.querySelector('[data-reset-filters]').addEventListener('click', () => { controls.forEach(control => control.value = ''); apply(); });
        checkboxes.forEach(box => box.addEventListener('change', updateSelection));
        selectAll?.addEventListener('change', () => {
            const selected = selectAll.checked;
            const state = checkboxes.map(box => ({box, ...box.closest('[data-workflow-row]').dataset,
                visible: !box.closest('[data-workflow-row]').hidden && !box.disabled, selected: box.checked}));
            selectVisible(state, selected);
            state.forEach(row => row.box.checked = row.selected);
            updateSelection();
        });
        container.querySelector('[data-clear-selection]')?.addEventListener('click', () => { checkboxes.forEach(box => box.checked = false); updateSelection(); });
        container.querySelector('[data-batch-selection]')?.addEventListener('submit', event => {
            apply();
            if (createBatch.disabled) event.preventDefault();
        });
        root.addEventListener('popstate', () => { loadUrl(); apply(false); });
        loadUrl();
        apply(false);
    }
    const api = {matches, filterError, selectionSummary, retainVisibleSelection, selectVisible};
    if (typeof module !== 'undefined' && module.exports) module.exports = api;
    root.PaymentChequeWorkflow = api;
    if (root.document) root.document.querySelectorAll('[data-workflow-list]:not([data-server-paged])').forEach(initialize);
}(typeof window === 'undefined' ? globalThis : window));
