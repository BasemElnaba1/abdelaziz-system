using System;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using System.Drawing;
using System.Linq;
using HossamFullAuth.Models.Enums;
using HossamFullAuth.Services.Contract;
using HossamFullAuth.Services.Payment;
using HossamFullAuth.Services.Project;
using HossamFullAuth.ViewModels.Report;
using HossamFullAuth.Services.Expenses;
using HossamFullAuth.Services.Unit;
using HossamFullAuth.ViewModels.Payment;

namespace HossamFullAuth.Services.Core
{
    public class MainReportExcel
    {
        private readonly IPaymentManagerService _paymentManagerService;
        private readonly IProjectManagerService _projectManagerService;
        private readonly IExpensesManagerServices _expensesManagerService;
        private readonly IUnitManagerService _unitManagerService;
        private readonly IContractManagerService _contractManagerService;

        public MainReportExcel()
        {
            _paymentManagerService = new PaymentManagerService();
            _projectManagerService = new ProjectManagerService();
            _expensesManagerService = new ExpensesManagerServices();
            _unitManagerService = new UnitManagerService();
            _contractManagerService = new ContractManagerService();
        }

        int _rowIndex = 2;
        ExcelRange _cell;
        ExcelFill _fill;
        Border _border;

        public byte[] GenerateExcel(CreateMainReportViewModel model)
        {
            var listOfUnitIds = _unitManagerService.GetAllUnits()
                .Where(l => l.ProjectId == model.ProjectId)
                .OrderBy(l => l.Id).Select(l => l.Id).ToList();
            // ReSharper disable once UnusedVariable
            var payments =
                _paymentManagerService.GetAllPaymentsInFullDate(model.StartDate, model.EndDate,
                        model.ProjectId)
                    .Where(l => l.ProjectId == model.ProjectId&&
                                l.StartDate<=model.EndDate
                                && (l.DateOfCollect == null || l.DateOfCollect.Value >= model.StartDate))
                    .OrderBy(l => l.UnitId).ToList();

            var expenses = _expensesManagerService.ProjectExpensesReport(
                new ViewModels.Expenses.CreateProjectExpensesReportViewModel
                { FromDate = model.StartDate, ToDate = model.EndDate, ProjectId = model.ProjectId });

            //var firstList = from pay in payments
            //                join exp in expenses on pay.UnitId equals exp.UnitId
            //                select new CustomizeViewPaymentViewModel
            //                {
            //                    Amount = pay.Amount,
            //                    Cash = pay.Cash,
            //                    UnitId = pay.UnitId,
            //                    Cheque = pay.Cheque,
            //                    ContractAmount = pay.ContractAmount,
            //                    ContractId = pay.ContractId,
            //                    ContractState = pay.ContractState,
            //                    CreateDate = pay.CreateDate,
            //                    Date = pay.Date,
            //                    DateOfCollect = pay.DateOfCollect,
            //                    DepositType = pay.DepositType,
            //                    EndDate = pay.EndDate,
            //                    InvoiceNo = pay.InvoiceNo,
            //                    NoOfPayments = pay.NoOfPayments,
            //                    OwnerId = pay.OwnerId,
            //                    OwnerName = pay.OwnerName,
            //                    PaymnetId = pay.PaymnetId,
            //                    ProjectId = pay.ProjectId,
            //                    ProjectName = pay.ProjectName,
            //                    StartDate = pay.StartDate,
            //                    State = pay.State,
            //                    Status = pay.Status,
            //                    TawtheeqNo = pay.TawtheeqNo,
            //                    TenantId = pay.TenantId,
            //                    TenantName = pay.TenantName,
            //                    Transfer = pay.Transfer,
            //                    Type = pay.Type,
            //                    TypeOfPayment = pay.TypeOfPayment,
            //                    UnitName = pay.UnitName,
            //                    UnitState = pay.UnitState,
            //                    UnitExpenses = exp.UnitExpenses,
            //                    GeneralExpenses = exp.GeneralExpenses
            //                };

            int max = payments.Max(l => l.Date).Year;
            int min = payments.Min(l => l.StartDate).Year;
            int cellIndex = 2;
            using (var excelPackage = new ExcelPackage())
            {
                excelPackage.Workbook.Properties.Author = "ABDUL AL AZIZ AL KHOORI";
                excelPackage.Workbook.Properties.Title = "ABDUL AL AZIZ AL KHOORI";

                #region Sheet1

                var sheet = excelPackage.Workbook.Worksheets.Add("Sheet 1");
                sheet.Column(2).Width = 20;
                sheet.Column(3).Width = 20;
                sheet.Column(4).Width = 20;
                sheet.Column(5).Width = 20;
                sheet.Column(6).Width = 20;
                sheet.Column(7).Width = 20;
                sheet.Column(8).Width = 20;
                sheet.Column(9).Width = 20;
                sheet.Column(10).Width = 20;
                sheet.Column(11).Width = 20;
                sheet.Column(12).Width = 20;
                sheet.Column(13).Width = 20;
                sheet.Column(14).Width = 20;
                sheet.Column(15).Width = 35;


                #region Report Header

                sheet.Cells[_rowIndex, 3, _rowIndex, 13].Merge = true;
                _cell = sheet.Cells[_rowIndex, 3];
                _cell.Value =
                    $"Report {model.StartDate.ToShortDateString()} : {model.EndDate.ToShortDateString()} For '{_projectManagerService.Get(model.ProjectId).Name}'";
                _cell.Style.Font.Bold = true;
                _cell.Style.Font.Size = 20;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _rowIndex += 2;

                #endregion

                #region Table Header


                #region Unit

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "Unit";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;
                #endregion

                #region Start Date

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "Start Date";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;
                #endregion

                #region End Date

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "End Date";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;
                #endregion

                #region Amount

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "Amount";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;
                #endregion

                #region Year


                for (int i = min; i <= max; i++)
                {

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = $"{i}";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                }


                #endregion

                #region Bounce Payment

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "Bounce Payment";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;

                #endregion

                #region Total

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "Total";
                _cell.Style.Font.Bold = true;
                _cell.Style.Font.Color.SetColor(Color.Green);
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;

                #endregion

                #region Unit Expenses

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "Unit Expenses";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;

                #endregion

                #region Refund Expenses

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "Refund Expenses";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;

                #endregion

                #region General Expenses

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "General Expenses";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;

                #endregion


                #region VACANT DAYS

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "VACANT DAYS";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;

                #endregion

                #region LOSE

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "LOSE";
                _cell.Style.Font.Bold = true;
                _cell.Style.Font.Color.SetColor(Color.Red);
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;

                #endregion

                #region PROFIT

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "PROFIT";
                _cell.Style.Font.Bold = true;
                _cell.Style.Font.Color.SetColor(Color.Green);
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                cellIndex++;
                #endregion
                #region Notes

                _cell = sheet.Cells[_rowIndex, cellIndex];
                _cell.Value = "Notes";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                #endregion


                #endregion

                #region Table Body

                _rowIndex++;
                decimal total = 0.0M;
                decimal lose = 0.0M;
                decimal unitExp = 0.0M;
                decimal bounce = 0.0M;
                double vacentDays = 0.0;
                decimal generalExp = 0.0M;
                decimal refundExp = 0.0M;
                foreach (var payment in payments.GroupBy(l => l.UnitId).ToList())
                {
                    var currentUnit = _unitManagerService.Get(payment.Key);
                    listOfUnitIds.Remove(payment.Key);
                    cellIndex = 2;

                    #region Unit Name

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = currentUnit.Name;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Start date

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = payment.AsEnumerable().Max(l => l.StartDate).ToShortDateString();
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region End date

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = payment.AsEnumerable().Max(l => l.EndDate).ToShortDateString();
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Contract Amount

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = payment.AsEnumerable().Max(l => l.ContractAmount);
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Year

                    int tmpYear = 0;
                    for (int i = min; i < model.StartDate.Year; i++)
                    {
                        _cell = sheet.Cells[_rowIndex, cellIndex];
                        _cell.Value =
                            payment.AsEnumerable()
                                .Where(l => l.State == State.ClearPayment && l.StartDate.Year == i).Sum(l => l.Amount);
                        total += payment.AsEnumerable()
                            .Where(l => l.State == State.ClearPayment && l.StartDate.Year == i).Sum(l => l.Amount);
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                        cellIndex++;
                        tmpYear = i + 1;
                    }

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    total += payment.AsEnumerable()
                        .Where(l => l.State == State.ClearPayment && l.StartDate.Year == tmpYear)
                        .Sum(l => l.Amount);
                    _cell.Value = payment.AsEnumerable()
                        .Where(l => l.State == State.ClearPayment && l.StartDate.Year == tmpYear)
                        .Sum(l => l.Amount);
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;
                    for (int i = tmpYear + 1; i <= max; i++)
                    {

                        _cell = sheet.Cells[_rowIndex, cellIndex];
                        _cell.Value = payment.AsEnumerable()
                            .Where(l => l.State == State.PendingPayment && l.Date.Year == i).Sum(l => l.Amount);
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                        cellIndex++;

                    }

                    #endregion

                    #region Bounce Payment

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = bounce = payment.AsEnumerable().Where(l => l.State == State.BouncePayment)
                        .Sum(l => l.Amount);
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Total

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = total;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Unit Expenses

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    //_cell.Value = unitExp = _paymentManagerService
                    //    .GetAllExpenses(model.StartDate, model.EndDate, currentUnit.Id)
                    //    .Sum(l => l.Amount);
                    _cell.Value = unitExp = expenses.Where(n => n.UnitId == payment.Key).FirstOrDefault().NonRefundMoeyExp;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Refund Expenses

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    //_cell.Value = unitExp = _paymentManagerService
                    //    .GetAllExpenses(model.StartDate, model.EndDate, currentUnit.Id)
                    //    .Sum(l => l.Amount);
                    _cell.Value = refundExp = expenses.Where(n => n.UnitId == payment.Key).FirstOrDefault().RefundMoneyExp;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region General Expenses

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    //_cell.Value = unitExp = _paymentManagerService
                    //    .GetAllExpenses(model.StartDate, model.EndDate, currentUnit.Id)
                    //    .Sum(l => l.Amount);
                    _cell.Value = generalExp = expenses.Where(n => n.UnitId == payment.Key).FirstOrDefault().GeneralExpenses;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Vacant Days

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    var list = _paymentManagerService.GetLastTwoContract(currentUnit.Id).ToList();

                    /* if (list.Count() <= 1)
                    {
                        _cell.Value = 0;
                    }
                    else
                    {
                        _cell.Value = list.ElementAt(0).StartDate.Subtract(list.ElementAt(1).EndDate).TotalDays;
                    }
                    */
                    if (list.Count == 0)
                    {
                        _cell.Value = vacentDays = 0;

                    }
                    else if (list.Count() == 1)
                    {
                        if (list.FirstOrDefault().EndDate >= model.EndDate)
                        {
                            _cell.Value = vacentDays = 0;
                        }
                        else
                        {
                            _cell.Value = vacentDays = model.EndDate.Subtract(list.FirstOrDefault().EndDate).TotalDays;
                        }

                    }
                    else
                    {
                        if (model.EndDate <= list.ElementAt(0).EndDate)
                        {
                            _cell.Value = vacentDays = 0;
                        }
                        else if (list.ElementAt(1).EndDate >= model.EndDate)
                        {
                            _cell.Value = vacentDays = list.ElementAt(0).StartDate.Subtract(list.ElementAt(1).EndDate)
                                .TotalDays;

                        }
                        else
                        {
                            _cell.Value = vacentDays = model.EndDate.Subtract(list.ElementAt(0).EndDate).TotalDays;
                        }
                    }


                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Lose

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    if (list.FirstOrDefault() != null)
                    {
                        // ReSharper disable once PossibleNullReferenceException
                        _cell.Value = lose =
                            (decimal)(vacentDays) *
                            (list.FirstOrDefault().ContractAmount /
                             // ReSharper disable once PossibleNullReferenceException
                             (decimal)(list.FirstOrDefault().EndDate
                                 // ReSharper disable once PossibleNullReferenceException
                                 .Subtract(list.FirstOrDefault().StartDate).TotalDays));

                        /*
                        _cell = sheet.Cells[_rowIndex, cellIndex + 2];
                        _cell.Value =
                            $"{vacentDays}*({list.FirstOrDefault().ContractAmount}/{(list.FirstOrDefault().EndDate.Subtract(list.FirstOrDefault().StartDate).TotalDays)})";
                            */
                    }

                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Profit

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = total - lose - unitExp - refundExp - generalExp - bounce;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Contract Status

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    switch (list.FirstOrDefault().ContractState)
                    {
                        case ContractState.Close:
                            _cell.Value = "Close";
                            _fill.BackgroundColor.SetColor(Color.Red);
                            break;
                        case ContractState.Terminate:
                            _cell.Value = "Terminate";
                            _fill.BackgroundColor.SetColor(Color.Yellow);
                            break;
                        default:
                            _fill.BackgroundColor.SetColor(Color.White);
                            break;
                    }


                    #endregion

                    total = 0.0M;
                    lose = 0.0M;
                    unitExp = 0.0M;
                    generalExp = 0.0M;
                    bounce = 0.0M;
                    refundExp = 0.0M;

                    _rowIndex++;
                }


                //Unit Not Have Payment
                foreach (var unitId in listOfUnitIds)
                {
                    cellIndex = 2;
                    vacentDays = 0.0;
                    var currentUnit = _unitManagerService.Get(unitId);

                    #region Unit Name

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = currentUnit.Name;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Start Date

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region End Date

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Contract Amount

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = 0;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion


                    var currentContract = _paymentManagerService.GetLastTwoContract(currentUnit.Id).ToList();

                    #region Year

                    int tmpYear = 0;
                    for (int i = min; i < model.StartDate.Year; i++)
                    {
                        _cell = sheet.Cells[_rowIndex, cellIndex];
                        _cell.Value = 0;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                        cellIndex++;
                        tmpYear = i + 1;
                    }

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = 0;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;
                    for (int i = tmpYear + 1; i <= max; i++)
                    {

                        _cell = sheet.Cells[_rowIndex, cellIndex];
                        _cell.Value = 0;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                        cellIndex++;

                    }

                    #endregion

                    #region Bounce Payment

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = bounce = 0;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Total

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = total = 0;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Unit Expenses

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    //_cell.Value = unitExp = _paymentManagerService
                    //    .GetAllExpenses(model.StartDate, model.EndDate, currentUnit.Id)
                    //    .Sum(l => l.Amount);
                    _cell.Value = unitExp = expenses.Where(n => n.UnitId == unitId).FirstOrDefault().NonRefundMoeyExp;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Refund Expenses

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    //_cell.Value = unitExp = _paymentManagerService
                    //    .GetAllExpenses(model.StartDate, model.EndDate, currentUnit.Id)
                    //    .Sum(l => l.Amount);
                    _cell.Value = refundExp = expenses.Where(n => n.UnitId == unitId).FirstOrDefault().RefundMoneyExp;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region General Expenses

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    //_cell.Value = unitExp = _paymentManagerService
                    //    .GetAllExpenses(model.StartDate, model.EndDate, currentUnit.Id)
                    //    .Sum(l => l.Amount);
                    _cell.Value = generalExp = expenses.Where(n => n.UnitId == unitId).FirstOrDefault().GeneralExpenses;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Vacant Days

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    var list = _paymentManagerService.GetLastTwoContract(currentUnit.Id).ToList();

                    /* if (list.Count() <= 1)
                    {
                        _cell.Value = 0;
                    }
                    else
                    {
                        _cell.Value = list.ElementAt(0).StartDate.Subtract(list.ElementAt(1).EndDate).TotalDays;
                    }
                    */
                    if (list.Count == 0)
                    {
                        _cell.Value = vacentDays = 0;

                    }
                    else if (list.Count() == 1)
                    {
                        if (list.FirstOrDefault().EndDate >= model.EndDate)
                        {
                            _cell.Value = vacentDays = 0;
                        }
                        else
                        {
                            _cell.Value = vacentDays = model.EndDate.Subtract(list.FirstOrDefault().EndDate).TotalDays;
                        }

                    }
                    else
                    {
                        if (model.EndDate <= list.ElementAt(0).EndDate)
                        {
                            _cell.Value = vacentDays = 0;
                        }
                        else if (list.ElementAt(1).EndDate >= model.EndDate)
                        {
                            _cell.Value = vacentDays = list.ElementAt(0).StartDate.Subtract(list.ElementAt(1).EndDate)
                                .TotalDays;

                        }
                        else
                        {
                            _cell.Value = vacentDays = model.EndDate.Subtract(list.ElementAt(0).EndDate).TotalDays;
                        }
                    }


                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Lose

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    if (list.FirstOrDefault() != null)
                    {
                        // ReSharper disable once PossibleNullReferenceException
                        _cell.Value = lose =
                            (decimal)(vacentDays) *
                            (list.FirstOrDefault().ContractAmount /
                             // ReSharper disable once PossibleNullReferenceException
                             (decimal)(list.FirstOrDefault().EndDate
                                 // ReSharper disable once PossibleNullReferenceException
                                 .Subtract(list.FirstOrDefault().StartDate).TotalDays));

                        /*
                        _cell = sheet.Cells[_rowIndex, cellIndex + 2];
                        _cell.Value =
                            $"{vacentDays}*({list.FirstOrDefault().ContractAmount}/{(list.FirstOrDefault().EndDate.Subtract(list.FirstOrDefault().StartDate).TotalDays)})";
                            */
                    }

                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Profit

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Value = total - lose - unitExp - refundExp - generalExp - bounce;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    cellIndex++;

                    #endregion

                    #region Contract Status

                    _cell = sheet.Cells[_rowIndex, cellIndex];
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;
                    _cell.Value = "No Contract For This Unit";
                    _fill.BackgroundColor.SetColor(Color.White);


                    #endregion


                    _rowIndex++;
                }

                #endregion

                #endregion

                #region Sheet 2

                _rowIndex = 2;
                var sheet2 = excelPackage.Workbook.Worksheets.Add("Sheet 2");
                sheet2.Column(2).Width = 20;
                sheet2.Column(3).Width = 20;
                sheet2.Column(4).Width = 20;
                sheet2.Column(5).Width = 20;
                sheet2.Column(6).Width = 20;
                sheet2.Column(7).Width = 40;
                sheet2.Column(8).Width = 20;
                sheet2.Column(9).Width = 20;
                sheet2.Column(10).Width = 20;

                foreach (var payment in payments.GroupBy(l => l.UnitId).ToList())
                {
                    #region Report Header

                    sheet2.Cells[_rowIndex, 2, _rowIndex, 9].Merge = true;
                    _cell = sheet2.Cells[_rowIndex, 2];
                    _cell.Value =
                        $"Payments {model.StartDate.ToShortDateString()} : {model.EndDate.ToShortDateString()} For '{payment.FirstOrDefault()?.UnitName}' '{payment.FirstOrDefault()?.ProjectName}'";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.Font.Size = 20;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _rowIndex += 2;

                    #endregion

                    #region Table Header


                    #region Start Date

                    _cell = sheet2.Cells[_rowIndex, 2];
                    _cell.Value = "Date";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Date Of Collect

                    _cell = sheet2.Cells[_rowIndex, 3];
                    _cell.Value = "Date Of Collect";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region State

                    _cell = sheet2.Cells[_rowIndex, 4];
                    _cell.Value = "State";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Amount

                    _cell = sheet2.Cells[_rowIndex, 5];
                    _cell.Value = "Amount";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Type Of Payment

                    _cell = sheet2.Cells[_rowIndex, 6];
                    _cell.Value = "Type Of Payment";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Tenant

                    _cell = sheet2.Cells[_rowIndex, 7];
                    _cell.Value = "Tenant";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Start Date

                    _cell = sheet2.Cells[_rowIndex, 8];
                    _cell.Value = "Contract Start Date";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region End Date

                    _cell = sheet2.Cells[_rowIndex, 9];
                    _cell.Value = "Contract End Date";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Contract Amonut

                    _cell = sheet2.Cells[_rowIndex, 10];
                    _cell.Value = "Contract Amount";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    _rowIndex += 1;

                    #endregion

                    foreach (var item in payment.OrderBy(l => l.Date))
                    {
                        #region Table Body

                        #region Date

                        _cell = sheet2.Cells[_rowIndex, 2];
                        _cell.Value = item.Date.ToShortDateString();
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Date Of Collect

                        _cell = sheet2.Cells[_rowIndex, 3];
                        _cell.Value = item.DateOfCollectStr;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region State

                        _cell = sheet2.Cells[_rowIndex, 4];
                        _cell.Value = item.StateStr;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(item.State == State.BouncePayment ? Color.Red : Color.White);

                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Amount

                        _cell = sheet2.Cells[_rowIndex, 5];
                        _cell.Value = item.Amount;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Type Of Payment

                        _cell = sheet2.Cells[_rowIndex, 6];
                        _cell.Value = item.TypeOfPaymentStr;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Tenant

                        _cell = sheet2.Cells[_rowIndex, 7];
                        _cell.Value = item.TenantName;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Start Date

                        _cell = sheet2.Cells[_rowIndex, 8];
                        _cell.Value = item.StartDateString;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region End Date

                        _cell = sheet2.Cells[_rowIndex, 9];
                        _cell.Value = item.EndDateString;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Contract Amount

                        _cell = sheet2.Cells[_rowIndex, 10];
                        _cell.Value = item.ContractAmount;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        _rowIndex++;

                        #region Expenses

                        _cell = sheet2.Cells[_rowIndex, 2];
                        _cell.Value = "Unit Expenses";
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.LightGray);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style =
                            _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion


                        #region Expenses Value

                        _cell = sheet2.Cells[_rowIndex, 3];
                        _cell.Value =
                            _expensesManagerService
                                .GetExpencesValueForUnit(new ViewModels.Expenses.CreateProjectExpensesReportViewModel
                                {
                                    FromDate = model.StartDate,
                                    ToDate = model.EndDate,
                                    UnitId = item.UnitId,
                                    ProjectId = model.ProjectId
                                });
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #endregion
                    }

                    _rowIndex += 2;
                }

                #endregion

                return excelPackage.GetAsByteArray();

            }
        }

