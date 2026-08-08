// Navbar interactions (dropdowns, mobile menu, search). Vanilla JS, no dependencies.

(function () {
    'use strict';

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

        var outside = !event.target.closest('[data-app-dropdown]');
        if (outside) {
            closeAllDropdowns();
        }
    });

    document.addEventListener('keydown', function (event) {
        if (event.key === 'Escape') {
            closeAllDropdowns();
            closeMobileMenu();
        }
    });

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
})();
