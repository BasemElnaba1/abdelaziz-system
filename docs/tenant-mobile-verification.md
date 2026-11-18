# Tenant mobile UI verification

The tenant dashboard and cheque page now share phone cheque cards below 640px, with the original tables retained on larger screens. Cards show the complete cheque number, bank, due date, amount, status, return date and return reason where available.

The dashboard and contract details reuse a compact security-deposit card. Amount and status remain visible, with payment method and the explanation available through a native expandable disclosure. The dashboard puts upcoming payments and useful navigation ahead of balance summaries, cheque details and payment history. Financial classification, totals, permissions and contract selection are unchanged.

Phone pages use 16px outer padding and 12–16px card padding. Shared section headings keep View all links together, and interactive links/disclosures provide at least 44px targets.

## Verification

- Tailwind build and Razor compilation passed.
- 24 tests passed: tenant data isolation/financial display, authorization and the temporary rendered-page capture.
- Chromium checked the tenant dashboard, cheque page, payment page and contract details at 330px, 390px and 1440px.
- 71 browser checks passed: no page-wide overflow, phone-card/desktop-table switching, full dates and amounts matching the desktop table, no clipped cheque values, deposit and contract disclosure expansion, touch targets, heading actions and upcoming-payment ordering.
- Additional long cheque-number and bank-name cases remained within the page.
- Screenshots at both phone widths and desktop were visually inspected. The count beside the Upcoming heading was kept on the same line at 330px.

Browser checks use server-rendered pages from an isolated in-memory test database and the real local CSS/JavaScript. No production data or financial workflow was changed. Temporary capture source is removed after verification.
