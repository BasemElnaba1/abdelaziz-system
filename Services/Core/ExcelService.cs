using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.ViewModels.Contract;
using HossamFullAuth.ViewModels.Payment;
using OfficeOpenXml;
using Type = HossamFullAuth.Models.Enums.Type;

namespace HossamFullAuth.Services.Core
{
    public static class ExcelService
    {
        public static byte[] ContractExcel(ViewContractViewModel contract, string path)
        {
            FileInfo file = new FileInfo(path);
            byte[] result = { };
            //ExcelPackage=>ExcelWorkBook=>ExcelWorkSheet=>Cells

            switch (contract.TypeOfPayment)
            {
                case TypeOfPayment.Cheque:
                    using (var package = new ExcelPackage(file))
                    {
                        var excelWorkBook = package.Workbook;
                        var worksheet = excelWorkBook.Worksheets.First();
                        worksheet.Cells["C3"].Value = contract.Unit.Project.Owner.Name.ToUpper();
                        worksheet.Cells["C4"].Value = contract.Unit.Project.Owner.Address;
                        worksheet.Cells["C5"].Value = $"Phone - 02-{contract.Unit.Project.Owner.PhoneNumber}";
                        worksheet.Cells["C6"].Value = $"TRN - {contract.Unit.Project.Owner.TrnNo}";
                        worksheet.Cells["H7"].Value = contract.CreateDate.ToShortDateString();
                        worksheet.Cells["H9"].Value = contract.InvoiceNo;
                        worksheet.Cells["B15"].Value = contract.Tenant.Name;
                        worksheet.Cells["B16"].Value =
                            $"{contract.Unit.Name} , {contract.Unit.Project.Name} , {contract.Unit.Project.Emirates.ToString()}";
                        worksheet.Cells["B17"].Value = contract.Tenant.OfficeNumber;
                        worksheet.Cells["B18"].Value = contract.Tenant.Email;
                        //worksheet.Cells["F16"].Value =
                        //    $"Contract Created Date: {contract.CreateDate.ToShortDateString()}";
                        worksheet.Cells["F17"].Value = $"Contract Start Date: {contract.StartDate.ToShortDateString()}";
                        worksheet.Cells["F18"].Value = $"Contract End Date: {contract.EndDate.ToShortDateString()}";
                        if (contract.Tenant.Type == Type.HossamFullAuth)
                        {
                            worksheet.Cells["E14"].Value = $"TrnNo: {contract.Tenant.TrnNo}";
                            worksheet.Cells["H36"].Value =
                                contract.HossamFullAuthTaxes == HossamFullAuthTaxes.WithTaxes ? "5.00%" : "0.00%";
                        }
                        else
                        {
                            worksheet.Cells["H36"].Value = "0.00%";
                        }

                        //
                        int rows = 22;
                        foreach (var payment in contract.Payments)
                        {
                            if (payment.Type == PaymentType.RentPayment)
                            {
                                worksheet.Cells[rows, 3].Value = payment.Type.ToString();
                                worksheet.Cells[rows, 2].Value = payment.Date.ToShortDateString();
                                worksheet.Cells[rows, 5].Value = $"{payment.Chqeue.BankName}";
                                worksheet.Cells[rows, 6].Value = $"{payment.Chqeue.ChequeNo}";
                                worksheet.Cells[rows, 7].Value = payment.Amount.ToString(CultureInfo.InvariantCulture);
                                rows++;
                            }
                        }

                        //worksheet.Cells["H37"].Value = contract.Payments.Where(l => l.Type == PaymentType.VatPayment)
                        //    .Sum(l => l.Amount);
                        //
                        worksheet.Cells["E36"].Value = "";

                        result = package.GetAsByteArray();
                    }

                    break;
                case TypeOfPayment.BankTransfer:
                case TypeOfPayment.Cash:
                    using (var package = new ExcelPackage(file))
                    {
                        var excelWorkBook = package.Workbook;
                        var worksheet = excelWorkBook.Worksheets.First();
                        worksheet.Cells["C3"].Value = contract.Unit.Project.Owner.Name.ToUpper();
                        worksheet.Cells["C4"].Value = contract.Unit.Project.Owner.Address;
                        worksheet.Cells["C5"].Value = $"Phone - 02-{contract.Unit.Project.Owner.PhoneNumber}";
                        worksheet.Cells["C6"].Value = $"TRN - {contract.Unit.Project.Owner.TrnNo}";
                        worksheet.Cells["G7"].Value = contract.CreateDate.ToShortDateString();
                        worksheet.Cells["G9"].Value = contract.InvoiceNo;
                        worksheet.Cells["B15"].Value = contract.Tenant.Name;
                        worksheet.Cells["B16"].Value =
                            $"{contract.Unit.Name} , {contract.Unit.Project.Name} , {contract.Unit.Project.Emirates.ToString()}";
                        worksheet.Cells["B17"].Value = contract.Tenant.OfficeNumber;
                        worksheet.Cells["B18"].Value = contract.Tenant.Email;
                        //worksheet.Cells["E16"].Value =
                        //    $"Contract Created Date: {contract.CreateDate.ToShortDateString()}";
                        worksheet.Cells["E17"].Value = $"Contract Start Date: {contract.StartDate.ToShortDateString()}";
                        worksheet.Cells["E18"].Value = $"Contract End Date: {contract.EndDate.ToShortDateString()}";
                        if (contract.Tenant.Type == Type.HossamFullAuth)
                        {
                            worksheet.Cells["E14"].Value = $"TrnNo: {contract.Tenant.TrnNo}";
                            worksheet.Cells["G36"].Value =
                                contract.HossamFullAuthTaxes == HossamFullAuthTaxes.WithTaxes ? "5.00%" : "0.00%";
                        }
                        else
                        {
                            worksheet.Cells["G36"].Value = "0.00%";
                        }

                        //
                        int rows = 22;
                        foreach (var payment in contract.Payments)
                        {
                            if (payment.Type == PaymentType.RentPayment)
                            {
                                worksheet.Cells[rows, 2].Value = payment.Date.ToShortDateString();
                                worksheet.Cells[rows, 3].Value = payment.Type.ToString();
                                worksheet.Cells[rows, 5].Value = "1";
                                worksheet.Cells[rows, 6].Value = payment.Amount.ToString(CultureInfo.InvariantCulture);
                                rows++;
                            }
                        }

                        //worksheet.Cells["G37"].Value = contract.Payments.Where(l => l.Type == PaymentType.VatPayment)
                        //    .Sum(l => l.Amount);
                        //
                      
                        worksheet.Cells["C19"].Value = "";

                        result = package.GetAsByteArray();
                    }

                    break;
            }

            return result;
        }

