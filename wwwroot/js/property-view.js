(function () {
    'use strict';
    const cards = document.getElementById('propertyCards');
    const list = document.getElementById('propertyList');
    const buttons = [...document.querySelectorAll('[data-property-view]')];
    if (!cards || !list || !buttons.length || cards.dataset.viewInitialized) return;
    cards.dataset.viewInitialized = 'true';
    const storageKey = 'properties.view';

    function show(view) {
        const useList = view === 'list';
        cards.classList.toggle('hidden', useList);
        list.classList.toggle('hidden', !useList);
        buttons.forEach(button => {
            const active = button.dataset.propertyView === (useList ? 'list' : 'cards');
            button.setAttribute('aria-pressed', String(active));
            button.classList.toggle('bg-white', active);
            button.classList.toggle('shadow-sm', active);
            button.classList.toggle('text-[#0B2545]', active);
            button.classList.toggle('text-slate-500', !active);
        });
    }

    let initialView = 'cards';
    try { initialView = sessionStorage.getItem(storageKey) || initialView; } catch { /* Storage may be disabled. */ }
    show(initialView);
    buttons.forEach(button => button.addEventListener('click', () => {
        const view = button.dataset.propertyView;
        show(view);
        try { sessionStorage.setItem(storageKey, view); } catch { /* Switching still works without storage. */ }
    }));
}());
