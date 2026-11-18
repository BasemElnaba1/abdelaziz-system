using HossamFullAuth.ViewModels.Report;

namespace HossamFullAuth.Services.Report;

public interface IMainReportService
{
    Task<MainReportViewModel> BuildPageAsync(
        MainReportFilterViewModel filters,
        bool includeReport,
        CancellationToken cancellationToken = default);

    Task<MainReportExportFile> ExportExcelAsync(
        MainReportFilterViewModel filters,
        CancellationToken cancellationToken = default);

    Task<MainReportExportFile> ExportPdfAsync(
        MainReportFilterViewModel filters,
        CancellationToken cancellationToken = default);

    Task<UnitFinancialHistoryViewModel> BuildUnitFinancialHistoryAsync(
        UnitFinancialHistoryFilterViewModel filters,
        CancellationToken cancellationToken = default);
}
