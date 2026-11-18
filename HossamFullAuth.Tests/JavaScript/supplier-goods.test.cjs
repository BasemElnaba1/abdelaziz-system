const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { JSDOM } = require('jsdom');
const script = fs.readFileSync(path.join(__dirname, '../../wwwroot/js/supplier-goods.js'), 'utf8');
const tick = () => new Promise(resolve => setTimeout(resolve, 0));
function setup(ok) {
    const dom = new JSDOM('<form id="review"><input name="amount" value="125"><div id="required-goods" data-next-index="2"></div></form><form id="quick-good-form" action="/SupplierPortal/SaveGood"><input name="Name"><input name="__RequestVerificationToken" value="token"><p data-good-error></p><button>Add Good</button></form>', { url: 'https://example.test', runScripts: 'outside-only' });
    dom.window.fetch = async (_, options) => {
        assert.equal(options.body.get('__RequestVerificationToken'), 'token');
        return { ok, json: async () => ({ id: 7, name: '<b>Valve</b>', price: 8.5 }) };
    };
    dom.window.eval(script);
    return dom;
}
test('quick add selects the new good, escapes its name and preserves the review estimate', async () => {
    const dom = setup(true);
    try {
        const doc = dom.window.document;
        doc.querySelector('#quick-good-form').dispatchEvent(new dom.window.Event('submit', { cancelable: true }));
        await tick();
        assert.equal(doc.querySelector('[name="goods[2].GoodId"]').value, '7');
        assert.equal(doc.querySelector('[name="goods[2].Selected"]').checked, true);
        assert.equal(doc.querySelector('[name="goods[2].Quantity"]').value, '1');
        assert.equal(doc.querySelector('[name="amount"]').value, '125');
        assert.equal(doc.querySelector('#required-goods b'), null);
        assert.equal(doc.querySelector('#required-goods').dataset.nextIndex, '3');
    } finally { dom.window.close(); }
});
test('failed quick add leaves the review untouched and allows retry', async () => {
    const dom = setup(false);
    try {
        const doc = dom.window.document;
        doc.querySelector('#quick-good-form').dispatchEvent(new dom.window.Event('submit', { cancelable: true }));
        await tick();
        assert.equal(doc.querySelector('#required-goods').children.length, 0);
        assert.equal(doc.querySelector('[name="amount"]').value, '125');
        assert.equal(doc.querySelector('button').disabled, false);
        assert.match(doc.querySelector('[data-good-error]').textContent, /Unable to add/);
    } finally { dom.window.close(); }
});
