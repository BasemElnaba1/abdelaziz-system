const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const { JSDOM } = require('jsdom');
const script = fs.readFileSync('wwwroot/js/site.js', 'utf8');
function setup(body) {
    const dom = new JSDOM(body, { runScripts: 'outside-only' });
    let resize;
    dom.window.matchMedia = () => ({ addEventListener: (_, callback) => { resize = callback; } });
    dom.window.eval(script);
    return { window: dom.window, document: dom.window.document, resize: () => resize({ matches: true }) };
}
test('mobile navigation opens, closes on Escape with focus restored, and resets on desktop', () => {
    const { window, document, resize } = setup('<button data-app-mobile-toggle aria-expanded="false">Menu</button><nav data-app-mobile-panel class="hidden"><a href="#page">Page</a></nav>');
    const button = document.querySelector('button');
    const panel = document.querySelector('nav');
    button.click();
    assert.equal(button.getAttribute('aria-expanded'), 'true');
    assert.equal(panel.classList.contains('hidden'), false);
    document.querySelector('a').focus();
    document.dispatchEvent(new window.KeyboardEvent('keydown', { key: 'Escape' }));
    assert.equal(document.activeElement, button);
    assert.equal(button.getAttribute('aria-expanded'), 'false');
    button.click(); resize();
    assert.equal(panel.classList.contains('hidden'), true);
    button.click(); document.querySelector('a').click();
    assert.equal(panel.classList.contains('hidden'), true);
    window.close();
});
test('scroll regions preserve table controls and existing wrappers without nesting', () => {
    const { window, document } = setup('<main><form><table><tbody><tr><td><input name="amount" value="125"></td></tr></tbody></table></form><div class="overflow-x-auto"><table><tbody><tr><td>Data</td></tr></tbody></table></div></main>');
    assert.equal(document.querySelectorAll('.table-scroll').length, 1);
    assert.equal(document.querySelectorAll('[role="region"][tabindex="0"]').length, 2);
    assert.equal(new window.FormData(document.querySelector('form')).get('amount'), '125');
    assert.equal(document.querySelector('.overflow-x-auto').children.length, 1);
    window.close();
});
test('chart tooltips support keyboard focus, Escape and newly inserted chart points', () => {
    const { window, document } = setup('<main></main>');
    const point = document.createElement('div');
    point.tabIndex = 0;
    point.setAttribute('data-chart-tooltip', 'Revenue AED 123,456.00 <safe text>');
    document.querySelector('main').appendChild(point);
    point.focus();
    const tooltip = document.querySelector('[role="tooltip"]');
    assert.equal(tooltip.textContent, 'Revenue AED 123,456.00 <safe text>');
    assert.equal(tooltip.children.length, 0);
    assert.equal(point.getAttribute('aria-describedby'), tooltip.id);
    document.dispatchEvent(new window.KeyboardEvent('keydown', { key: 'Escape' }));
    assert.equal(tooltip.classList.contains('hidden'), true);
    assert.equal(point.hasAttribute('aria-describedby'), false);
    point.click();
    assert.equal(tooltip.classList.contains('hidden'), false);
    document.body.click();
    assert.equal(tooltip.classList.contains('hidden'), true);
    window.close();
});
