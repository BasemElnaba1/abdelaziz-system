// UI interactions (dropdowns, mobile menu, modals, toasts, dismissibles). Vanilla JS, no dependencies.

(function () {
    'use strict';

    // ---- Dropdowns ----

    function closeDropdown(group) {
        var trigger = group.querySelector('[data-app-toggle]');
        var panel = group.querySelector('[data-app-panel]');
        if (trigger) {
            trigger.setAttribute('aria-expanded', 'false');
        }
        if (panel) {
            panel.classList.add('hidden');
        }
        group.classList.remove('app-open');
    }

    function closeAllDropdowns() {
        document.querySelectorAll('[data-app-dropdown]').forEach(closeDropdown);
    }

    function toggleDropdown(group) {
        var isOpen = group.classList.contains('app-open');
        closeAllDropdowns();
        if (!isOpen) {
            var trigger = group.querySelector('[data-app-toggle]');
            var panel = group.querySelector('[data-app-panel]');
            group.classList.add('app-open');
            if (panel) {
                panel.classList.remove('hidden');
            }
            if (trigger) {
                trigger.setAttribute('aria-expanded', 'true');
            }
        }
    }

    // ---- Mobile menu ----

    var mobileToggle = document.querySelector('[data-app-mobile-toggle]');
    var mobilePanel = document.querySelector('[data-app-mobile-panel]');

    function closeMobileMenu() {
        if (!mobileToggle || !mobilePanel) {
            return;
        }
        mobilePanel.classList.add('hidden');
        mobileToggle.setAttribute('aria-expanded', 'false');
        mobileToggle.setAttribute('aria-label', 'Open navigation menu');
        document.querySelectorAll('[data-app-mobile-icon="open"]').forEach(function (el) { el.classList.remove('hidden'); });
        document.querySelectorAll('[data-app-mobile-icon="close"]').forEach(function (el) { el.classList.add('hidden'); });
    }

    function toggleMobileMenu() {
        if (!mobileToggle || !mobilePanel) {
            return;
        }
        var isOpen = !mobilePanel.classList.contains('hidden');
        if (isOpen) {
            closeMobileMenu();
        } else {
            closeAllDropdowns();
            closeAllModals();
            mobilePanel.classList.remove('hidden');
            mobileToggle.setAttribute('aria-expanded', 'true');
            mobileToggle.setAttribute('aria-label', 'Close navigation menu');
            document.querySelectorAll('[data-app-mobile-icon="open"]').forEach(function (el) { el.classList.add('hidden'); });
            document.querySelectorAll('[data-app-mobile-icon="close"]').forEach(function (el) { el.classList.remove('hidden'); });
        }
    }

    if (mobileToggle) {
        mobileToggle.addEventListener('click', toggleMobileMenu);
    }

    if (mobilePanel) {
        mobilePanel.addEventListener('click', function (event) {
            if (event.target.closest('a')) closeMobileMenu();
        });
    }

    // Make every data table independently scrollable, including legacy views.
    document.querySelectorAll('main table').forEach(function (table) {
        var region = table.parentElement;
        if (!region.classList.contains('overflow-x-auto') && !region.classList.contains('table-scroll')) {
            region = document.createElement('div');
            region.className = 'table-scroll';
            table.before(region);
            region.appendChild(table);
        }
        if (table.classList.contains('record-table')) return;
        region.tabIndex = 0;
        region.setAttribute('role', 'region');
        region.setAttribute('aria-label', 'Data table — scroll horizontally to view all columns');
    });

    // Close the mobile menu when the viewport grows to desktop size.
    var mq = window.matchMedia('(min-width: 1024px)');
    function handleMq(event) {
        if (event.matches) {
            closeMobileMenu();
        }
    }
    if (typeof mq.addEventListener === 'function') {
        mq.addEventListener('change', handleMq);
    } else if (typeof mq.addListener === 'function') {
        mq.addListener(handleMq);
    }

    // ---- Modals ----

    function openModal(modal) {
        closeAllDropdowns();
        closeMobileMenu();
        modal.classList.remove('hidden');
        var focusTarget = modal.querySelector('[autofocus]') || modal.querySelector('input, select, textarea, button');
        if (focusTarget) {
            focusTarget.focus();
        }
        document.body.classList.add('overflow-hidden');
    }

    function closeModal(modal) {
        modal.classList.add('hidden');
        if (!document.querySelector('.modal-overlay:not(.hidden)')) {
            document.body.classList.remove('overflow-hidden');
        }
    }

    function closeAllModals() {
        document.querySelectorAll('[data-app-modal]').forEach(closeModal);
    }

    // ---- Dismissibles (alerts / toasts) ----

    function dismissElement(element) {
        if (element) {
            element.parentElement.removeChild(element);
        }
    }

    // ---- Global click handling ----

    document.addEventListener('click', function (event) {
        var trigger = event.target.closest('[data-app-toggle]');
        if (trigger) {
            event.stopPropagation();
            var group = trigger.closest('[data-app-dropdown]');
            if (group) {
                toggleDropdown(group);
            }
            return;
        }

        var opener = event.target.closest('[data-app-modal-open]');
        if (opener) {
            event.stopPropagation();
            var targetId = opener.getAttribute('data-app-modal-open');
            if (targetId) {
                var modal = document.getElementById(targetId);
                if (modal) {
                    openModal(modal);
                }
            }
            return;
        }

        var closer = event.target.closest('[data-app-modal-close]');
        if (closer) {
            event.stopPropagation();
            closeModal(closer.closest('[data-app-modal]'));
            return;
        }

        if (event.target.hasAttribute && event.target.hasAttribute('data-app-modal')) {
            closeModal(event.target);
            return;
        }

        var dismiss = event.target.closest('[data-app-dismiss]');
        if (dismiss) {
            dismissElement(dismiss.closest('[data-app-alert]') || dismiss.closest('[data-app-toast]') || dismiss);
            return;
        }

        var outside = !event.target.closest('[data-app-dropdown]');
        if (outside) {
            closeAllDropdowns();
        }
    });

    document.addEventListener('keydown', function (event) {
        if (event.key === 'Escape') {
            closeAllDropdowns();
            var menuWasOpen = mobileToggle && mobileToggle.getAttribute('aria-expanded') === 'true';
            closeMobileMenu();
            if (menuWasOpen) mobileToggle.focus();
            closeAllModals();
        }
    });

    // ---- Shared charts: pointer, keyboard and touch, including refreshed charts ----
    var chartTooltip;
    var chartTrigger;
    function hideChartTooltip() {
        if (chartTooltip) chartTooltip.classList.add('hidden');
        if (chartTrigger) chartTrigger.removeAttribute('aria-describedby');
        chartTrigger = null;
    }
    function positionChartTooltip() {
        if (!chartTrigger) return;
        if (!chartTrigger.isConnected) { hideChartTooltip(); return; }
        var anchor = chartTrigger.querySelector('[data-chart-tooltip-anchor]') || chartTrigger;
        var rect = anchor.getBoundingClientRect();
        var box = chartTooltip.getBoundingClientRect();
        var left = Math.max(8, Math.min(window.innerWidth - box.width - 8, rect.left + rect.width / 2 - box.width / 2));
        var top = rect.top - box.height - 8;
        if (top < 8) top = rect.bottom + 8;
        top = Math.max(8, Math.min(window.innerHeight - box.height - 8, top));
        chartTooltip.style.left = left + 'px';
        chartTooltip.style.top = top + 'px';
    }
    function showChartTooltip(trigger) {
        if (!chartTooltip) {
            chartTooltip = document.createElement('div');
            chartTooltip.id = 'app-chart-tooltip';
            chartTooltip.className = 'chart-tooltip';
            chartTooltip.setAttribute('role', 'tooltip');
            document.body.appendChild(chartTooltip);
        }
        if (chartTrigger && chartTrigger !== trigger) chartTrigger.removeAttribute('aria-describedby');
        chartTrigger = trigger;
        chartTooltip.textContent = trigger.getAttribute('data-chart-tooltip');
        chartTooltip.classList.remove('hidden');
        trigger.setAttribute('aria-describedby', chartTooltip.id);
        positionChartTooltip();
    }
    ['mouseover', 'focusin', 'click'].forEach(function (type) {
        document.addEventListener(type, function (event) {
            var trigger = event.target.closest('[data-chart-tooltip]');
            if (trigger) showChartTooltip(trigger);
            else if (type === 'click') hideChartTooltip();
        });
    });
    document.addEventListener('mouseout', function (event) {
        if (chartTrigger && chartTrigger.contains(event.target) && !chartTrigger.contains(event.relatedTarget)) hideChartTooltip();
    });
    document.addEventListener('focusout', function (event) {
        if (chartTrigger && chartTrigger.contains(event.target)) hideChartTooltip();
    });
    document.addEventListener('keydown', function (event) { if (event.key === 'Escape') hideChartTooltip(); });
    window.addEventListener('resize', positionChartTooltip);
    window.addEventListener('scroll', positionChartTooltip, true);

    // ---- Toasts ----

    function autoDismissToasts(root) {
        (root || document).querySelectorAll('[data-app-toast-auto]').forEach(function (toast) {
            if (toast.hasAttribute('data-app-toast-initialized')) return;
            toast.setAttribute('data-app-toast-initialized', '');
            setTimeout(function () {
                if (toast.parentElement) {
                    dismissElement(toast);
                }
            }, 4000);
        });
    }

    autoDismissToasts(document);
})();
