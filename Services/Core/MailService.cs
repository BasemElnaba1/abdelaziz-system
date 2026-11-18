using System;
using System.Globalization;
using HossamFullAuth.ViewModels.ApplicationLog;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Payment;
using HossamFullAuth.ViewModels.Request;

namespace HossamFullAuth.Services.Core
{
    public static class MailService
    {
        public static string HandleOne(string mail, ViewContractViewModel contract)
        {
            mail = mail.Replace("-tenant-", contract.Tenant.Name);
            mail = mail.Replace("-name-", contract.Unit.Name);
            mail = mail.Replace("-address-", contract.Unit.Project.Address);
            mail = mail.Replace("-endDate-", contract.EndDate.ToShortDateString());
            mail = mail.Replace("-amount-", contract.ContractAmount.ToString(CultureInfo.InvariantCulture));
            mail = mail.Replace("-oneweekafterexpiration-", contract.EndDate.AddDays(7).ToShortDateString());
            return mail;
        }

        public static string HandleTwo(string mail, ViewContractViewModel contract, string evacuation, DateTime date)
        {
            mail = mail.Replace("-tenant-", contract.Tenant.Name);
            mail = mail.Replace("-number-", contract.Unit.Name);
            mail = mail.Replace("-date-", date.ToShortDateString());
            mail = mail.Replace("-evacuation-", evacuation);
            return mail;
        }

        public static string HandleThree(string mail, ViewContractViewModel contract, string announcing)
        {
            mail = mail.Replace("-tenant-", contract.Tenant.Name);
            mail = mail.Replace("-announcing-", announcing);
            return mail;
        }

        public static string HandleFour(string mail, ViewPaymentViewModel payment, string reason)
        {
            mail = mail.Replace("-tenant-", payment.Contract.Tenant.Name);
            mail = mail.Replace("-chequeno-", payment.Chqeue.ChequeNo);
            mail = mail.Replace("-bankname-", payment.Chqeue.BankName);
            mail = mail.Replace("-dd-", payment.Date.ToShortDateString());
            mail = mail.Replace("-reason-", reason);
            return mail;
        }

        public static string UnitRequestEmail(string mail, ViewRequestViewModel req)
        {
            mail = mail.Replace("-supplierName-", req.Supplier.Name);
            mail = mail.Replace("-unitName-", req.Unit.Name);
            mail = mail.Replace("-projectName-", req.Project.Name);
            mail = mail.Replace("-description-", req.Description);
            return mail;
        }

        public static string projectRequestEmail(string mail, ViewRequestViewModel req)
        {
            mail = mail.Replace("-supplierName-", req.Supplier.Name);
            mail = mail.Replace("-projectName-", req.Project.Name);
            mail = mail.Replace("-description-", req.Description);
            return mail;
        }
    }
}
