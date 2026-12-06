using HossamFullAuth.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace HossamFullAuth.ViewModels.Contract;

public sealed record ContractInvoiceChequeRow(
    int RowNumber,
    string ChequeNumber,
    string DueDate,
    string Amount,
    string DrawnBank);

public sealed class ContractInvoicePrintViewModel
{
    public const string DefaultCompanyName = "Real Estate Management";
    public const int MinimumChequeRows = 6;

    public int? ContractId { get; init; }
    public bool AutoPrint { get; init; }
    public string CompanyName { get; init; } = DefaultCompanyName;
    public string OwnerName { get; init; } = string.Empty;
    public string OwnerPhone { get; init; } = string.Empty;
    public string TenantName { get; init; } = string.Empty;
    public string TenantPhone { get; init; } = string.Empty;
    public string UnitNumber { get; init; } = string.Empty;
    public string PropertyNameLocation { get; init; } = string.Empty;
    public string StartDate { get; init; } = string.Empty;
    public string EndDate { get; init; } = string.Empty;
    public string IssueDate { get; init; } = string.Empty;
    public IReadOnlyList<ContractInvoiceChequeRow> Cheques { get; init; } = BuildRows([]);

    public static ContractInvoicePrintViewModel Empty(string? companyName = null) => new()
    {
        CompanyName = string.IsNullOrWhiteSpace(companyName) ? DefaultCompanyName : companyName.Trim(),
        Cheques = BuildRows([])
    };

    public static IReadOnlyList<ContractInvoiceChequeRow> BuildRows(
        IEnumerable<ContractInvoiceChequeRow> rows,
        int minimumRows = MinimumChequeRows)
    {
        var result = new List<ContractInvoiceChequeRow>();
        var number = 1;
        foreach (var row in rows)
        {
            result.Add(row with { RowNumber = number++ });
        }

        while (result.Count < minimumRows)
        {
            result.Add(new ContractInvoiceChequeRow(number++, string.Empty, string.Empty, string.Empty, string.Empty));
        }

        return result;
    }

    public static (string Name, string Phone) ResolveOwners(Models.Entities.Project? project)
    {
        if (project == null)
        {
            return (string.Empty, string.Empty);
        }

        var owners = project.ProjectOwners
            .Where(po => po.Owner != null && !po.Owner.IsDeleted)
            .OrderByDescending(po => po.OwnershipPercentage)
            .ThenBy(po => po.OwnerId)
            .Select(po => po.Owner!)
            .ToList();

        if (owners.Count == 0 && project.Owner is { IsDeleted: false } fallbackOwner)
        {
            owners.Add(fallbackOwner);
        }

        var names = owners
            .Select(o => o.Name?.Trim())
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        var phones = owners
            .Select(o => o.PhoneNo?.Trim())
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        return (string.Join(" / ", names), string.Join(" / ", phones));
    }

    public static string FormatPropertyLocation(string? name, string? address, Emirate? emirate)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(name))
        {
            parts.Add(name.Trim());
        }

        if (!string.IsNullOrWhiteSpace(address))
        {
            parts.Add(address.Trim());
        }
        else if (emirate.HasValue)
        {
            parts.Add(emirate.Value.ToString());
        }

        return string.Join(" — ", parts);
    }
}
