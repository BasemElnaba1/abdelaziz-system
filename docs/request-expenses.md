> Maintenance workflow update: supplier completion is final, and company expenses use the fixed supplier estimate. Expense/payment operations do not alter work status. See [maintenance workflow](supplier-request-verification.md). The verification steps described below are historical.

# Request-linked maintenance expenses

Employees can record the first accounting expense from the existing Request Review page once the assigned supplier has submitted verification evidence, or after completion. The form requires employee confirmation and creates an unpaid expense through the existing expense operations service. Supplier costs and invoice attachments remain separate work evidence.

## Relationships and history

- `Expenses.RequestId` remains the sole expense source. `Expenses.SupplierContractId` stays null for request expenses.
- Property, unit, service and actual assigned supplier are read through the request. No browser-posted relationship IDs are bound by the record form.
- `Request.TenantId` captures the tenant at request submission. The migration resolves older records only from the request author and a tenancy covering the request date, including multi-unit contracts. Unknown historical tenants remain “Not recorded”; later occupancy is never used.
- `Request.AssignedSupplierContractId` records the deterministically selected eligible contract at supplier assignment. The existing shared eligibility predicate still controls both dropdown and assignment POST. Legacy assignments are not given invented contract history.
- Captured tenant and assignment-contract IDs cannot be changed through tracked updates. Tenant context does not assign liability.

## Employee UI

Request Review includes a compact Expense / Financials section with the latest supplier submitted cost, private invoice evidence, existing expenses, amounts, statuses, payment dates and totals. It shows one Record Expense action when eligible and no active expenses exist; otherwise it shows View Expense links.

The existing schema supports multiple expenses through payment schedules. These remain a history and are neither overwritten nor collapsed into one record. The new action does not append another expense to an existing schedule. Simultaneous/repeated submissions are guarded by the request's existing Guid Version and a serializable transaction.

Expense details link back to the real Request Review route and show the request's tenant and assignment contract alongside the existing property, unit, supplier and service context. Notes are stored as an optional expense field and can be edited through the existing unpaid-expense editor.

Expense search now includes historical request tenant names. A `TenantId` query filter is also supported. Existing request-reference, property, unit, supplier, service, date and payment-status filters continue to execute in the database before deterministic pagination.

## Financial compatibility

Recording an expense does not change bank balances or post ledger entries. It preserves pending-verification and verifier metadata. A newly outstanding expense changes existing completed/paid work states to their existing unpaid equivalents. Payment and reversal methods, calculations and ledger posting rules remain unchanged.

Accounting receipt uploads reuse private expense storage and failed-save cleanup. Supplier invoices are linked for review, not silently copied into approved accounting attachments.

## Changed files

- Entities/configuration: `Models/Entities/Request.cs`, `Models/Entities/Expenses.cs`, `Data/AppDbContext.cs`.
- Migration: `Migrations/20260910153620_AddRequestExpenseContext.cs`, its designer and `AppDbContextModelSnapshot.cs`.
- Request services: `ServiceRequestWorkflowService.cs`, `SupplierRequestEligibility.cs`.
- Expense services: `ExpenseOperationsService.cs`, new `ExpenseOperationsService.Requests.cs`, `IExpenseOperationsService.cs`, `ExpenseQueryService.cs`.
- Controllers: `RequestQueueController.cs`, `ExpensesController.cs`.
- View models: new `RequestExpenseViewModels.cs`, `ExpenseReadViewModels.cs`, `ExpenseOperationViewModels.cs`, `ServiceRequestWorkflowViewModels.cs`.
- Views: new `Expenses/FromRequest.cshtml` and `Expenses/Components/_RequestFinancials.cshtml`; Request Review; Expense Details, Edit, Index and shared workflow context.
- Generated styling: `wwwroot/css/app.css`.
- Tests: new `RequestExpenseTests.cs`; updates to tenant request submission and expense read-module tests.

The migration adds only nullable request context fields and optional expense notes. It has not been manually applied to a deployed database.

## Validation

All 17 new request-expense tests passed, including historical-tenancy migration, concurrent creation, private receipt cleanup, forged relationship IDs and payment/reversal compatibility. The focused regression run passed 116 tests. The full solution/Razor build passed with no errors and two existing test-analyzer warnings. The Tailwind production build passed, and EF reported no pending model changes.

Full regression suite with `DOTNET_USE_POLLING_FILE_WATCHER=1`: **839 passed, 0 failed, 0 skipped**. Polling avoids this machine’s inotify instance limit encountered during the initial full run.

No manual browser walkthrough or deployed-database migration is claimed.
