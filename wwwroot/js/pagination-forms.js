(function () {
    'use strict';

    // Normal MVC navigation only; the Payment Workflow has its own scoped controller.
    document.addEventListener('submit', function (event) {
        const form = event.target;
        if (!form.matches('form[method="get"]') || form.closest('#PaymentWorkflow') || !document.querySelector('[data-pagination]')) return;
        const params = new Map([...new URLSearchParams(location.search)].map(([key, value]) => [key.toLowerCase(), value]));
        for (const name of ['pageSize', 'sort']) {
            if (params.has(name.toLowerCase()) && ![...form.elements].some(element => element.name.toLowerCase() === name.toLowerCase())) {
                const input = document.createElement('input');
                input.type = 'hidden';
                input.name = name;
                input.value = params.get(name.toLowerCase());
                form.append(input);
            }
        }
        [...form.elements].filter(element => element.name.toLowerCase() === 'page').forEach(page => { page.value = '1'; });
    });

    let controller = null;
    let requestId = 0;

    function getTables(root) {
        return [...root.querySelectorAll('main table')].filter(table => !table.closest('#PaymentWorkflow'));
    }

    function setLoading(busy) {
        const targets = [
            ...getTables(document),
            document.getElementById('propertyCards'),
            document.querySelector('[data-pagination]')
        ].filter(Boolean);

        for (const el of targets) {
            if (busy) {
                el.setAttribute('aria-busy', 'true');
                el.classList.add('opacity-60', 'pointer-events-none');
            } else {
                el.removeAttribute('aria-busy');
                el.classList.remove('opacity-60', 'pointer-events-none');
            }
        }
    }

    async function navigate(urlString, push = true) {
        const url = new URL(urlString, location.href);
        if (controller) controller.abort();
        controller = new AbortController();
        const id = ++requestId;
        setLoading(true);

        try {
            const response = await fetch(url.href, {
                signal: controller.signal,
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (!response.ok || response.redirected) {
                if (id === requestId) window.location.assign(url.href);
                return;
            }

            const html = await response.text();
            if (id !== requestId) return;

            const nextDoc = new DOMParser().parseFromString(html, 'text/html');
            const currentPager = document.querySelector('[data-pagination]');
            const nextPager = nextDoc.querySelector('[data-pagination]');
            if (!currentPager || !nextPager) {
                window.location.assign(url.href);
                return;
            }

            let updatedAnyList = false;
            const currentCards = document.getElementById('propertyCards');
            const nextCards = nextDoc.getElementById('propertyCards');
            if (currentCards && nextCards) {
                currentCards.innerHTML = nextCards.innerHTML;
                updatedAnyList = true;
            }

            const currentTables = getTables(document);
            const nextTables = getTables(nextDoc);
            if (currentTables.length > 0 && currentTables.length === nextTables.length) {
                currentTables.forEach((table, index) => {
                    table.innerHTML = nextTables[index].innerHTML;
                });
                updatedAnyList = true;
            }

            if (!updatedAnyList) {
                window.location.assign(url.href);
                return;
            }

            document.querySelectorAll('[id$="ResultCount"]').forEach(el => {
                const nextEl = nextDoc.getElementById(el.id);
                if (nextEl) el.textContent = nextEl.textContent;
            });

            document.querySelectorAll('[id$="NoResults"]').forEach(el => {
                const nextEl = nextDoc.getElementById(el.id);
                if (nextEl) el.className = nextEl.className;
            });

            currentPager.replaceWith(document.importNode(nextPager, true));

            if (push && url.href !== location.href) {
                history.pushState({ ajaxPagination: true }, '', url.href);
            }

            const scrollTarget = currentTables[0] || currentCards;
            if (scrollTarget && typeof scrollTarget.getBoundingClientRect === 'function' && typeof scrollTarget.scrollIntoView === 'function') {
                if (scrollTarget.getBoundingClientRect().top < 0) {
                    scrollTarget.scrollIntoView({ behavior: 'smooth', block: 'start' });
                }
            }
        } catch (error) {
            if (error && error.name === 'AbortError') return;
            if (id === requestId) window.location.assign(url.href);
        } finally {
            if (id === requestId) {
                controller = null;
                setLoading(false);
            }
        }
    }

    document.addEventListener('click', function (event) {
        const link = event.target.closest('a[data-page-link]');
        if (!link || event.defaultPrevented || link.closest('#PaymentWorkflow')) return;
        if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey || event.button !== 0) return;
        event.preventDefault();
        navigate(link.href, true);
    });

    document.addEventListener('change', function (event) {
        const select = event.target.closest('select[data-page-size]');
        if (!select || select.closest('#PaymentWorkflow') || !select.value) return;
        navigate(select.value, true);
    });

    window.addEventListener('popstate', function () {
        if (!document.querySelector('[data-pagination]') || document.getElementById('PaymentWorkflow')) return;
        navigate(location.href, false);
    });
}());
