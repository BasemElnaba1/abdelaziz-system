(function (root) {
    'use strict';

    function init(doc) {
        var documentRef = doc || root.document;
        if (!documentRef) return null;

        var section = documentRef.querySelector('[data-unit-contract-history]');
        if (!section) return null;
        if (section.dataset.historyInitialized === 'true') return null;
        section.dataset.historyInitialized = 'true';

        var tbody = section.querySelector('[data-history-tbody]');
        if (!tbody) return null;

        var sortButton = section.querySelector('[data-history-sort]');
        var statusFilter = section.querySelector('[data-history-status-filter]');
        var countBadge = section.querySelector('[data-history-count]');
        var emptyFiltered = section.querySelector('[data-history-filter-empty]');
        var allRows = Array.from(tbody.querySelectorAll('[data-history-row]'));

        function compareRows(a, b, direction) {
            var startA = a.dataset.start || '';
            var startB = b.dataset.start || '';
            if (startA !== startB) {
                return direction === 'desc'
                    ? startB.localeCompare(startA)
                    : startA.localeCompare(startB);
            }
            var idA = Number(a.dataset.id || 0);
            var idB = Number(b.dataset.id || 0);
            return direction === 'desc' ? idB - idA : idA - idB;
        }

        function applyState() {
            var dir = sortButton ? (sortButton.dataset.sortDir === 'desc' ? 'desc' : 'asc') : 'asc';
            var status = statusFilter ? statusFilter.value : 'All';

            var sorted = allRows.slice().sort(function (a, b) {
                return compareRows(a, b, dir);
            });
            tbody.replaceChildren.apply(tbody, sorted);

            var visibleCount = 0;
            sorted.forEach(function (row) {
                var matches = status === 'All' || row.dataset.status === status;
                row.hidden = !matches;
                row.classList.toggle('hidden', !matches);
                if (matches) visibleCount += 1;
            });

            if (sortButton) {
                sortButton.textContent = dir === 'desc' ? 'Newest First' : 'Oldest First';
            }
            if (countBadge) {
                countBadge.textContent = visibleCount + ' ' + (visibleCount === 1 ? 'Contract' : 'Contracts');
            }
            if (emptyFiltered) {
                emptyFiltered.classList.toggle('hidden', visibleCount > 0);
            }
        }

        if (sortButton) {
            sortButton.addEventListener('click', function () {
                sortButton.dataset.sortDir = sortButton.dataset.sortDir === 'desc' ? 'asc' : 'desc';
                applyState();
            });
        }

        if (statusFilter) {
            statusFilter.addEventListener('change', applyState);
        }

        applyState();
        return { applyState: applyState };
    }

    if (typeof document !== 'undefined') init(document);

    var api = { init: init };
    if (typeof module === 'object' && module.exports) module.exports = api;
    else root.UnitContractHistory = api;
})(typeof window !== 'undefined' ? window : globalThis);
