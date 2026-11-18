# Maintenance routing rollout

This extends Request; it introduces no separate ticket or payment system.

Apply the `AddMaintenanceAutoRouting` migration through the normal deployment process after backing up the database. It adds nullable request context/approval fields, a photo collection, and supplier-contract coverage. It does not update existing request states, assignments, dates, or completion history. Existing requests have null coverage and retain their employee-review workflow.

Review supplier contracts before enabling tenant submissions: set explicit service categories, property, effective dates, and coverage. Existing contracts default to OwnerExtraCharge; no historical contract is assumed to include free maintenance. Legacy unspecified-category contracts do not auto-route. Eligible suppliers must have an approved supplier portal account and offer the category.

New submissions resolve one active tenant contract and one distinct unit, including multi-unit links. Ambiguous tenancy is rejected with a management contact message rather than choosing someone else's unit. The project comes from that unit. Routing prefers a matching unit-specific contract, then the latest start date, then the lowest contract ID. Date boundaries are inclusive. Closed, deleted, expired, future, and ineligible contracts are excluded.

Unmatched requests appear as Unassigned, at the top of the employee queue and in the employee navigation notification. Employees can manually assign an approved supplier offering the category without a supplier contract. Such assignments cannot claim included coverage without a matching included contract. No email is sent.

Supplier stages are New → Inspection → Awaiting Approval (when chargeable) → In Progress → Awaiting Verification → Completed. Included work skips cost approval. A quotation for extra work changes included coverage to OwnerExtraCharge. TenantPaid quotations can only be approved by the original tenant; OwnerExtraCharge quotations require an employee/administrator. All mutations use request concurrency tokens. Completion uses the existing supplier evidence and employee verification process, including returns for correction.

The request expense panel continues to create or open existing Expenses. New request expenses require an approved OwnerExtraCharge quotation and verification evidence; the expense amount must match the quotation. Tenant-paid and included work cannot create owner request expenses. Existing expense/payment processing remains in place. Cost approval alone does not post or pay an expense.

Changing category or payer clears assignment and quotation approval. Reassignment clears approval and records the prior supplier/contract in employee-only notes. Existing expenses and pending verification must be resolved first. Completed routed requests reject supervision and reassignment. Original tenancy is immutable. Supplier history and verification decisions remain append-only. Uploaded photos use existing private storage and authorization; reassigned suppliers immediately lose access.

Validation includes routed workflows for each coverage type, approval roles, stale submissions, ineligible contracts, manual assignment without coverage, photo ownership, legacy request workflows, supplier verification, and request expense integration tests.
