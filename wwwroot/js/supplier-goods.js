(() => {
    'use strict';
    const form = document.getElementById('quick-good-form');
    const list = document.getElementById('required-goods');
    if (!form || !list) return;
    form.addEventListener('submit', async event => {
        event.preventDefault();
        const button = form.querySelector('button');
        const error = form.querySelector('[data-good-error]');
        button.disabled = true; error.textContent = '';
        try {
            const response = await fetch(form.action, { method: 'POST', body: new FormData(form), headers: { Accept: 'application/json' } });
            if (!response.ok) throw new Error('Unable to add the good. Check the details and try again.');
            const good = await response.json();
            const index = Number(list.dataset.nextIndex);
            const row = document.createElement('div'); row.className = 'flex items-center gap-2 rounded-lg bg-slate-50 p-2';
            const id = document.createElement('input'); id.type = 'hidden'; id.name = `goods[${index}].GoodId`; id.value = good.id;
            const label = document.createElement('label'); label.className = 'flex min-w-0 flex-1 items-center gap-2 text-sm';
            const selected = document.createElement('input'); selected.type = 'checkbox'; selected.name = `goods[${index}].Selected`; selected.value = 'true'; selected.checked = true;
            const name = document.createElement('span'); name.textContent = good.name;
            label.append(selected, name);
            const quantity = document.createElement('input'); quantity.type = 'number'; quantity.name = `goods[${index}].Quantity`; quantity.value = '1'; quantity.min = '1'; quantity.max = '10000'; quantity.className = 'input w-20'; quantity.setAttribute('aria-label', `Quantity for ${good.name}`);
            row.append(id, label, quantity); list.append(row); list.dataset.nextIndex = index + 1;
            form.reset(); quantity.focus();
        } catch (failure) { error.textContent = failure.message; }
        finally { button.disabled = false; }
    });
})();
