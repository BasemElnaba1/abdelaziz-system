(function (root) {
    'use strict';

    var TOAST_HOST_ID = 'contract-tenant-toast-host';
    var DEFAULT_SUBMIT_TEXT = 'Create Tenant';

    function init(doc) {
        var documentRef = doc || root.document;
        if (!documentRef) return null;

        var modal = documentRef.getElementById('tenantCreateModal');
        var content = modal && modal.querySelector('[data-tenant-create-content]');
        var tenantSelect = documentRef.querySelector('[data-contract-tenant-select]');
        var openButton = documentRef.querySelector('[data-tenant-modal-open]');
        var tenantsUrl = modal && modal.getAttribute('data-tenants-url');
        if (!modal || !content || !tenantSelect) return null;
        if (modal.dataset.tenantModalInitialized === 'true') return null;
        modal.dataset.tenantModalInitialized = 'true';

        var win = documentRef.defaultView || root;
        var isSubmitting = false;

        function setSubmitIdle(button) {
            if (!button) return;
            button.disabled = false;
            button.removeAttribute('disabled');
            button.setAttribute('aria-busy', 'false');
            button.textContent = DEFAULT_SUBMIT_TEXT;
        }

        function setSubmitLoading(button) {
            if (!button) return;
            button.disabled = true;
            button.setAttribute('aria-busy', 'true');
            button.replaceChildren();
            var spinner = documentRef.createElement('span');
            spinner.className = 'spinner h-4 w-4 border-2';
            spinner.setAttribute('aria-hidden', 'true');
            var label = documentRef.createElement('span');
            label.textContent = 'Creating...';
            button.append(spinner, label);
        }

        function clearModalError() {
            var banner = content.querySelector('[data-tenant-modal-error]');
            if (banner) {
                banner.textContent = '';
                banner.classList.add('hidden');
            }
        }

        function showModalError(message) {
            var text = message || 'Tenant creation could not be completed. Please try again.';
            var banner = content.querySelector('[data-tenant-modal-error]');
            if (!banner) {
                var form = content.querySelector('[data-tenant-create-form]');
                if (form) {
                    banner = documentRef.createElement('div');
                    banner.setAttribute('data-tenant-modal-error', '');
                    banner.setAttribute('role', 'alert');
                    banner.className = 'mx-5 mt-5 rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700 sm:mx-7';
                    form.prepend(banner);
                }
            }
            if (banner) {
                banner.textContent = text;
                banner.classList.remove('hidden');
                if (typeof banner.scrollIntoView === 'function') {
                    banner.scrollIntoView({ block: 'nearest' });
                }
            } else {
                var summary = content.querySelector('[data-valmsg-summary="true"]');
                if (summary) summary.textContent = text;
            }
        }

        function showSuccessToast(tenantName) {
            var host = documentRef.getElementById(TOAST_HOST_ID);
            if (!host) {
                host = documentRef.createElement('div');
                host.id = TOAST_HOST_ID;
                host.className = 'fixed right-4 top-20 z-50 flex w-full max-w-sm flex-col gap-2 pointer-events-none';
                documentRef.body.appendChild(host);
            }

            var toast = documentRef.createElement('div');
            toast.className = 'toast pointer-events-auto border-emerald-200 bg-emerald-50 text-emerald-900';
            toast.setAttribute('data-app-toast', '');
            toast.setAttribute('role', 'status');
            toast.setAttribute('aria-live', 'polite');

            var body = documentRef.createElement('div');
            body.className = 'flex-1';
            var title = documentRef.createElement('p');
            title.className = 'text-sm font-semibold text-emerald-950';
            title.textContent = tenantName
                ? 'Tenant "' + tenantName + '" created and selected.'
                : 'Tenant created and selected.';
            body.appendChild(title);

            var dismissButton = documentRef.createElement('button');
            dismissButton.type = 'button';
            dismissButton.className = 'shrink-0 rounded-md p-1 text-emerald-700 transition-colors hover:text-emerald-950';
            dismissButton.setAttribute('data-app-dismiss', 'toast');
            dismissButton.setAttribute('aria-label', 'Dismiss');
            dismissButton.textContent = '✕';
            dismissButton.addEventListener('click', function (event) {
                event.stopPropagation();
                if (toast.parentElement) toast.parentElement.removeChild(toast);
            });

            toast.append(body, dismissButton);
            host.appendChild(toast);

            win.setTimeout(function () {
                if (toast.parentElement) toast.parentElement.removeChild(toast);
            }, 4500);
        }

        function openModal() {
            clearModalError();
            modal.classList.remove('hidden');
            documentRef.body.classList.add('overflow-hidden');
            var focus = function () {
                var focusTarget = content.querySelector('[autofocus], input:not([type="hidden"]), select, textarea, button');
                if (focusTarget) focusTarget.focus();
            };
            if (typeof win.requestAnimationFrame === 'function') win.requestAnimationFrame(focus);
            else focus();
        }

        function closeModal() {
            modal.classList.add('hidden');
            documentRef.body.classList.remove('overflow-hidden');
            if (openButton) openButton.focus();
        }

        if (openButton) {
            openButton.addEventListener('click', function (event) {
                event.preventDefault();
                event.stopPropagation();
                openModal();
            });
        }

        modal.addEventListener('click', function (event) {
            var isCloseAction = event.target === modal || Boolean(event.target.closest('[data-app-modal-close]'));
            if (!isCloseAction) return;
            event.preventDefault();
            event.stopPropagation();
            if (typeof event.stopImmediatePropagation === 'function') event.stopImmediatePropagation();
            if (!isSubmitting) closeModal();
        });

        documentRef.addEventListener('keydown', function (event) {
            if (event.key === 'Escape' && !modal.classList.contains('hidden')) {
                event.preventDefault();
                event.stopPropagation();
                if (typeof event.stopImmediatePropagation === 'function') event.stopImmediatePropagation();
                if (!isSubmitting) closeModal();
            }
        }, true);

        function updateTenantFields() {
            var type = content.querySelector('#tenantType');
            if (!type) return;
            var person = type.value === '1';
            content.querySelectorAll('[data-person-fields]').forEach(function (el) { el.classList.toggle('hidden', !person); });
            content.querySelectorAll('[data-company-fields]').forEach(function (el) { el.classList.toggle('hidden', person); });
            ['PassportNo', 'IdNo'].forEach(function (id) {
                var field = content.querySelector('#' + id);
                if (field) field.required = person;
            });
            ['TrnNo', 'LicinseNo'].forEach(function (id) {
                var field = content.querySelector('#' + id);
                if (field) field.required = !person;
            });
        }

        function prepareForm() {
            updateTenantFields();
            if (win.jQuery
                && win.jQuery.validator
                && win.jQuery.validator.unobtrusive) {
                win.jQuery.validator.unobtrusive.parse(content);
            }
        }

        function selectTenant(tenantId, tenantName) {
            var value = String(tenantId);
            var selectedOption = null;
            Array.from(tenantSelect.options).forEach(function (option) {
                var isSelected = option.value === value;
                option.selected = isSelected;
                if (isSelected) option.setAttribute('selected', 'selected');
                else option.removeAttribute('selected');
                if (isSelected) selectedOption = option;
            });

            if (!selectedOption) {
                selectedOption = new win.Option(tenantName || ('Tenant #' + value), value, true, true);
                tenantSelect.add(selectedOption);
            }

            tenantSelect.value = value;
            selectedOption.selected = true;
        }

        function rememberTenant(tenantId, tenantName) {
            if (!win.history || !win.history.replaceState) return;
            var state = win.history.state || {};
            state.contractCreatedTenant = {
                id: String(tenantId),
                name: tenantName
            };
            win.history.replaceState(state, documentRef.title, win.location.href);
        }

        function restoreRememberedTenant() {
            var remembered = win.history
                && win.history.state
                && win.history.state.contractCreatedTenant;
            if (!remembered || !remembered.id || !documentRef.body.contains(tenantSelect)) return;
            selectTenant(remembered.id, remembered.name);
        }

        async function refreshTenantOptions(selectedId, selectedName) {
            if (!tenantsUrl) return;
            var response = await win.fetch(tenantsUrl, {
                credentials: 'same-origin',
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (!response.ok || response.redirected) return;
            var payload = await response.json();
            var list = Array.isArray(payload)
                ? payload
                : (Array.isArray(payload && (payload.items || payload.Items))
                    ? (payload.items || payload.Items)
                    : null);
            if (!list) return;

            tenantSelect.innerHTML = '<option value="">Select a tenant</option>';
            list.forEach(function (tenant) {
                var id = tenant && (tenant.id ?? tenant.Id);
                if (id === undefined || id === null) return;
                var name = (tenant && (tenant.name ?? tenant.Name)) || ('Tenant #' + id);
                var phoneNo = (tenant && (tenant.phoneNo ?? tenant.PhoneNo)) || '';
                var option = documentRef.createElement('option');
                option.value = String(id);
                option.textContent = name;
                if (phoneNo) option.dataset.phone = String(phoneNo);
                tenantSelect.appendChild(option);
            });
            selectTenant(selectedId, selectedName);
        }

        restoreRememberedTenant();

        content.addEventListener('change', function (event) {
            if (event.target.id === 'tenantType') updateTenantFields();
        });

        content.addEventListener('submit', async function (event) {
            var form = event.target.closest('[data-tenant-create-form]');
            if (!form) return;
            event.preventDefault();

            var submit = form.querySelector('[data-tenant-create-submit]');
            if (!submit || isSubmitting || submit.disabled) return;
            if (win.jQuery && typeof win.jQuery.fn.valid === 'function' && !win.jQuery(form).valid()) return;

            isSubmitting = true;
            clearModalError();
            form.setAttribute('aria-busy', 'true');
            setSubmitLoading(submit);

            try {
                var fetchOptions = {
                    method: 'POST',
                    body: new win.FormData(form),
                    credentials: 'same-origin',
                    headers: { 'X-Requested-With': 'XMLHttpRequest' }
                };
                var response = await win.fetch(form.action, fetchOptions);
                var contentType = response.headers.get('content-type') || '';

                if (response.ok && contentType.includes('application/json')) {
                    var result = await response.json();
                    var newTenantId = result && (result.tenantId ?? result.TenantId);
                    var newTenantName = result && (result.tenantName ?? result.TenantName);
                    if (!newTenantId) throw new Error('The created tenant ID was not returned.');

                    rememberTenant(newTenantId, newTenantName);
                    selectTenant(newTenantId, newTenantName);

                    try {
                        await refreshTenantOptions(newTenantId, newTenantName);
                    } catch {
                        // Keep the newly selected tenant option even if list refresh fails.
                    }

                    tenantSelect.dispatchEvent(new win.Event('change', { bubbles: true }));
                    if (win.jQuery && typeof win.jQuery.fn.valid === 'function') {
                        win.jQuery(tenantSelect).valid();
                    }

                    form.reset();
                    clearModalError();
                    setSubmitIdle(submit);
                    form.setAttribute('aria-busy', 'false');
                    isSubmitting = false;
                    prepareForm();
                    closeModal();
                    showSuccessToast(newTenantName);
                    return;
                }

                if (response.status === 422 && contentType.includes('text/html')) {
                    content.innerHTML = await response.text();
                    prepareForm();
                    var fieldErrors = Array.from(content.querySelectorAll('.field-validation-error, .validation-summary-errors li'))
                        .map(function (el) { return (el.textContent || '').trim(); })
                        .filter(Boolean);
                    if (fieldErrors.length > 0) {
                        showModalError(fieldErrors.join(' '));
                    }
                    var focusTarget = content.querySelector('.input-validation-error, [aria-invalid="true"], [autofocus], input:not([type="hidden"]), select, textarea');
                    if (focusTarget) focusTarget.focus();
                    return;
                }

                var errorMessage = '';
                if (contentType.includes('application/json')) {
                    try {
                        var errorPayload = await response.json();
                        errorMessage = (errorPayload && (errorPayload.message || errorPayload.Message)) || '';
                    } catch {
                        errorMessage = '';
                    }
                }
                showModalError(errorMessage || 'Tenant creation could not be completed. Please try again.');
            } catch {
                showModalError('Tenant creation could not be completed. Please try again.');
            } finally {
                isSubmitting = false;
                var currentForm = content.querySelector('[data-tenant-create-form]');
                if (currentForm) currentForm.setAttribute('aria-busy', 'false');
                setSubmitIdle(content.querySelector('[data-tenant-create-submit]'));
            }
        });

        prepareForm();
        return { openModal: openModal, closeModal: closeModal };
    }

    if (typeof document !== 'undefined') init(document);

    var api = { init: init };
    if (typeof module === 'object' && module.exports) module.exports = api;
    else root.ContractTenantModal = api;
})(typeof window !== 'undefined' ? window : globalThis);
