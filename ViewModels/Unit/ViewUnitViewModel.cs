using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Project;
using System.ComponentModel.DataAnnotations;
using HossamFullAuth.ViewModels.Validations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HossamFullAuth.ViewModels.Unit
{
    public sealed record UnitContractHistoryItemViewModel(
        int ContractId,
        string Reference,
        int TenantId,
        string TenantName,
        DateTime StartDate,
        DateTime EndDate,
        string DurationLabel,
        decimal ContractAmount,
        ContractState ContractState,
        string StatusKey,
        string StatusLabel)
    {
        public static UnitContractHistoryItemViewModel Create(
            int contractId,
            string? invoiceNo,
            string? tawtheeqNo,
            int tenantId,
            string? tenantName,
            DateTime startDate,
            DateTime endDate,
            decimal contractAmount,
            ContractState contractState,
            DateTime today)
        {
            var reference = !string.IsNullOrWhiteSpace(invoiceNo)
                ? invoiceNo.Trim()
                : !string.IsNullOrWhiteSpace(tawtheeqNo)
                    ? tawtheeqNo.Trim()
                    : $"Contract #{contractId}";

            var (statusKey, statusLabel) = contractState switch
            {
                ContractState.Terminate => ("Terminated", "Terminated"),
                ContractState.EarlyTerminated => ("Terminated", "Early Terminated"),
                ContractState.LegalAction => ("LegalAction", "Legal Action"),
                ContractState.Case => ("Terminated", "Case"),
                ContractState.Close => ("Expired", "Expired"),
                ContractState.ReNew => ("Expired", "Expired"),
                ContractState.New when endDate.Date < today.Date => ("Expired", "Expired"),
                ContractState.New when startDate.Date > today.Date => ("Upcoming", "Upcoming"),
                _ => ("Active", "Active")
            };

            return new UnitContractHistoryItemViewModel(
                contractId,
                reference,
                tenantId,
                string.IsNullOrWhiteSpace(tenantName) ? $"Tenant #{tenantId}" : tenantName.Trim(),
                startDate,
                endDate,
                FormatDuration(startDate, endDate),
                contractAmount,
                contractState,
                statusKey,
                statusLabel);
        }

        public static string FormatDuration(DateTime startDate, DateTime endDate)
        {
            var start = startDate.Date;
            var end = endDate.Date;
            if (end < start)
            {
                return "0 Days";
            }

            foreach (var candidateEnd in new[] { end.AddDays(1), end })
            {
                var monthsDiff = ((candidateEnd.Year - start.Year) * 12) + (candidateEnd.Month - start.Month);
                if (monthsDiff > 0)
                {
                    var targetDay = Math.Min(start.Day, DateTime.DaysInMonth(start.AddMonths(monthsDiff).Year, start.AddMonths(monthsDiff).Month));
                    var expectedEnd = new DateTime(start.AddMonths(monthsDiff).Year, start.AddMonths(monthsDiff).Month, targetDay);
                    if (expectedEnd == candidateEnd)
                    {
                        return monthsDiff == 1 ? "1 Month" : $"{monthsDiff} Months";
                    }
                }
            }

            var totalDays = (end - start).Days + 1;
            if (totalDays >= 28)
            {
                var approxMonths = Math.Max(1, (int)Math.Round(totalDays / 30.4375));
                return approxMonths == 1 ? "1 Month" : $"{approxMonths} Months";
            }

            return totalDays == 1 ? "1 Day" : $"{totalDays} Days";
        }
    }

    public class ViewUnitViewModel
    {
        public int Id { get; set; }
        //
        [Display(Name = "Unit Name")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string Name { get; set; }
        //
        [Display(Name = "Number Of Rooms")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public int NumberOfRooms { get; set; }
        //
        [Display(Name = "Municipality No")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string TawtheeqNo { get; set; }
        //
        [Display(Name = "Premise No")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string PremiseNo { get; set; }
        //
        [Display(Name = "Floor No")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        [Floor(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "FloorValidation")]
        public string FloorNo { get; set; }
        //
        [Display(Name = "State Unit")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public UnitState State { get; set; }

        [Display(Name = "State Unit")]
        public string UnitState
        {
            get { return State.ToString(); }
        }

        //
        [Display(Name = "Type Of Unit")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public TypeOfUnit TypeOfUnit { get; set; }
        [Display(Name = "Type Of Unit")]
        [Required(ErrorMessageResourceType = typeof(Localization.Shared.Resource), ErrorMessageResourceName = "RequiredFieldValidation")]
        public string UnitType {
            get { return TypeOfUnit.ToString(); } }
        //
        [Display(Name = "Project")] public int ProjectId { get; set; } 
        //
        [Display(Name = "Project")]
        public ViewProjectViewModel? Project { get; set; }

        [ValidateNever]
        public DateTime? ScheduledAvailableDate { get; set; }

        [ValidateNever]
        public IReadOnlyList<UnitContractHistoryItemViewModel> ContractHistory { get; set; } = [];

    }
}
