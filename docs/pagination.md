# List pagination and the Payments workspace

`ListPagination` is scoped per request and is applied explicitly at read-list query boundaries. It counts the filtered EF query and applies deterministic ordering, `Skip` and `Take` before materialization. The shared `PaginationModel` exposes CurrentPage, PageSize, TotalRecords and TotalPages; empty results use page 1. Page sizes are 20 (default), 50 and 100. Out-of-range pages are clamped.

## Active list coverage

- Payments, cheque workflow stages and bank batch lists
- Contracts, tenants, owners, properties and units
- Suppliers, supplier contracts, supplier access accounts and supplier portal contract/job lists
- Expenses, bank accounts and account transaction history
- Employee request queue, tenant requests and service types
- Tenant portal payment/cheque lists, owner portal properties and tenant portal access requests
- Financial reconciliation workspace and integrity audit
- Main report unit rows; whole-report totals are computed in bounded unit slices using the existing financial calculations

The legacy JSON GetAll endpoints for Tenant, Contract and Unit, and Project/GetAllProject, now return `{ items, currentPage, pageSize, totalRecords, totalPages }` using the same database queries. No application UI consumers of their former array responses were found. External consumers must read `items` and follow the pagination metadata.

Existing authorization scopes are retained. Controllers marked NonController (including the legacy Employees, Requests, Salary, Installment, Maintenance, Investment and Taxes modules) remain disabled. Lookup options, edit forms, detail documents, exports and deliberately bounded dashboard previews are not converted into paged lists. In particular, a unit's financial-history detail and full report exports retain their complete financial document semantics.

## Payments only: scoped partial updates

`Payment/Index?partial=true` renders `_PaymentWorkflow` without a layout or scripts. Normal navigation renders the complete shell. `payment-workspace.js` replaces only `#PaymentWorkflow`; the header, summary cards and navigation stay mounted. Tab, filter and pager state lives in the query string. Successful navigation pushes browser history; Back/Forward fetches the corresponding partial without pushing another entry.

Handlers are attached once to the mounted container. A new request aborts the previous request, stale responses are ignored, identical in-flight requests are suppressed, and errors expose an inline retry. Filter changes reset page 1. Bulk selection applies to the current page and clears when results change; the existing selection/account checks and bank batch POST remain authoritative. Detail links use normal MVC navigation. No global AJAX navigation is installed.

Other lists use regular GET navigation. The shared pager preserves query parameters; `pagination-forms.js` preserves page size and sort when submitting filter forms. `server-list-filters.js` handles existing catalog filter controls with database-backed searches.

## Verification

Pagination integration tests cover database filtering, clamping, stable pages, empty results, report totals, cheque eligibility/attachments, JSON metadata and MVC partial boundaries. SQL financial-status and integrity projections are compared against the existing evaluators. JavaScript DOM tests exercise shell retention, selection, debounce, request cancellation, duplicate prevention, history and retry.

Run .NET tests with `DOTNET_USE_POLLING_FILE_WATCHER=1` on hosts with a low inotify-instance limit. Run `npm run test:js` using Node 24 or newer and `npm run tailwind:build` after markup changes.
