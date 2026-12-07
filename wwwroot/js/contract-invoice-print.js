(function (root) {
    'use strict';

    var MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
    var MINIMUM_CHEQUE_ROWS = 6;

    var TRANSLATIONS = {
        en: {
            dir: 'ltr',
            toggleLabel: 'العربية (RTL)',
            companyFallback: 'Real Estate Management',
            declarationBody: 'Both parties confirm the accuracy of the details stated above and commit to the rental terms throughout the specified contract duration. The tenant also acknowledges delivering the cheques listed in the table above in favor of the owner for the rent value of the mentioned unit.',
            labels: {
                title: 'Rental Contract & Acknowledgement',
                subtitle: 'Contract Confirmation & Cheques Receipt Document (Without Tax Number)',
                partiesHeader: 'Parties Details',
                ownerNameLabel: 'Owner (Landlord) Name:',
                ownerPhoneLabel: 'Owner Phone Number:',
                tenantNameLabel: 'Tenant Name:',
                tenantPhoneLabel: 'Tenant Phone Number:',
                propertyHeader: 'Property Unit & Contract Duration',
                unitNumberLabel: 'Unit Number:',
                propertyLocationLabel: 'Property Name / Location:',
                startDateLabel: 'Contract Start Date:',
                endDateLabel: 'Contract End Date:',
                issueDateLabel: 'Contract Issue Date:',
                chequesHeader: 'Cheques Details',
                colChequeNumber: 'Cheque Number',
                colChequeDate: 'Cheque Date (Due Date)',
                colChequeAmount: 'Cheque Amount',
                colDrawnBank: 'Drawn Bank',
                declarationLabel: 'Declaration:',
                ownerSig: 'Owner Signature',
                tenantSig: 'Tenant Signature',
                companyStamp: 'Real Estate Company Stamp',
                footerTitle: 'Rental Contract & Acknowledgement',
                footerPage: 'Page 1 of 1'
            }
        },
        ar: {
            dir: 'rtl',
            toggleLabel: 'English (LTR)',
            companyFallback: 'إدارة العقارات',
            declarationBody: 'يقر الطرفان بصحة البيانات المذكورة أعلاه والالتزام بشروط الإيجار طوال مدة العقد المحددة، كما يقر المستأجر بتسليم الشيكات الموضحة بالجدول أعلاه لصالح المالك مقابل القيمة الإيجارية للوحدة المذكورة.',
            labels: {
                title: 'عقد إيجار وإقرار استلام',
                subtitle: 'مستند تأكيد العقد واستلام الشيكات (بدون رقم ضريبي)',
                partiesHeader: 'بيانات الأطراف',
                ownerNameLabel: 'اسم المالك (المؤجر):',
                ownerPhoneLabel: 'رقم هاتف المالك:',
                tenantNameLabel: 'اسم المستأجر:',
                tenantPhoneLabel: 'رقم هاتف المستأجر:',
                propertyHeader: 'بيانات الوحدة ومدة العقد',
                unitNumberLabel: 'رقم الوحدة:',
                propertyLocationLabel: 'اسم العقار / الموقع:',
                startDateLabel: 'تاريخ بداية العقد:',
                endDateLabel: 'تاريخ نهاية العقد:',
                issueDateLabel: 'تاريخ تحرير العقد:',
                chequesHeader: 'بيانات الشيكات',
                colChequeNumber: 'رقم الشيك',
                colChequeDate: 'تاريخ الشيك (الاستحقاق)',
                colChequeAmount: 'قيمة الشيك',
                colDrawnBank: 'البنك المسحوب عليه',
                declarationLabel: 'إقرار:',
                ownerSig: 'توقيع المالك',
                tenantSig: 'توقيع المستأجر',
                companyStamp: 'ختم شركة العقارات',
                footerTitle: 'عقد إيجار وإقرار استلام',
                footerPage: 'صفحة 1 من 1'
            }
        }
    };

    function formatDisplayDate(value) {
        if (!value) return '—';
        var trimmed = String(value).trim();
        var iso = /^(\d{4})-(\d{2})-(\d{2})/.exec(trimmed);
        if (iso && MONTHS[Number(iso[2]) - 1]) {
            return iso[3] + ' ' + MONTHS[Number(iso[2]) - 1] + ' ' + Number(iso[1]);
        }
        var us = /^(\d{1,2})\/(\d{1,2})\/(\d{4})/.exec(trimmed);
        if (us && MONTHS[Number(us[1]) - 1]) {
            return String(us[2]).padStart(2, '0') + ' ' + MONTHS[Number(us[1]) - 1] + ' ' + Number(us[3]);
        }
        return trimmed || '—';
    }

    function formatAed(value) {
        var number = Number(value);
        if (!Number.isFinite(number) || value === '' || value === null || value === undefined) return '';
        return 'AED ' + number.toLocaleString('en-US', {
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        });
    }

    function readLookup(doc) {
        var node = doc.getElementById('contractInvoiceLookupData');
        if (!node || !node.textContent) return { companyName: '', projects: {}, tenants: {} };
        try {
            var parsed = JSON.parse(node.textContent);
            return parsed && typeof parsed === 'object' ? parsed : { companyName: '', projects: {}, tenants: {} };
        } catch {
            return { companyName: '', projects: {}, tenants: {} };
        }
    }

    function selectedOptionText(select) {
        if (!select || select.selectedIndex < 0) return '';
        var option = select.options[select.selectedIndex];
        if (!option || !option.value) return '';
        return (option.textContent || '').trim();
    }

    function buildInvoiceData(doc, lookupOverride) {
        var lookup = lookupOverride || readLookup(doc);
        var projects = lookup.projects || {};
        var tenants = lookup.tenants || {};

        var tenantSelect = doc.getElementById('TenantId') || doc.querySelector('[data-contract-tenant-select]');
        var projectSelect = doc.getElementById('contractProject');
        var unitSelect = doc.getElementById('contractUnit');
        var startInput = doc.getElementById('StartDate');
        var endInput = doc.getElementById('EndDate');
        var issueInput = doc.getElementById('CreateDate');
        var methodSelect = doc.getElementById('TypeOfPayment');

        var tenantId = tenantSelect && tenantSelect.value ? String(tenantSelect.value) : '';
        var tenantInfo = (tenantId && tenants[tenantId]) || {};
        var tenantOption = tenantSelect && tenantSelect.selectedIndex >= 0
            ? tenantSelect.options[tenantSelect.selectedIndex]
            : null;
        var tenantName = tenantInfo.name || selectedOptionText(tenantSelect);
        var tenantPhone = tenantInfo.phone || (tenantOption && tenantOption.dataset && tenantOption.dataset.phone) || '';

        var projectId = projectSelect && projectSelect.value ? String(projectSelect.value) : '';
        var projectInfo = (projectId && projects[projectId]) || {};
        var propertyLocation = projectInfo.location || projectInfo.name || selectedOptionText(projectSelect);

        var chequeRows = [];
        var isChequeMethod = !methodSelect || methodSelect.value === '0';
        var scheduleRows = doc.querySelectorAll('#paymentSchedule tbody tr');
        scheduleRows.forEach(function (row) {
            var bankInput = row.querySelector('[name="item.Chqeue.BankName"]');
            var chequeInput = row.querySelector('[name="item.Chqeue.ChequeNo"]');
            var dateInput = row.querySelector('[name="item.Date"]');
            var amountInput = row.querySelector('[name="item.Amount"]');
            var rowMethodSelect = row.querySelector('[name="item.TypeOfPayment"]');

            var rowUsesCheque = rowMethodSelect
                ? rowMethodSelect.value === '0'
                : (isChequeMethod || (chequeInput && !chequeInput.disabled && !chequeInput.readOnly));
            if (!rowUsesCheque) return;

            chequeRows.push({
                chequeNumber: chequeInput ? chequeInput.value.trim() : '',
                dueDate: dateInput && dateInput.value ? formatDisplayDate(dateInput.value) : '',
                amount: amountInput && amountInput.value ? formatAed(amountInput.value) : '',
                drawnBank: bankInput ? bankInput.value.trim() : ''
            });
        });

        var unitNames = [];
        doc.querySelectorAll('[data-unit-multiselect] [data-unit-chip-label]').forEach(function (chip) {
            var chipText = (chip.textContent || '').trim();
            if (chipText && unitNames.indexOf(chipText) === -1) {
                unitNames.push(chipText);
            }
        });
        if (unitNames.length === 0) {
            var primaryUnitText = selectedOptionText(unitSelect);
            if (primaryUnitText) unitNames.push(primaryUnitText);
        }

        return {
            companyName: lookup.companyName || 'Real Estate Management',
            ownerName: projectInfo.ownerName || '',
            ownerPhone: projectInfo.ownerPhone || '',
            tenantName: tenantName,
            tenantPhone: tenantPhone,
            unitNumber: unitNames.join(', '),
            propertyLocation: propertyLocation,
            startDate: formatDisplayDate(startInput && startInput.value),
            endDate: formatDisplayDate(endInput && endInput.value),
            issueDate: formatDisplayDate(issueInput && issueInput.value),
            cheques: chequeRows
        };
    }

    function createChequeTr(doc, rowNumber, item) {
        var tr = doc.createElement('tr');

        var numTd = doc.createElement('td');
        numTd.className = 'border border-[#94A3B8] px-2 py-2 text-center font-medium text-[#334155]';
        numTd.textContent = String(rowNumber);

        var editableClass = 'border border-[#94A3B8] px-3 py-2 text-[#0F172A] hover:bg-sky-50/60 focus:bg-sky-50 focus:outline-none focus:ring-1 focus:ring-inset focus:ring-[#1E3A5F]/40 print:bg-transparent print:ring-0';

        var chequeNoTd = doc.createElement('td');
        chequeNoTd.className = editableClass;
        chequeNoTd.setAttribute('contenteditable', 'true');
        chequeNoTd.setAttribute('data-cheque-cell', 'chequeNumber');
        chequeNoTd.textContent = item.chequeNumber || '';

        var dueTd = doc.createElement('td');
        dueTd.className = editableClass;
        dueTd.setAttribute('contenteditable', 'true');
        dueTd.setAttribute('data-cheque-cell', 'dueDate');
        dueTd.textContent = item.dueDate || '';

        var amountTd = doc.createElement('td');
        amountTd.className = 'border border-[#94A3B8] px-3 py-2 text-end font-medium text-[#0F172A] hover:bg-sky-50/60 focus:bg-sky-50 focus:outline-none focus:ring-1 focus:ring-inset focus:ring-[#1E3A5F]/40 print:bg-transparent print:ring-0';
        amountTd.setAttribute('contenteditable', 'true');
        amountTd.setAttribute('data-cheque-cell', 'amount');
        amountTd.textContent = item.amount || '';

        var bankTd = doc.createElement('td');
        bankTd.className = 'border border-[#94A3B8] px-3 py-2 text-[#0F172A]';
        var wrap = doc.createElement('div');
        wrap.className = 'flex items-center justify-between gap-2 print:block';

        var bankSpan = doc.createElement('span');
        bankSpan.className = 'min-w-0 flex-1 rounded px-0.5 hover:bg-sky-50/60 focus:bg-sky-50 focus:outline-none focus:ring-1 focus:ring-inset focus:ring-[#1E3A5F]/40 print:block print:bg-transparent print:p-0 print:ring-0';
        bankSpan.setAttribute('contenteditable', 'true');
        bankSpan.setAttribute('data-cheque-cell', 'drawnBank');
        bankSpan.textContent = item.drawnBank || '';

        var removeBtn = doc.createElement('button');
        removeBtn.type = 'button';
        removeBtn.setAttribute('data-invoice-remove-row', '');
        removeBtn.title = 'Remove row';
        removeBtn.setAttribute('aria-label', 'Remove cheque row ' + rowNumber);
        removeBtn.className = 'print-hide shrink-0 rounded px-1.5 py-0.5 text-xs font-bold text-slate-400 hover:bg-red-50 hover:text-red-600 print:hidden';
        removeBtn.textContent = '×';

        wrap.append(bankSpan, removeBtn);
        bankTd.appendChild(wrap);

        tr.append(numTd, chequeNoTd, dueTd, amountTd, bankTd);
        return tr;
    }

    function renumberChequeRows(tbody) {
        if (!tbody) return;
        Array.from(tbody.querySelectorAll('tr')).forEach(function (tr, idx) {
            var num = idx + 1;
            var firstCell = tr.firstElementChild;
            if (firstCell) firstCell.textContent = String(num);
            var removeBtn = tr.querySelector('[data-invoice-remove-row]');
            if (removeBtn) removeBtn.setAttribute('aria-label', 'Remove cheque row ' + num);
        });
    }

    function isRowBlank(tr) {
        var cells = tr.querySelectorAll('[data-cheque-cell]');
        return Array.from(cells).every(function (cell) {
            return !(cell.textContent || '').trim();
        });
    }

    function syncRowPadding(doc, sheet, padToSix) {
        var tbody = sheet && sheet.querySelector('[data-invoice-cheques]');
        if (!tbody) return;
        if (padToSix) {
            while (tbody.querySelectorAll('tr').length < MINIMUM_CHEQUE_ROWS) {
                tbody.appendChild(createChequeTr(doc, tbody.querySelectorAll('tr').length + 1, {}));
            }
        } else {
            var rows = Array.from(tbody.querySelectorAll('tr'));
            for (var i = rows.length - 1; i >= 0; i--) {
                if (isRowBlank(rows[i])) tbody.removeChild(rows[i]);
                else break;
            }
        }
        renumberChequeRows(tbody);
    }

    function applyLanguage(sheet, lang, toggleButton) {
        if (!sheet) return 'en';
        var code = lang === 'ar' ? 'ar' : 'en';
        var dict = TRANSLATIONS[code];
        sheet.setAttribute('dir', dict.dir);
        sheet.setAttribute('data-invoice-lang', code);

        sheet.querySelectorAll('[data-invoice-i18n]').forEach(function (el) {
            var key = el.getAttribute('data-invoice-i18n');
            if (key && dict.labels[key]) {
                el.textContent = dict.labels[key];
            }
        });

        var declBody = sheet.querySelector('[data-invoice-declaration-body]');
        if (declBody && declBody.dataset.userEdited !== 'true') {
            declBody.textContent = dict.declarationBody;
        }

        if (toggleButton) {
            toggleButton.dataset.currentLang = code;
            toggleButton.textContent = dict.toggleLabel;
        }
        return code;
    }

    function renderInvoice(doc, sheet, data, options) {
        if (!sheet) return;
        var opts = options || {};
        var padToSix = opts.padToSix !== undefined ? Boolean(opts.padToSix) : true;

        var fields = {
            companyName: data.companyName || 'Real Estate Management',
            ownerName: data.ownerName || '—',
            ownerPhone: data.ownerPhone || '—',
            tenantName: data.tenantName || '—',
            tenantPhone: data.tenantPhone || '—',
            unitNumber: data.unitNumber || '—',
            propertyLocation: data.propertyLocation || '—',
            startDate: data.startDate || '—',
            endDate: data.endDate || '—',
            issueDate: data.issueDate || '—'
        };

        Object.keys(fields).forEach(function (key) {
            var element = sheet.querySelector('[data-invoice-field="' + key + '"]');
            if (element) element.textContent = fields[key];
        });

        var tbody = sheet.querySelector('[data-invoice-cheques]');
        if (!tbody) return;
        tbody.replaceChildren();

        var items = Array.isArray(data.cheques) ? data.cheques.slice() : [];
        var totalRows = padToSix ? Math.max(items.length, MINIMUM_CHEQUE_ROWS) : items.length;
        for (var i = 0; i < totalRows; i++) {
            var item = items[i] || { chequeNumber: '', dueDate: '', amount: '', drawnBank: '' };
            tbody.appendChild(createChequeTr(doc, i + 1, item));
        }
    }

    function preparePrintableMarkup(sheet) {
        var clone = sheet.cloneNode(true);
        clone.classList.remove('p-6', 'sm:p-8', 'max-w-[210mm]');
        clone.classList.add('w-full', 'max-w-none', 'p-0');
        clone.querySelectorAll('[contenteditable]').forEach(function (el) {
            el.removeAttribute('contenteditable');
            el.removeAttribute('spellcheck');
        });
        clone.querySelectorAll('.print-hide, [data-invoice-no-print], [data-invoice-remove-row]').forEach(function (el) {
            el.remove();
        });
        return clone.outerHTML;
    }

    function printSheet(doc, sheet, winOverride) {
        var documentRef = doc || root.document;
        var win = winOverride || documentRef.defaultView || root;
        if (!sheet) return false;

        var headStyles = Array.from(documentRef.querySelectorAll('link[rel="stylesheet"], style'))
            .map(function (node) { return node.outerHTML; })
            .join('\n');

        var canUseIframe = Boolean(documentRef.body && typeof win.setTimeout === 'function');
        if (canUseIframe) {
            var iframe = documentRef.createElement('iframe');
            iframe.setAttribute('aria-hidden', 'true');
            iframe.setAttribute('tabindex', '-1');
            iframe.style.cssText = 'position:fixed;right:0;bottom:0;width:0;height:0;border:0;visibility:hidden;';
            documentRef.body.appendChild(iframe);

            var iframeDoc = iframe.contentDocument || (iframe.contentWindow && iframe.contentWindow.document);
            var iframeWin = iframe.contentWindow;
            if (iframeDoc && iframeWin && typeof iframeWin.print === 'function') {
                var lang = sheet.getAttribute('data-invoice-lang') || 'en';
                var dir = sheet.getAttribute('dir') || 'ltr';
                var html = '<!DOCTYPE html><html lang="' + lang + '" dir="' + dir + '"><head><meta charset="utf-8">' +
                    '<title>Rental Contract &amp; Acknowledgement</title>' +
                    headStyles +
                    '<style>@page{size:A4 portrait;margin:12mm;}html,body{margin:0!important;padding:0!important;background:#fff!important;}.contract-invoice-sheet{max-width:none!important;width:100%!important;padding:0!important;margin:0!important;-webkit-print-color-adjust:exact!important;print-color-adjust:exact!important;}</style>' +
                    '</head><body>' + preparePrintableMarkup(sheet) + '</body></html>';

                var printed = false;
                var cleanup = function () {
                    win.setTimeout(function () {
                        if (iframe.parentNode) iframe.parentNode.removeChild(iframe);
                    }, 500);
                };
                var triggerIframePrint = function () {
                    if (printed) return;
                    printed = true;
                    try {
                        iframeWin.focus();
                        iframeWin.print();
                    } finally {
                        cleanup();
                    }
                };

                iframe.onload = function () {
                    win.setTimeout(triggerIframePrint, 60);
                };
                iframeDoc.open();
                iframeDoc.write(html);
                iframeDoc.close();
                win.setTimeout(triggerIframePrint, 250);
                return true;
            }
            if (iframe.parentNode) iframe.parentNode.removeChild(iframe);
        }

        if (typeof win.print === 'function') {
            win.print();
            return true;
        }
        return false;
    }

    function wireFlexibleControls(documentRef, scopeRoot, sheet) {
        var langButton = scopeRoot.querySelector('[data-invoice-lang-toggle]') || documentRef.querySelector('[data-invoice-lang-toggle]');
        var padCheckbox = scopeRoot.querySelector('[data-invoice-pad-toggle]') || documentRef.querySelector('[data-invoice-pad-toggle]');
        var addRowButton = scopeRoot.querySelector('[data-invoice-add-row]') || documentRef.querySelector('[data-invoice-add-row]');

        var declBody = sheet.querySelector('[data-invoice-declaration-body]');
        if (declBody) {
            declBody.addEventListener('input', function () {
                declBody.dataset.userEdited = 'true';
            });
        }

        if (langButton) {
            langButton.addEventListener('click', function () {
                var nextLang = (langButton.dataset.currentLang || sheet.getAttribute('data-invoice-lang') || 'en') === 'ar'
                    ? 'en'
                    : 'ar';
                applyLanguage(sheet, nextLang, langButton);
            });
        }

        if (padCheckbox) {
            padCheckbox.addEventListener('change', function () {
                syncRowPadding(documentRef, sheet, padCheckbox.checked);
            });
        }

        if (addRowButton) {
            addRowButton.addEventListener('click', function () {
                var tbody = sheet.querySelector('[data-invoice-cheques]');
                if (!tbody) return;
                var newTr = createChequeTr(documentRef, tbody.querySelectorAll('tr').length + 1, {});
                tbody.appendChild(newTr);
                renumberChequeRows(tbody);
                var firstEditable = newTr.querySelector('[data-cheque-cell]');
                if (firstEditable && typeof firstEditable.focus === 'function') firstEditable.focus();
            });
        }

        sheet.addEventListener('click', function (event) {
            var removeButton = event.target.closest('[data-invoice-remove-row]');
            if (!removeButton) return;
            event.preventDefault();
            var tr = removeButton.closest('tr');
            var tbody = sheet.querySelector('[data-invoice-cheques]');
            if (!tr || !tbody) return;
            tbody.removeChild(tr);
            if (padCheckbox && padCheckbox.checked) {
                syncRowPadding(documentRef, sheet, true);
            } else {
                renumberChequeRows(tbody);
            }
        });

        return {
            isPadEnabled: function () {
                return padCheckbox ? padCheckbox.checked : true;
            },
            getLangButton: function () {
                return langButton;
            }
        };
    }

    function init(doc) {
        var documentRef = doc || root.document;
        if (!documentRef) return null;
        var win = documentRef.defaultView || root;

        var modal = documentRef.getElementById('invoice-print-root');
        if (modal) {
            var modalSheet = modal.querySelector('[data-contract-invoice-sheet]');
            var printTriggers = Array.from(documentRef.querySelectorAll('[data-contract-print-invoice]'));
            var previewTriggers = Array.from(documentRef.querySelectorAll('[data-contract-preview-invoice]'));
            if (!modalSheet) return null;
            if (modal.dataset.invoicePrintInitialized === 'true') return null;
            modal.dataset.invoicePrintInitialized = 'true';

            // Mount directly under <body> so @media print body > *:not(#invoice-print-root) never hides it.
            if (documentRef.body && modal.parentNode !== documentRef.body) {
                documentRef.body.appendChild(modal);
            }

            var flexible = wireFlexibleControls(documentRef, modal, modalSheet);
            var lastTrigger = null;

            function hydrateFromForm() {
                var data = buildInvoiceData(documentRef);
                renderInvoice(documentRef, modalSheet, data, { padToSix: flexible.isPadEnabled() });
                var currentLang = modalSheet.getAttribute('data-invoice-lang') || 'en';
                applyLanguage(modalSheet, currentLang, flexible.getLangButton());
            }

            function openPreview(trigger) {
                lastTrigger = trigger || lastTrigger;
                hydrateFromForm();
                modal.classList.remove('hidden');
                documentRef.body.classList.add('overflow-hidden', 'contract-invoice-printing');
            }

            function printDirectly(trigger) {
                lastTrigger = trigger || lastTrigger;
                hydrateFromForm();
                documentRef.body.classList.add('contract-invoice-printing');
                printSheet(documentRef, modalSheet, win);
                if (modal.classList.contains('hidden')) {
                    win.setTimeout(function () {
                        if (modal.classList.contains('hidden')) {
                            documentRef.body.classList.remove('contract-invoice-printing');
                        }
                    }, 1000);
                }
            }

            function closeModal() {
                modal.classList.add('hidden');
                documentRef.body.classList.remove('overflow-hidden', 'contract-invoice-printing');
                if (lastTrigger && typeof lastTrigger.focus === 'function') lastTrigger.focus();
            }

            printTriggers.forEach(function (trigger) {
                trigger.addEventListener('click', function (event) {
                    event.preventDefault();
                    event.stopPropagation();
                    printDirectly(trigger);
                });
            });

            previewTriggers.forEach(function (trigger) {
                trigger.addEventListener('click', function (event) {
                    event.preventDefault();
                    event.stopPropagation();
                    openPreview(trigger);
                });
            });

            var modalPrintBtn = modal.querySelector('[data-contract-invoice-print-trigger]');
            if (modalPrintBtn) {
                modalPrintBtn.addEventListener('click', function () {
                    documentRef.body.classList.add('contract-invoice-printing');
                    printSheet(documentRef, modalSheet, win);
                });
            }

            modal.addEventListener('click', function (event) {
                if (event.target === modal || event.target.closest('[data-contract-invoice-close]')) {
                    event.preventDefault();
                    event.stopPropagation();
                    if (typeof event.stopImmediatePropagation === 'function') event.stopImmediatePropagation();
                    closeModal();
                }
            });

            documentRef.addEventListener('keydown', function (event) {
                if (event.key === 'Escape' && !modal.classList.contains('hidden')) {
                    event.preventDefault();
                    event.stopPropagation();
                    closeModal();
                }
            });

            return {
                openPreview: openPreview,
                printDirectly: printDirectly,
                closeModal: closeModal,
                printCurrentSheet: function () { return printSheet(documentRef, modalSheet, win); }
            };
        }

        // Standalone /Contract/PrintInvoice/{id} page mode
        var standalonePage = documentRef.querySelector('[data-contract-invoice-page]');
        if (!standalonePage) return null;
        var standaloneSheet = standalonePage.querySelector('[data-contract-invoice-sheet]');
        if (!standaloneSheet) return null;
        if (standalonePage.dataset.invoicePrintInitialized === 'true') return null;
        standalonePage.dataset.invoicePrintInitialized = 'true';

        wireFlexibleControls(documentRef, standalonePage, standaloneSheet);

        var pagePrintBtn = standalonePage.querySelector('[data-contract-invoice-print-trigger]');
        if (pagePrintBtn) {
            pagePrintBtn.addEventListener('click', function (event) {
                event.preventDefault();
                printSheet(documentRef, standaloneSheet, win);
            });
        }

        return {
            printCurrentSheet: function () { return printSheet(documentRef, standaloneSheet, win); }
        };
    }

    var instance = typeof document !== 'undefined' ? init(document) : null;

    var api = {
        buildInvoiceData: buildInvoiceData,
        renderInvoice: renderInvoice,
        applyLanguage: applyLanguage,
        syncRowPadding: syncRowPadding,
        preparePrintableMarkup: preparePrintableMarkup,
        printCurrentSheet: function () {
            if (instance && typeof instance.printCurrentSheet === 'function') return instance.printCurrentSheet();
            return false;
        },
        init: init
    };
    if (typeof module === 'object' && module.exports) module.exports = api;
    else root.ContractInvoicePrint = api;
})(typeof window !== 'undefined' ? window : globalThis);
