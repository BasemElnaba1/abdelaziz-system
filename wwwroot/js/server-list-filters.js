(function () {
    'use strict';
    const controls = [...document.querySelectorAll('[data-list-filter]')];
    if (!controls.length) return;
    const params = new URLSearchParams(location.search);
    controls.forEach(control => control.value = params.get(control.dataset.listFilter) || '');
    let timer;
    function apply() {
        const url = new URL(location.href); url.searchParams.set('page', '1');
        controls.forEach(control => { if (control.value) url.searchParams.set(control.dataset.listFilter, control.value); else url.searchParams.delete(control.dataset.listFilter); });
        location.assign(url);
    }
    controls.forEach(control => control.addEventListener(control.tagName === 'INPUT' ? 'input' : 'change', () => { clearTimeout(timer); timer = setTimeout(apply, control.tagName === 'INPUT' ? 400 : 0); }));
    document.querySelectorAll('[data-reset-list-filters]').forEach(button => button.addEventListener('click', () => { controls.forEach(control => control.value = ''); apply(); }));
}());
