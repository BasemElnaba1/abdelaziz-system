# Responsive UI verification

## Narrow-screen corrections (latest pass)

- Removed inherited page-wide `overflow-wrap: anywhere`; shared tables now use normal word boundaries and single-line headers. Staff payment tables have a 75rem minimum width in an accessible local scroll region; dates, amounts, references and IDs stay on one line while name cells wrap normally. Tenant payment dates and amounts use the same shared value rule.
- Shared dashboard statistics become compact horizontal icon/label/value cards below 640px. Summary padding, card gaps, section spacing and pagination padding are reduced on phones, preserving desktop styles.
- The shared header has a 44px accessible hamburger, verified visible at 330px on every captured authenticated page. The standalone bank-batch receipt now includes a mobile-only header, hidden on desktop and in print.
- No global overflow hiding was added.

**Latest verification:** 59 rendered pages across Admin, Employee, User/tenant, Owner, Supplier and anonymous accounts; **330, 375, 390, 768 and 1440px**. **1,196 browser checks passed**, including menu open/Escape, populated payments-table scroll movement, single-line financial cells, normal name wrapping, compact statistic heights, visible controls and shared modal bounds. Dashboard, open-menu and scrolled-table screenshots at 330px were visually inspected. **17 JavaScript tests and 41 focused authorization/portal/payment workflow tests passed.** Razor compilation and Tailwind build passed.

The earlier full-suite results below remain recorded separately; the full suite was not repeated for this presentation-only correction.

---

Widths: **360, 390, 768 and 1440 CSS pixels**, with a 900px viewport height.

The existing Tailwind build and shared Razor components are retained. Changes cover the mobile navigation, narrow-screen card grids, table scroll containment, dashboard chart scrolling, modal bounds, input sizing and touch targets. Colors, authorization rules, controllers, and financial/business services were not changed by this task.

## Browser coverage

Chromium checked server-rendered HTML from the application's isolated in-memory integration-test host. The browser loaded the real compiled CSS and local JavaScript. This avoids changing the workspace database or contacting email/file services.

| Role | Rendered pages | Coverage |
| --- | ---: | --- |
| Admin | 23 | Dashboard; property, owner, tenant and contract lists/forms; units; payments; cheques; expenses; bank accounts; suppliers/contracts; service queue; reports; service types; reconciliation; portal approvals |
| Employee | 20 | Operational lists/forms and dashboard, including cheque and service-request routes |
| User / tenant | 6 | Dashboard, payments, cheques, contract details, request list/create |
| Owner | 2 | Portfolio dashboard and property details |
| Supplier | 3 | Jobs, job details and goods |
| Anonymous | 4 | Login, registration, owner activation and email verification |

**414 checks passed** across these 58 pages and four widths, including page overflow, expanded mobile navigation and available shared modal bounds. Mobile menu checks exercise open, Escape dismissal and expanded-state updates. The dashboard and supplier pages were also captured for visual inspection. No page-wide horizontal overflow was found; wide tables and chart periods remain locally scrollable.

These are rendered-page layout checks, not live browser submissions. Existing integration tests cover server-side workflows; existing JavaScript tests cover filtering, pagination/history, cheque selection, installment calculations, quick-create forms, and validation retention.

## Build and interaction checks

- Tailwind build passed using the installed Node 24 runtime (the shell's default Node is too old).
- `dotnet build --no-restore` passed, with one existing xUnit analyzer warning.
- `npm run test:js`: **17 passed**, including two new menu/table-containment regression tests.
- Scoped `git diff --check` passed.

The host's inotify watcher limit caused environmental failures on the initial full .NET run. The full suite was rerun with `DOTNET_USE_POLLING_FILE_WATCHER=1`.

Two failures were reproduced individually outside the responsive implementation:

- `DashboardAndUnitReport_UseAuthoritativeExpenseStatusesAndObligationTotals`: the rendered dashboard does not contain the expected “Payment Reversed” text (line 124).
- `Migration_UsesRequestDateAndAuthor_NotFutureOccupancy`: SQLite reports that `TypeOfServices` has no column named `IsUrgent`.

No business logic, migration, or expected financial status was changed to make these tests pass.

Final full .NET result: **880 passed, 3 failed, 0 skipped (883 total)**. The third failure is `ListsRenderLabeledControls_AndPreserveFilterBindings` for `/ServiceRequestQueue`, which expects an exact filter-grid CSS class string absent from that existing page. This task did not edit that page. The complete TRX from this run is `/tmp/responsive-workflows.trx`.

The final browser rerun after stylesheet consolidation again passed all **414 checks**. Temporary page-capture source was removed from the test project; only the reusable JavaScript regression tests remain.
