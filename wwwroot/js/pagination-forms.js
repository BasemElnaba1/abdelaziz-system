(function () {
    // Normal MVC navigation only; the Payment Workflow has its own scoped controller.
    document.addEventListener('submit', function (event) {
        const form = event.target;
        if (!form.matches('form[method="get"]') || form.closest('#PaymentWorkflow') || !document.querySelector('[data-pagination]')) return;
        const params = new Map([...new URLSearchParams(location.search)].map(([key, value]) => [key.toLowerCase(), value]));
        for (const name of ['pageSize', 'sort']) {
            if (params.has(name.toLowerCase()) && ![...form.elements].some(element => element.name.toLowerCase() === name.toLowerCase())) {
                const input = document.createElement('input'); input.type = 'hidden'; input.name = name; input.value = params.get(name.toLowerCase()); form.append(input);
            }
        }
        [...form.elements].filter(element => element.name.toLowerCase() === 'page').forEach(page => page.value = '1');
    });
}());
