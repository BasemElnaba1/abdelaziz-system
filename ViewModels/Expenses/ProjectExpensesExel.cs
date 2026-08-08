using OfficeOpenXml;
using OfficeOpenXml.Style;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class ProjectExpensesExel
    {
        int rowIndex = 2;
        ExcelRange cell;
        ExcelFill fill;
        Border border;

        public byte[] GenerateExel(List<ViewProjectExpensesReportViewModel> list , string header)
        {
            using (var excelpackage = new ExcelPackage())
            {
                excelpackage.Workbook.Properties.Author = "ABDUL AL AZIZ AL KHOORI";
                excelpackage.Workbook.Properties.Title = "ABDUL AL AZIZ AL KHOORI";
                var sheet = excelpackage.Workbook.Worksheets.Add("HossamFullAuth Excel");
                sheet.Column(2).Width = 20;
                sheet.Column(3).Width = 20;
                sheet.Column(4).Width = 20;
                sheet.Column(5).Width = 20;

                #region Report Header

                sheet.Cells[rowIndex, 3, rowIndex, 4].Merge = true;
                cell = sheet.Cells[rowIndex, 3];
                cell.Value = header;
                cell.Style.Font.Bold = true;
                cell.Style.Font.Size = 20;
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                rowIndex += 2;
                #endregion

                #region Tablr Header

                #region UnitNumber
                cell = sheet.Cells[rowIndex, 2];
                cell.Value = "Unit No.";
                cell.Style.Font.Bold = true;
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                fill = cell.Style.Fill;
                fill.PatternType = ExcelFillStyle.Solid;
                fill.BackgroundColor.SetColor(Color.LightGray);
                border = cell.Style.Border;
                border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                #endregion

                #region Gen.expenses
                cell = sheet.Cells[rowIndex, 3];
                cell.Value = "Gen.expenses";
                cell.Style.Font.Bold = true;
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                fill = cell.Style.Fill;
                fill.PatternType = ExcelFillStyle.Solid;
                fill.BackgroundColor.SetColor(Color.LightGray);
                border = cell.Style.Border;
                border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                #endregion

                #region Unit expenses
                cell = sheet.Cells[rowIndex, 4];
                cell.Value = "Unit expenses";
                cell.Style.Font.Bold = true;
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                fill = cell.Style.Fill;
                fill.PatternType = ExcelFillStyle.Solid;
                fill.BackgroundColor.SetColor(Color.LightGray);
                border = cell.Style.Border;
                border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                #endregion

                #region Total.
                cell = sheet.Cells[rowIndex, 5];
                cell.Value = "Total.";
                cell.Style.Font.Bold = true;
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                fill = cell.Style.Fill;
                fill.PatternType = ExcelFillStyle.Solid;
                fill.BackgroundColor.SetColor(Color.LightGray);
                border = cell.Style.Border;
                border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                #endregion


                rowIndex += 1;

                #endregion

                #region Table Body
                foreach (var item in list)
                {
                    #region UnitNumber
                    cell = sheet.Cells[rowIndex, 2];
                    cell.Value = item.UnitNumber;
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    fill = cell.Style.Fill;
                    fill.PatternType = ExcelFillStyle.Solid;
                    fill.BackgroundColor.SetColor(Color.White);
                    border = cell.Style.Border;
                    border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                    #endregion

                    #region GeneralExpenses
                    cell = sheet.Cells[rowIndex, 3];
                    cell.Value = item.GeneralExpenses;
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    fill = cell.Style.Fill;
                    fill.PatternType = ExcelFillStyle.Solid;
                    fill.BackgroundColor.SetColor(Color.White);
                    border = cell.Style.Border;
                    border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                    #endregion

                    #region UnitExpenses
                    cell = sheet.Cells[rowIndex, 4];
                    cell.Value = item.UnitExpenses;
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    fill = cell.Style.Fill;
                    fill.PatternType = ExcelFillStyle.Solid;
                    fill.BackgroundColor.SetColor(Color.White);
                    border = cell.Style.Border;
                    border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                    #endregion

                    #region TotalExpenses
                    cell = sheet.Cells[rowIndex, 5];
                    cell.Value = item.TotalExpenses;
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    fill = cell.Style.Fill;
                    fill.PatternType = ExcelFillStyle.Solid;
                    fill.BackgroundColor.SetColor(Color.White);
                    border = cell.Style.Border;
                    border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                    #endregion

                    rowIndex += 1;
                }
                #endregion

                return excelpackage.GetAsByteArray();
            }
        }
    }
}
