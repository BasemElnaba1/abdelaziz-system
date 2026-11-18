(function () {
    'use strict';
    const container = document.getElementById('PaymentWorkflow');
    const tabs = document.querySelector('[data-workflow-tabs]');
    if (!container || !tabs || container.dataset.initialized) return;
    container.dataset.initialized = 'true';
    let controller, timer, requestId = 0, pendingUrl = '', committedUrl = location.href;
    const api = window.PaymentChequeWorkflow;
    const controls = () => [...container.querySelectorAll('[data-filter]')];
    function selection() {
        const list = container.querySelector('[data-workflow-list]');
        const ready = list && (container.querySelector('[data-filter="status"]')?.value === 'ReadyForBank');
        const boxes = [...container.querySelectorAll('[data-cheque-select]')];
        const panel = container.querySelector('[data-selection-panel]');
        if (panel) panel.hidden = !ready;
        boxes.forEach(box => { box.disabled = !ready; if (!ready) box.checked = false; });
        const selected = boxes.filter(box => box.checked);
        const summary = api.selectionSummary(selected.map(box => box.closest('[data-workflow-row]').dataset));
        const total = container.querySelector('[data-selection-summary]');
        if (total) total.textContent = `${summary.count} selected · AED ${(summary.cents / 100).toLocaleString(undefined, {minimumFractionDigits: 2, maximumFractionDigits: 2})}`;
        const error = container.querySelector('[data-selection-error]');
        if (error) error.textContent = summary.error;
        const submit = container.querySelector('[data-create-batch]');
        if (submit) submit.disabled = !summary.count || !!summary.error;
        const all = container.querySelector('[data-select-visible]');
        if (all) { all.disabled = !ready || !boxes.length; all.checked = !!boxes.length && selected.length === boxes.length; all.indeterminate = !!selected.length && selected.length < boxes.length; }
    }
    function initialize(url) {
        const params = new URL(url).searchParams;
        const list = container.querySelector('[data-workflow-list]');
        controls().forEach(control => {
            const value = params.get(control.dataset.filter) ?? (control.dataset.filter === 'status' ? list?.dataset.initialStatus || '' : '');
            control.value = value === 'all' ? '' : value;
        });
        container.querySelectorAll('.batch-filter').forEach(button => {
            const active = button.dataset.status === (params.get('batchStatus') || '');
            button.setAttribute('aria-pressed', String(active));
            button.classList.toggle('btn-primary', active); button.classList.toggle('btn-outline', !active);
        });
        const stage = container.querySelector('[data-stage]')?.dataset.stage || 'all';
        tabs.querySelectorAll('a').forEach(tab => {
            const active = (new URL(tab.href).searchParams.get('stage') || 'all') === stage;
            if (active) tab.setAttribute('aria-current', 'page'); else tab.removeAttribute('aria-current');
            tab.classList.toggle('btn-primary', active); tab.classList.toggle('btn-outline', !active);
        });
        selection();
    }
    async function navigate(value, push = true) {
        clearTimeout(timer);
        const url = new URL(value, location.href); url.searchParams.delete('partial');
        if (pendingUrl === url.href || (push && !pendingUrl && url.href === committedUrl)) return;
        controller?.abort(); controller = new AbortController();
        const id = ++requestId; pendingUrl = url.href;
        container.setAttribute('aria-busy', 'true');
        let loading = container.querySelector('[data-workflow-loading]');
        if (!loading) { loading = document.createElement('p'); loading.dataset.workflowLoading = ''; loading.className = 'px-5 py-4 text-sm text-slate-500'; loading.setAttribute('role', 'status'); container.prepend(loading); }
        loading.textContent = 'Loading workflow…';
        try {
            const requestUrl = new URL(url); requestUrl.searchParams.set('partial', 'true');
            const response = await fetch(requestUrl, {signal: controller.signal, headers: {'X-Requested-With': 'XMLHttpRequest'}});
            if (!response.ok || response.redirected) throw new Error('Unable to load this workflow. Please retry.');
            const html = await response.text();
            if (id !== requestId) return;
            const template = document.createElement('template'); template.innerHTML = html;
            if (!template.content.querySelector('[data-stage]')) throw new Error('Unable to load this workflow. Please refresh to sign in again.');
            container.replaceChildren(template.content);
            if (push && url.href !== committedUrl) history.pushState(null, '', url);
            committedUrl = url.href;
            initialize(url);
        } catch (error) {
            if (error.name !== 'AbortError' && id === requestId) {
                loading.textContent = error.message; loading.setAttribute('role', 'alert');
                const retry = document.createElement('button'); retry.type = 'button'; retry.className = 'btn btn-outline btn-sm ml-3'; retry.textContent = 'Retry';
                retry.addEventListener('click', () => navigate(url, push), {once: true}); loading.append(retry);
            }
        } finally {
            if (id === requestId) { pendingUrl = ''; container.setAttribute('aria-busy', 'false'); }
        }
    }
    function filterUrl() {
        const url = new URL(location.href); url.searchParams.set('page', '1');
        const values = Object.fromEntries(controls().map(control => [control.dataset.filter, control.value]));
        const error = api.filterError(values);
        const message = container.querySelector('[data-filter-error]');
        if (message) { message.textContent = error; message.classList.toggle('hidden', !error); }
        if (error) return null;
        controls().forEach(control => {
            const key = control.dataset.filter;
            if (control.value) url.searchParams.set(key, control.value);
            else if (key === 'status') url.searchParams.set(key, 'all');
            else url.searchParams.delete(key);
        });
        return url;
    }
    tabs.addEventListener('click', event => {
        const link = event.target.closest('a');
        if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey || event.button !== 0) return;
        event.preventDefault();
        const url = new URL(location.href);
        const stage = new URL(link.href).searchParams.get('stage');
        if (stage) url.searchParams.set('stage', stage); else url.searchParams.delete('stage');
        url.searchParams.delete('status'); url.searchParams.delete('batchStatus'); url.searchParams.set('page', '1');
        navigate(url);
    });
    container.addEventListener('click', event => {
        const page = event.target.closest('[data-page-link]');
        if (page && !event.ctrlKey && !event.metaKey && !event.shiftKey && !event.altKey && event.button === 0) { event.preventDefault(); navigate(page.href); }
        const batch = event.target.closest('.batch-filter');
        if (batch) { const url = new URL(location.href); url.searchParams.set('batchStatus', batch.dataset.status); url.searchParams.set('page', '1'); navigate(url); }
        if (event.target.closest('[data-reset-filters]')) { controls().forEach(control => control.value = ''); const url = filterUrl(); if (url) navigate(url); }
        if (event.target.closest('[data-clear-selection]')) { container.querySelectorAll('[data-cheque-select]').forEach(box => box.checked = false); selection(); }
    });
    container.addEventListener('input', event => {
        if (!event.target.matches('input[data-filter]')) return;
        clearTimeout(timer); timer = setTimeout(() => { const url = filterUrl(); if (url) navigate(url); }, 350);
    });
    container.addEventListener('change', event => {
        if (event.target.matches('[data-page-size]')) navigate(event.target.value);
        if (event.target.matches('select[data-filter], input[type="date"][data-filter]')) { const url = filterUrl(); if (url) navigate(url); }
        if (event.target.matches('[data-select-visible]')) container.querySelectorAll('[data-cheque-select]:not(:disabled)').forEach(box => box.checked = event.target.checked);
        if (event.target.matches('[data-select-visible], [data-cheque-select]')) selection();
    });
    container.addEventListener('submit', event => {
        if (!event.target.matches('[data-batch-selection]')) return;
        selection(); if (container.getAttribute('aria-busy') === 'true' || container.querySelector('[data-create-batch]').disabled) event.preventDefault();
    });
    window.addEventListener('popstate', () => navigate(location.href, false));
    initialize(location.href);
}());
