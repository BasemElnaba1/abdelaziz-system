using System;
using HossamFullAuth.ViewModels.Tenant;

namespace HossamFullAuth.ViewModels.Contract
{
    public class ContractMailHistoryViewModel
    {
        public int Id { get; set; }
        public int ContractId { get; set; }
        public ViewContractViewModel Contract { get; set; }
        public string Mail { get; set; }
        public string Title { get; set; }
        public int TenantId { get; set; }
        public ViewTenantViewModel Tenant { get; set; }
        public DateTime SendDate { get; set; }
    }

    public static class ModelToViewModel
    {
        public static ContractMailHistoryViewModel ContractMailHistoryModelToViewModel(
            this Models.Entities.EmailContractHistory history)
        {
            return new ContractMailHistoryViewModel()
            {
                Id = history.Id,
                SendDate = history.CreateDate,
                ContractId = history.ContractId,
                Tenant = new ViewTenantViewModel()
                {
                    Id = history.Tenant.Id,
                    Email = history.Tenant.Email,
                    FirstName = history.Tenant.FirstName,
                    LastName = history.Tenant.LastName,
                    Type = history.Tenant.Type,
                    PhoneNo = history.Tenant.PhoneNo
                },
                Mail = history.Mail,
                TenantId = history.TenantId,
                Title = history.Title
            };
        }
    }
}
