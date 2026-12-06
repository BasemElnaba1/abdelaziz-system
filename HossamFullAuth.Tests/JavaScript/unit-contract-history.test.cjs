const test = require('node:test');
const assert = require('node:assert/strict');
const { JSDOM } = require('jsdom');
const { init } = require('../../wwwroot/js/unit-contract-history.js');

function buildDom() {
    const dom = new JSDOM(`<!DOCTYPE html><body>
        <section data-unit-contract-history>
            <div>
                <span data-history-count>3 Contracts</span>
                <button type="button" data-history-sort data-sort-dir="asc">Oldest First</button>
                <select data-history-status-filter>
                    <option value="All">All Statuses</option>
                    <option value="Active">Active</option>
                    <option value="Upcoming">Upcoming</option>
                    <option value="Expired">Expired</option>
                    <option value="Terminated">Terminated</option>
                </select>
            </div>
            <table>
                <tbody data-history-tbody>
                    <tr data-history-row data-id="1" data-start="2024-01-01" data-status="Expired"><td>INV-1</td></tr>
                    <tr data-history-row data-id="2" data-start="2025-01-01" data-status="Terminated"><td>INV-2</td></tr>
                    <tr data-history-row data-id="3" data-start="2026-06-01" data-status="Active"><td>INV-3</td></tr>
                </tbody>
            </table>
            <p data-history-filter-empty class="hidden">Empty</p>
        </section>
    </body>`);

    init(dom.window.document);
    return { document: dom.window.document, window: dom.window };
}

test('toggles sort order between Oldest First and Newest First and filters by status', () => {
    const { document, window } = buildDom();
    const tbody = document.querySelector('[data-history-tbody]');
    const sortBtn = document.querySelector('[data-history-sort]');
    const filter = document.querySelector('[data-history-status-filter]');
    const count = document.querySelector('[data-history-count]');
    const emptyMsg = document.querySelector('[data-history-filter-empty]');

    // Initial oldest-first order
    assert.deepEqual(
        Array.from(tbody.querySelectorAll('tr')).map(r => r.dataset.id),
        ['1', '2', '3']
    );
    assert.equal(sortBtn.textContent, 'Oldest First');
    assert.equal(count.textContent, '3 Contracts');

    // Toggle to Newest First
    sortBtn.click();
    assert.equal(sortBtn.textContent, 'Newest First');
    assert.deepEqual(
        Array.from(tbody.querySelectorAll('tr')).map(r => r.dataset.id),
        ['3', '2', '1']
    );

    // Filter to Active
    filter.value = 'Active';
    filter.dispatchEvent(new window.Event('change', { bubbles: true }));
    assert.equal(count.textContent, '1 Contract');
    assert.equal(emptyMsg.classList.contains('hidden'), true);
    const visibleIds = Array.from(tbody.querySelectorAll('tr'))
        .filter(r => !r.hidden)
        .map(r => r.dataset.id);
    assert.deepEqual(visibleIds, ['3']);

    // Filter to status with 0 matches shows empty message
    filter.value = 'Upcoming';
    filter.dispatchEvent(new window.Event('change', { bubbles: true }));
    assert.equal(count.textContent, '0 Contracts');
    assert.equal(emptyMsg.classList.contains('hidden'), false);
});