        public static byte[] WeeklyReportExcel(ICollection<CustomizeViewPaymentViewModel> pending,
            ICollection<CustomizeViewPaymentViewModel> clear,
            ICollection<CustomizeViewPaymentViewModel> bounce,
            ICollection<CustomizeViewContractViewModel> renewed,
            ICollection<CustomizeViewContractViewModel> willEnd,
            ICollection<CustomizeViewPaymentViewModel> anotherPending,
            string projectName, string path)
        {
            FileInfo file = new FileInfo(path);
            byte[] result;
            using (var package = new ExcelPackage(file))
            {
                var excelWorkBook = package.Workbook;
                var worksheet = excelWorkBook.Worksheets[1];
                int count = 1;
                int rows = 7;
                /////////////
                worksheet.Cells["E2"].Value = "All Pending Payments";
                //worksheet.Cells["E3"].Value = $"From Month: {DateTime.Now:MMMM}";
                worksheet.Cells["E1"].Value = $"From Project: {projectName}";

                foreach (var payment in pending)
                {

                    worksheet.Cells[rows, 1].Value = count.ToString();
                    worksheet.Cells[rows, 2].Value = payment.UnitName;
                    worksheet.Cells[rows, 3].Value = payment.TenantName;
                    worksheet.Cells[rows, 4].Value = payment.TypeOfPayment.ToString();
                    worksheet.Cells[rows, 5].Value = payment.Type.ToString();
                    worksheet.Cells[rows, 6].Value = payment.Date.ToShortDateString();
                    worksheet.Cells[rows, 7].Value = payment.Amount;
                    count++;
                    rows++;

                }

                worksheet.Column(1).AutoFit();
                worksheet.Column(2).AutoFit();
                worksheet.Column(3).AutoFit();
                worksheet.Column(4).AutoFit();
                worksheet.Column(5).AutoFit();
                worksheet.Column(6).AutoFit();
                worksheet.Column(7).AutoFit();
                worksheet = excelWorkBook.Worksheets[2];
                count = 1;
                rows = 7;
                worksheet.Cells["E2"].Value = "All Clear Payments";
                worksheet.Cells["E3"].Value = $"From Month: {DateTime.Now.AddMonths(-1):MMMM}";
                worksheet.Cells["E1"].Value = $"From Project: {projectName}";
                foreach (var payment in clear)
                {
                    worksheet.Cells[rows, 1].Value = count.ToString();
                    worksheet.Cells[rows, 2].Value = payment.UnitName;
                    worksheet.Cells[rows, 3].Value = payment.TenantName;
                    worksheet.Cells[rows, 4].Value = payment.TypeOfPayment.ToString();
                    worksheet.Cells[rows, 5].Value = payment.Type.ToString();
                    worksheet.Cells[rows, 6].Value = payment.Date.ToShortDateString();
                    worksheet.Cells[rows, 7].Value = payment.Amount;
                    count++;
                    rows++;
                }

                worksheet.Column(1).AutoFit();
                worksheet.Column(2).AutoFit();
                worksheet.Column(3).AutoFit();
                worksheet.Column(4).AutoFit();
                worksheet.Column(5).AutoFit();
                worksheet.Column(6).AutoFit();
                worksheet.Column(7).AutoFit();
                worksheet = excelWorkBook.Worksheets[3];
                count = 1;
                rows = 7;
                worksheet.Cells["E2"].Value = "All Bounce Payments";
                worksheet.Cells["E1"].Value = $"From Project: {projectName}";
                foreach (var payment in bounce)
                {
                    worksheet.Cells[rows, 1].Value = count.ToString();
                    worksheet.Cells[rows, 2].Value = payment.UnitName;
                    worksheet.Cells[rows, 3].Value = payment.TenantName;
                    worksheet.Cells[rows, 4].Value = payment.TypeOfPayment.ToString();
                    worksheet.Cells[rows, 5].Value = payment.Type.ToString();
                    worksheet.Cells[rows, 6].Value = payment.Date.ToShortDateString();
                    worksheet.Cells[rows, 7].Value = payment.Amount;
                    count++;
                    rows++;
                }

                worksheet.Column(1).AutoFit();
                worksheet.Column(2).AutoFit();
                worksheet.Column(3).AutoFit();
                worksheet.Column(4).AutoFit();
                worksheet.Column(5).AutoFit();
                worksheet.Column(6).AutoFit();
                worksheet.Column(7).AutoFit();
                worksheet = excelWorkBook.Worksheets[4];
                count = 1;
                rows = 7;
                worksheet.Cells["E2"].Value = "All Contract Renewed";
                worksheet.Cells["E3"].Value = $"From Month: {DateTime.Now.AddMonths(-1):MMMM}";
                worksheet.Cells["E1"].Value = $"From Project: {projectName}";
                foreach (var contract in renewed)
                {
                    worksheet.Cells[rows, 1].Value = count.ToString();
                    worksheet.Cells[rows, 2].Value = contract.StartDate.ToShortDateString();
                    worksheet.Cells[rows, 3].Value = contract.EndDate.ToShortDateString();
                    worksheet.Cells[rows, 4].Value = contract.ProjectName;
                    worksheet.Cells[rows, 5].Value = contract.UnitName;
                    worksheet.Cells[rows, 6].Value = contract.TenantName;
                    worksheet.Cells[rows, 7].Value = contract.TawtheeqNo;

                    count++;
                    rows++;
                }

                worksheet.Column(1).AutoFit();
                worksheet.Column(2).AutoFit();
                worksheet.Column(3).AutoFit();
                worksheet.Column(4).AutoFit();
                worksheet.Column(5).AutoFit();
                worksheet.Column(6).AutoFit();
                worksheet.Column(7).AutoFit();
                worksheet = excelWorkBook.Worksheets[5];
                count = 1;
                rows = 7;
                worksheet.Cells["E2"].Value = " All Contract Will Renew";
                worksheet.Cells["E3"].Value = $"From Month: {DateTime.Now:MMMM}";
                worksheet.Cells["E1"].Value = $"From Project: {projectName}";
                foreach (var contract in willEnd.Where(l=>l.ContractState==ContractState.New))
                {
                    worksheet.Cells[rows, 1].Value = count.ToString();
                    worksheet.Cells[rows, 2].Value = contract.StartDate.ToShortDateString();
                    worksheet.Cells[rows, 3].Value = contract.EndDate.ToShortDateString();
                    worksheet.Cells[rows, 4].Value = contract.ProjectName;
                    worksheet.Cells[rows, 5].Value = contract.UnitName;
                    worksheet.Cells[rows, 6].Value = contract.TenantName;
                    worksheet.Cells[rows, 7].Value = contract.TawtheeqNo;
                    count++;
                    rows++;
                }

                worksheet.Column(1).AutoFit();
                worksheet.Column(2).AutoFit();
                worksheet.Column(3).AutoFit();
                worksheet.Column(4).AutoFit();
                worksheet.Column(5).AutoFit();
                worksheet.Column(6).AutoFit();
                worksheet.Column(7).AutoFit();
                worksheet = excelWorkBook.Worksheets[6];
                count = 1;
                rows = 7;
                worksheet.Cells["E2"].Value = "Expected Payments";
                //worksheet.Cells["E3"].Value = $"From Month: {DateTime.Now:MMMM}";
                worksheet.Cells["E1"].Value = $"From Project: {projectName}";

                foreach (var payment in anotherPending)
                {

                    worksheet.Cells[rows, 1].Value = count.ToString();
                    worksheet.Cells[rows, 2].Value = payment.UnitName;
                    worksheet.Cells[rows, 3].Value = payment.TenantName;
                    worksheet.Cells[rows, 4].Value = payment.TypeOfPayment.ToString();
                    worksheet.Cells[rows, 5].Value = payment.Type.ToString();
                    worksheet.Cells[rows, 6].Value = payment.Date.ToShortDateString();
                    worksheet.Cells[rows, 7].Value = payment.Amount;
                    count++;
                    rows++;

                }

                worksheet.Column(1).AutoFit();
                worksheet.Column(2).AutoFit();
                worksheet.Column(3).AutoFit();
                worksheet.Column(4).AutoFit();
                worksheet.Column(5).AutoFit();
                worksheet.Column(6).AutoFit();
                worksheet.Column(7).AutoFit();
                result = package.GetAsByteArray();
            }

            return result;
        }
    }
}
