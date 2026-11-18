using HossamFullAuth.Services.Report;
using HossamFullAuth.ViewModels.Report;

namespace HossamFullAuth.Services.Core;

/// <summary>
/// Compatibility adapter for the former EPPlus report generator. Financial
/// interpretation and workbook creation now come exclusively from
/// MainReportService and its evaluated report model.
/// </summary>
public sealed class MainReportExcel(IMainReportService mainReportService)
{
    public byte[] GenerateExcel(CreateMainReportViewModel model) =>
        GenerateExcelAsync(model).GetAwaiter().GetResult();

    public byte[] GenerateMonthly2ReportExcel(CreateMainReportViewModel model) =>
        GenerateExcel(model);

    public async Task<byte[]> GenerateExcelAsync(
        CreateMainReportViewModel model,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        var export = await mainReportService.ExportExcelAsync(
            new MainReportFilterViewModel
            {
                ProjectId = model.ProjectId,
                FromDate = model.StartDate,
                ToDate = model.EndDate
            },
            cancellationToken);
        return export.Content;
    }
}
