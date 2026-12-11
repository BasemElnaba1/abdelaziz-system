using HossamFullAuth.Services.Report;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Expenses;
using HossamFullAuth.ViewModels.Request;
using HossamFullAuth.ViewModels.SupplierContractViewModel;
using HossamFullAuth.ViewModels.UI;

namespace HossamFullAuth.Services.Export;

public static class ListExcelExport
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static byte[] Payments(HossamFullAuth.ViewModels.Payment.PaymentIndexViewModel page)
    {
        if (page.Stage == "batches")
            return MainReportDocumentWriter.CreateListExcel("Bank Batches",
                ["Batch ID", "Batch Number", "Submission Date", "Bank Account", "Cheque Count", "Total Amount (AED)", "Status"],
                page.BankBatches.Select(row => new object?[] { row.Id, row.BatchNumber, row.SubmissionDate,
                    row.BankAccountName, row.ChequeCount, row.TotalAmount, row.Status.ToString() }));
        if (page.Cheques != null)
            return MainReportDocumentWriter.CreateListExcel("Cheques",
                ["Cheque ID", "Cheque Number", "Tenant / Payer", "Contract", "Property / Unit", "Due Date", "Received Date", "Bank Account", "Amount (AED)", "Status"],
                page.Cheques.Cheques.Select(row => new object?[] { row.Id, row.ChequeNo,
                    row.RelatedRecords.Count == 0 ? row.PayerName : string.Join(", ", row.RelatedRecords.Select(r => r.TenantName).Distinct()),
                    string.Join(", ", row.RelatedRecords.Select(r => r.ContractReference).Distinct()),
                    string.Join(", ", row.RelatedRecords.Select(r => r.ProjectName + " / " + r.UnitName).Distinct()),
                    row.DueDate, row.ReceivedDate, row.BankAccountName, row.Amount, FinancialUiPresentation.Cheque(row.Status).Label }));
        return MainReportDocumentWriter.CreateListExcel("Payments",
            ["Payment ID", "Payment Type", "Tenant", "Property", "Unit", "Contract", "Due Date", "Method", "Cheque ID", "Cheque Number", "Amount (AED)", "Status"],
            page.Payments.Select(row => new object?[] { row.PaymnetId, FinancialUiPresentation.PaymentType(row.Type),
                row.TenantName, row.ProjectName, row.UnitName, row.InvoiceNo ?? row.TawtheeqNo ?? $"Contract #{row.ContractId}",
                row.Date, FinancialUiPresentation.PaymentMethod(row.TypeOfPayment), row.Cheque?.Id, row.Cheque?.ChequeNo,
                row.Amount, row.StatusBadge.Label }));
    }

    public static byte[] Contracts(IEnumerable<CustomizeViewContractViewModel> rows) => MainReportDocumentWriter.CreateListExcel("Contracts",
        ["Contract ID", "Invoice", "Tawtheeq Number", "Tenant", "Property", "Unit", "Start Date", "End Date", "Amount (AED)", "Payment Method", "Status"],
        rows.Select(row => new object?[] { row.ContractId, row.InvoiceNo, row.TawtheeqNo, row.TenantName, row.ProjectName, row.UnitName,
            row.StartDate, row.EndDate, row.ContractAmount, FinancialUiPresentation.PaymentMethod(row.TypeOfPayment),
            row.ContractState switch
            {
                Models.Enums.ContractState.New => "Active",
                Models.Enums.ContractState.LegalAction => "Legal Action",
                Models.Enums.ContractState.EarlyTerminated => "Early Terminated",
                _ => row.ContractState.ToString()
            } }));

    public static byte[] SupplierContracts(IEnumerable<SupplierContractIndexRowViewModel> rows) => MainReportDocumentWriter.CreateListExcel("Supplier Contracts",
        ["Reference", "Supplier", "Services", "Property", "Scope", "Start Date", "End Date", "Agreement (AED)", "Expenses (AED)", "Paid (AED)", "Outstanding (AED)", "Status"],
        rows.Select(row => new object?[] { row.Reference, row.SupplierName, row.ServiceName, row.ProjectName, row.Scope,
            row.StartDate, row.EndDate, row.ContractAmount, row.IncurredExpenses, row.Paid, row.Outstanding,
            row.IsArchived ? "Archived" : row.IsClosed ? "Closed" : "Active" }));

    public static byte[] Expenses(IEnumerable<ExpenseListItemViewModel> rows) => MainReportDocumentWriter.CreateListExcel("Expenses",
        ["Expense ID", "Reference", "Source", "Supplier", "Service", "Property", "Unit", "Date", "Amount (AED)", "Payment Status"],
        rows.Select(row => new object?[] { row.Id, row.Reference, row.SourceType.ToString(), row.SupplierName, row.ServiceName,
            row.ProjectName, row.UnitName, row.Date, row.Amount, row.StatusLabel }));

    public static byte[] Requests(IEnumerable<StaffRequestQueueItem> rows) => MainReportDocumentWriter.CreateListExcel("Requests",
        ["Request ID", "Reference", "User", "Tenant", "Property", "Unit", "Service", "Request Date", "Status", "Supplier", "Goods / Parts (reviewed quantities)"],
        rows.Select(row => new object?[] { row.Id, row.Reference, row.UserName, row.TenantName, row.PropertyName,
            row.UnitName, row.ServiceType, row.RequestDate, row.Presentation.Label, row.SupplierName, string.Join("; ", row.RequiredGoods.Select(g => $"{g.Name} × {g.Quantity}")) }));
}
