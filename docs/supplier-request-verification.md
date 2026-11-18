# Maintenance request workflow

Tenant requests use the existing maintenance routing to select a supplier and supplier contract. Missing eligible routing remains Unassigned; routing rules have not changed.

The assigned supplier reviews once, choosing Covered by Contract, Tenant Pays, or Company Pays / Extra Expense and entering one estimated repair cost (including zero for covered work). The estimate and payment responsibility are then immutable. Covered work is automatically approved; tenant-paid work requires approval by the submitting tenant, and company-paid work requires an employee or administrator. Approval sets Approved; it does not start work.

Only the assigned supplier can start approved work. Start records WorkStartedAt. Completion requires a caption and 1–10 JPG/PNG photos in one submission and records CompletedAt and the existing CompletedDate. Version checks and a transaction reject duplicate or concurrent completions and clean up files on failure.

Employee tracking displays review, payer selection, approval actor and date, start, completion, and private completion photos. Its only workflow action is company-cost approval. Inspection, repeated quotations/progress costs, rejection/reopen, employee assignment/review, employee completion verification, and return-to-supplier operations are disabled, including stale direct POSTs. Historical evidence remains readable.

Company expense recording uses the fixed approved estimate and existing accounting services. Expense/payment changes cannot change the maintenance work status or completion dates. Supplier completion creates no expense or payment automatically.

## Migration

Apply `20260914173350_SimplifyMaintenanceWorkflow` before running this version. It adds SupplierReviewedAt, WorkStartedAt, and CompletedAt. Completed history retains its recorded completion date; completed-but-unpaid becomes Completed without changing expenses. Outstanding assigned requests with an estimate return to approval (or Approved if already approved), preserving their estimate. Outstanding assigned requests without an estimate return to supplier review. Historical work dates are not invented; suppliers explicitly start outstanding work under the new gate. Old enum values and evidence columns remain for database compatibility, but their operations are retired.

The migration is included in source and tested on an isolated database; no application database is manually migrated by this change.