        public byte[] GenerateMonthly2ReportExcel(CreateMainReportViewModel model)
        {
            var listOfUnitIds = _unitManagerService.GetAllUnits()
                .Where(l => l.ProjectId == model.ProjectId)
                .OrderBy(l => l.Id).Select(l => l.Id).ToList();
            // ReSharper disable once UnusedVariable
            var payments =
                _paymentManagerService.GetAllPaymentsInFullDate(model.StartDate, model.EndDate,
                        model.ProjectId)
                    .Where(l => l.ProjectId == model.ProjectId
                                && l.Date <= model.EndDate
                                && (l.DateOfCollect == null || l.DateOfCollect.Value >= model.StartDate &&
                                    l.DateOfCollect.Value <= model.EndDate))
                    .OrderBy(l => l.UnitId).ToList();

            var expenses = _expensesManagerService.ProjectExpensesReport(
                new ViewModels.Expenses.CreateProjectExpensesReportViewModel
                { FromDate = model.StartDate, ToDate = model.EndDate, ProjectId = model.ProjectId });

            var query = from payment in payments
                        join expense in expenses
                            on payment.UnitId equals expense.UnitId
                        select new
                        {
                            payment.UnitName,
                            payment.UnitState,
                            payment.StartDate,
                            payment.EndDate,
                            payment.State,
                            payment.UnitId,
                            payment.Amount,
                            expense.UnitExpenses,
                            expense.GeneralExpenses
                        };


            using (var excelPackage = new ExcelPackage())
            {
                excelPackage.Workbook.Properties.Author = "ABDUL AL AZIZ AL KHOORI";
                excelPackage.Workbook.Properties.Title = "ABDUL AL AZIZ AL KHOORI";

                #region Sheet1

                var sheet = excelPackage.Workbook.Worksheets.Add("Sheet 1");
                sheet.Column(2).Width = 20;
                sheet.Column(3).Width = 20;
                sheet.Column(4).Width = 20;
                sheet.Column(5).Width = 20;
                sheet.Column(6).Width = 20;
                sheet.Column(7).Width = 20;
                sheet.Column(8).Width = 20;
                sheet.Column(9).Width = 20;
                sheet.Column(10).Width = 20;
                sheet.Column(11).Width = 20;


                #region Report Header

                sheet.Cells[_rowIndex, 3, _rowIndex, 13].Merge = true;
                _cell = sheet.Cells[_rowIndex, 3];
                _cell.Value =
                    $"Report {model.StartDate.ToShortDateString()} : {model.EndDate.ToShortDateString()} For '{_projectManagerService.Get(model.ProjectId).Name}'";
                _cell.Style.Font.Bold = true;
                _cell.Style.Font.Size = 20;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _rowIndex += 2;

                #endregion

                #region Table Header


                #region Unit

                _cell = sheet.Cells[_rowIndex, 2];
                _cell.Value = "Unit";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                #endregion

                #region Unit State

                _cell = sheet.Cells[_rowIndex, 3];
                _cell.Value = "State";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                #endregion

                #region Start Date

                _cell = sheet.Cells[_rowIndex, 4];
                _cell.Value = "Start Date";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                #endregion

                #region End Date

                _cell = sheet.Cells[_rowIndex, 5];
                _cell.Value = "End Date";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                #endregion

                #region Received Payment

                _cell = sheet.Cells[_rowIndex, 6];
                _cell.Value = "Received Payment";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                #endregion

                #region Pending Payment

                _cell = sheet.Cells[_rowIndex, 7];
                _cell.Value = "Pending Payment";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                #endregion


                #region Bounce Payment

                _cell = sheet.Cells[_rowIndex, 8];
                _cell.Value = "Bounce Payment";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                #endregion

                #region VACANT DAYS

                _cell = sheet.Cells[_rowIndex, 9];
                _cell.Value = "VACANT DAYS";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;


                #endregion

                #region LOSE

                _cell = sheet.Cells[_rowIndex, 10];
                _cell.Value = "LOSE";
                _cell.Style.Font.Bold = true;
                _cell.Style.Font.Color.SetColor(Color.Red);
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                #endregion

                #region Unit Expenses

                _cell = sheet.Cells[_rowIndex, 11];
                _cell.Value = "Unit Expenses";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                #endregion

                #region Refund Expenses

                _cell = sheet.Cells[_rowIndex, 12];
                _cell.Value = "Refund Expenses";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                #endregion

                #region General Expenses

                _cell = sheet.Cells[_rowIndex, 13];
                _cell.Value = "General";
                _cell.Style.Font.Bold = true;
                _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                _fill = _cell.Style.Fill;
                _fill.PatternType = ExcelFillStyle.Solid;
                _fill.BackgroundColor.SetColor(Color.LightGray);
                _border = _cell.Style.Border;
                _border.Bottom.Style =
                    _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                #endregion

                #endregion

                #region Table Body

                _rowIndex++;
                var vacentDays = 0.0;

                foreach (var payment in query.GroupBy(l => l.UnitId).ToList())
                {
                    vacentDays = 0.0;
                    listOfUnitIds.Remove(payment.Key);
                    var currentUnit = _unitManagerService.Get(payment.Key);

                    #region Unit Name

                    _cell = sheet.Cells[_rowIndex, 2];
                    _cell.Value = currentUnit.Name;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Unit State

                    _cell = sheet.Cells[_rowIndex, 3];
                    _cell.Value = currentUnit.UnitState;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Start date

                    _cell = sheet.Cells[_rowIndex, 4];
                    _cell.Value = payment.AsEnumerable().Max(l => l.StartDate).ToShortDateString();
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region End date

                    _cell = sheet.Cells[_rowIndex, 5];
                    _cell.Value = payment.AsEnumerable().Max(l => l.EndDate).ToShortDateString();
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Received Payment

                    _cell = sheet.Cells[_rowIndex, 6];
                    _cell.Value = payment.AsEnumerable().Where(l => l.State == State.ClearPayment)
                        .Sum(l => l.Amount);
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Pending Payment

                    _cell = sheet.Cells[_rowIndex, 7];
                    _cell.Value = payment.AsEnumerable().Where(l => l.State == State.PendingPayment)
                        .Sum(l => l.Amount);
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Bounce Payment

                    _cell = sheet.Cells[_rowIndex, 8];
                    _cell.Value = payment.AsEnumerable().Where(l => l.State == State.BouncePayment)
                        .Sum(l => l.Amount);
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Vacant Days

                    _cell = sheet.Cells[_rowIndex, 9];

                    var list = _paymentManagerService.GetLastTwoContract(currentUnit.Id).ToList();
                    //if (list.Count() <= 1)
                    //{
                    //    _cell.Value = 0;
                    //}
                    //else
                    //{
                    //    _cell.Value = list.ElementAt(0).StartDate.Subtract(list.ElementAt(1).EndDate).TotalDays;
                    //}
                    /////



                    if (list.Count == 0)
                    {
                        _cell.Value = 0;

                    }
                    else if (list.Count() == 1)
                    {
                        if (list.FirstOrDefault().EndDate >= model.EndDate)
                        {
                            _cell.Value = 0;
                        }
                        else
                        {
                            _cell.Value = vacentDays = model.EndDate.Subtract(list.FirstOrDefault().EndDate).TotalDays;
                        }

                    }
                    else
                    {
                        if (model.EndDate <= list.ElementAt(0).EndDate)
                        {
                            _cell.Value = vacentDays = 0;
                        }
                        else if (list.ElementAt(1).EndDate >= model.EndDate)
                        {
                            _cell.Value = vacentDays = list.ElementAt(0).StartDate.Subtract(list.ElementAt(1).EndDate)
                                .TotalDays;

                        }
                        else
                        {
                            _cell.Value = vacentDays = model.EndDate.Subtract(list.ElementAt(0).EndDate).TotalDays;
                        }
                    }


                    //
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;


                    #endregion

                    #region Lose

                    _cell = sheet.Cells[_rowIndex, 10];
                    //


                    //
                    if (list.Count() <= 1)
                    {
                        var temp =
                            (decimal)(vacentDays) *
                            (list.FirstOrDefault().ContractAmount / (decimal)(list.FirstOrDefault().EndDate
                                .Subtract(list.FirstOrDefault().StartDate).TotalDays));
                        _cell.Value = temp;
                    }
                    else
                    {
                        var temp =
                            (decimal)(vacentDays) *
                            (list.FirstOrDefault().ContractAmount / (decimal)(list.FirstOrDefault().EndDate
                                .Subtract(list.FirstOrDefault().StartDate).TotalDays));
                        _cell.Value = temp;
                    }

                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;


                    #endregion

                    #region Unit Expenses

                    _cell = sheet.Cells[_rowIndex, 11];
                    _cell.Value = expenses.Where(n => n.UnitId == currentUnit.Id).FirstOrDefault().NonRefundMoeyExp;
                        //_paymentManagerService
                        //.GetAllExpenses(model.StartDate, model.EndDate, currentUnit.Id)
                        //.Sum(l => l.Amount);
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Refund Expenses

                    _cell = sheet.Cells[_rowIndex, 12];
                    _cell.Value = expenses.Where(n => n.UnitId == currentUnit.Id).FirstOrDefault().RefundMoneyExp;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region General

                    _cell = sheet.Cells[_rowIndex, 13];
                    _cell.Value = payment.AsEnumerable().FirstOrDefault().GeneralExpenses;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion


                    _rowIndex++;
                }

                //Unit Not Have Payment
                foreach (var unitId in listOfUnitIds)
                {
                    vacentDays = 0.0;
                    var currentUnit = _unitManagerService.Get(unitId);

                    #region Unit Name

                    _cell = sheet.Cells[_rowIndex, 2];
                    _cell.Value = currentUnit.Name;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Unit State

                    _cell = sheet.Cells[_rowIndex, 3];
                    _cell.Value = currentUnit.UnitState;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    var currentContract = _paymentManagerService.GetLastTwoContract(currentUnit.Id).ToList();

                    #region Start date

                    _cell = sheet.Cells[_rowIndex, 4];
                    _cell.Value = currentContract.Any()
                        ? currentContract.AsEnumerable().Max(l => l.StartDate).ToShortDateString()
                        : "";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region End date

                    _cell = sheet.Cells[_rowIndex, 5];
                    _cell.Value = currentContract.Any()
                        ? currentContract.AsEnumerable().Max(l => l.EndDate).ToShortDateString()
                        : "";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Received Payment

                    _cell = sheet.Cells[_rowIndex, 6];
                    _cell.Value = 0;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Pending Payment

                    _cell = sheet.Cells[_rowIndex, 7];
                    _cell.Value = 0;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Bounce Payment

                    _cell = sheet.Cells[_rowIndex, 8];
                    _cell.Value = 0;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Vacant Days

                    _cell = sheet.Cells[_rowIndex, 9];

                    var list = _paymentManagerService.GetLastTwoContract(currentUnit.Id).ToList();

                    if (list.Count == 0)
                    {
                        _cell.Value = 0;

                    }
                    else if (list.Count() == 1)
                    {
                        if (list.FirstOrDefault().EndDate >= DateTime.Today)
                        {
                            _cell.Value = 0;
                        }
                        else
                        {
                            _cell.Value = vacentDays = DateTime.Today.Subtract(list.FirstOrDefault().EndDate).TotalDays;
                        }

                    }
                    else
                    {
                        _cell.Value = vacentDays =
                            list.ElementAt(0).StartDate.Subtract(list.ElementAt(1).EndDate).TotalDays;
                    }

                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;


                    #endregion

                    #region Lose

                    _cell = sheet.Cells[_rowIndex, 10];
                    if (list.Count == 0)
                    {
                        _cell.Value = 0;
                    }
                    else if (list.Count() == 1)
                    {
                        if (list.FirstOrDefault().EndDate >= DateTime.Today)
                        {
                            _cell.Value = 0;
                        }
                        else
                        {
                            var temp =
                                (decimal)(vacentDays) *
                                (list.FirstOrDefault().ContractAmount / (decimal)(list.FirstOrDefault().EndDate
                                    .Subtract(list.FirstOrDefault().StartDate).TotalDays));
                            _cell.Value = temp;
                        }
                    }
                    else
                    {
                        var temp =
                            (decimal)(vacentDays) *
                            (list.FirstOrDefault().ContractAmount / (decimal)(list.FirstOrDefault().EndDate
                                .Subtract(list.FirstOrDefault().StartDate).TotalDays));
                        _cell.Value = temp;
                    }

                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;


                    #endregion

                    #region Unit Expenses

                    _cell = sheet.Cells[_rowIndex, 11];
                    _cell.Value = expenses.Where(n => n.UnitId == currentUnit.Id).FirstOrDefault().NonRefundMoeyExp;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Refund Expenses

                    _cell = sheet.Cells[_rowIndex, 12];
                    _cell.Value = expenses.Where(n => n.UnitId == currentUnit.Id).FirstOrDefault().RefundMoneyExp;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region General

                    _cell = sheet.Cells[_rowIndex, 13];
                    _cell.Value = expenses.FirstOrDefault(l => l.UnitId == currentUnit.Id).GeneralExpenses;
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.White);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style = _border.Top.Style =
                        _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    _rowIndex++;
                }

                #endregion

                #endregion

                #region Sheet 2

                _rowIndex = 2;
                var sheet2 = excelPackage.Workbook.Worksheets.Add("Sheet 2");
                sheet2.Column(2).Width = 20;
                sheet2.Column(3).Width = 20;
                sheet2.Column(4).Width = 20;
                sheet2.Column(5).Width = 20;
                sheet2.Column(6).Width = 20;
                sheet2.Column(7).Width = 40;
                sheet2.Column(8).Width = 20;
                sheet2.Column(9).Width = 20;
                sheet2.Column(10).Width = 20;
                foreach (var payment in payments.GroupBy(l => l.UnitId).ToList())
                {
                    #region Report Header

                    sheet2.Cells[_rowIndex, 2, _rowIndex, 9].Merge = true;
                    _cell = sheet2.Cells[_rowIndex, 2];
                    _cell.Value =
                        $"Payments {model.StartDate.ToShortDateString()} : {model.EndDate.ToShortDateString()} For '{payment.FirstOrDefault()?.UnitName}' '{payment.FirstOrDefault()?.ProjectName}'";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.Font.Size = 20;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _rowIndex += 2;

                    #endregion

                    #region Table Header


                    #region Start Date

                    _cell = sheet2.Cells[_rowIndex, 2];
                    _cell.Value = "Date";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Date Of Collect

                    _cell = sheet2.Cells[_rowIndex, 3];
                    _cell.Value = "Date Of Collect";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region State

                    _cell = sheet2.Cells[_rowIndex, 4];
                    _cell.Value = "State";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Amount

                    _cell = sheet2.Cells[_rowIndex, 5];
                    _cell.Value = "Amount";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Type Of Payment

                    _cell = sheet2.Cells[_rowIndex, 6];
                    _cell.Value = "Type Of Payment";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Tenant

                    _cell = sheet2.Cells[_rowIndex, 7];
                    _cell.Value = "Tenant";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Start Date

                    _cell = sheet2.Cells[_rowIndex, 8];
                    _cell.Value = "Contract Start Date";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region End Date

                    _cell = sheet2.Cells[_rowIndex, 9];
                    _cell.Value = "Contract End Date";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    #region Contract Amonut

                    _cell = sheet2.Cells[_rowIndex, 10];
                    _cell.Value = "Contract Amount";
                    _cell.Style.Font.Bold = true;
                    _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    _fill = _cell.Style.Fill;
                    _fill.PatternType = ExcelFillStyle.Solid;
                    _fill.BackgroundColor.SetColor(Color.LightGray);
                    _border = _cell.Style.Border;
                    _border.Bottom.Style =
                        _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                    #endregion

                    _rowIndex += 1;

                    #endregion

                    foreach (var item in payment.OrderBy(l => l.Date))
                    {
                        #region Table Body

                        #region Id

                        /*
                        _cell = sheet2.Cells[_rowIndex, 1];
                        _cell.Value = item.PaymnetId;
                        */

                        #endregion

                        #region Date

                        _cell = sheet2.Cells[_rowIndex, 2];
                        _cell.Value = item.Date.ToShortDateString();
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Date Of Collect

                        _cell = sheet2.Cells[_rowIndex, 3];
                        _cell.Value = item.DateOfCollectStr;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region State

                        _cell = sheet2.Cells[_rowIndex, 4];
                        _cell.Value = item.StateStr;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(item.State == State.BouncePayment ? Color.Red : Color.White);

                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Amount

                        _cell = sheet2.Cells[_rowIndex, 5];
                        _cell.Value = item.Amount;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Type Of Payment

                        _cell = sheet2.Cells[_rowIndex, 6];
                        _cell.Value = item.TypeOfPaymentStr;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Tenant

                        _cell = sheet2.Cells[_rowIndex, 7];
                        _cell.Value = item.TenantName;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Start Date

                        _cell = sheet2.Cells[_rowIndex, 8];
                        _cell.Value = item.StartDateString;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region End Date

                        _cell = sheet2.Cells[_rowIndex, 9];
                        _cell.Value = item.EndDateString;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #region Contract Amount

                        _cell = sheet2.Cells[_rowIndex, 10];
                        _cell.Value = item.ContractAmount;
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        _rowIndex++;

                        #region Expenses

                        _cell = sheet2.Cells[_rowIndex, 2];
                        _cell.Value = "Unit Expenses";
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.LightGray);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style =
                            _border.Top.Style = _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion


                        #region Expenses Value

                        _cell = sheet2.Cells[_rowIndex, 3];
                        _cell.Value = _paymentManagerService.GetAllExpenses(model.StartDate, model.EndDate, item.UnitId)
                            .Sum(l => l.Amount);
                        _cell.Style.Font.Bold = true;
                        _cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                        _cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                        _fill = _cell.Style.Fill;
                        _fill.PatternType = ExcelFillStyle.Solid;
                        _fill.BackgroundColor.SetColor(Color.White);
                        _border = _cell.Style.Border;
                        _border.Bottom.Style = _border.Top.Style =
                            _border.Right.Style = _border.Left.Style = ExcelBorderStyle.Thin;

                        #endregion

                        #endregion
                    }

                    _rowIndex += 2;
                }

                #endregion

                return excelPackage.GetAsByteArray();
            }
        }
    }
}
