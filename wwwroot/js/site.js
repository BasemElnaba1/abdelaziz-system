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
            closeMobileMenu();
            closeAllModals();
        }
    });

    // ---- Toasts ----

    function autoDismissToasts() {
        document.querySelectorAll('[data-app-toast-auto]').forEach(function (toast) {
            setTimeout(function () {
                if (toast.parentElement) {
                    dismissElement(toast);
                }
            }, 4000);
        });
    }

    autoDismissToasts();
})();
