using OfficeOpenXml;
using OfficeOpenXml.Style;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Web;

namespace HossamFullAuth.ViewModels.Expenses
{
    public class SupplierExpensesExel
    {
        int rowIndex = 2;
        ExcelRange cell;
        ExcelFill fill;
        Border border;

        public byte[] GenerateExel(List<ViewSupplierExpensesReportViewModel> list, string header)
        {
            using (var excelpackage = new ExcelPackage())
            {
                excelpackage.Workbook.Properties.Author = "ABDUL AL AZIZ AL KHOORI";
                excelpackage.Workbook.Properties.Title = "ABDUL AL AZIZ AL KHOORI";
                var sheet = excelpackage.Workbook.Worksheets.Add("HossamFullAuth Excel");
                sheet.Column(2).Width = 20;
                sheet.Column(3).Width = 20;
                sheet.Column(4).Width = 20;
                //sheet.Column(5).Width = 20;
                sheet.Column(5).Width = 20;


                #region Report Header

                sheet.Cells[rowIndex, 3, rowIndex, 5].Merge = true;
                cell = sheet.Cells[rowIndex, 3];
                cell.Value = header;
                cell.Style.Font.Bold = true;
                cell.Style.Font.Size = 20;
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                rowIndex += 2;
                #endregion

                #region Tablr Header

                #region Date
                cell = sheet.Cells[rowIndex, 2];
                cell.Value = "Date";
                cell.Style.Font.Bold = true;
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                fill = cell.Style.Fill;
                fill.PatternType = ExcelFillStyle.Solid;
                fill.BackgroundColor.SetColor(Color.LightGray);
                border = cell.Style.Border;
                border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                #endregion

                #region Project
                cell = sheet.Cells[rowIndex, 3];
                cell.Value = "Project";
                cell.Style.Font.Bold = true;
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                fill = cell.Style.Fill;
                fill.PatternType = ExcelFillStyle.Solid;
                fill.BackgroundColor.SetColor(Color.LightGray);
                border = cell.Style.Border;
                border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                #endregion

                #region Unit
                cell = sheet.Cells[rowIndex, 4];
                cell.Value = "Unit";
                cell.Style.Font.Bold = true;
                cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                fill = cell.Style.Fill;
                fill.PatternType = ExcelFillStyle.Solid;
                fill.BackgroundColor.SetColor(Color.LightGray);
                border = cell.Style.Border;
                border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                #endregion

                #region Service
                //cell = sheet.Cells[rowIndex, 5];
                //cell.Value = "Service";
                //cell.Style.Font.Bold = true;
                //cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                //cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                //fill = cell.Style.Fill;
                //fill.PatternType = ExcelFillStyle.Solid;
                //fill.BackgroundColor.SetColor(Color.LightGray);
                //border = cell.Style.Border;
                //border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                #endregion

                #region ammonut
                cell = sheet.Cells[rowIndex, 5];
                cell.Value = "ammount";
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
                    #region Date
                    cell = sheet.Cells[rowIndex, 2];
                    cell.Value = item.Date;
                    cell.Style.Numberformat.Format = "yyyy-mm-dd";
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    fill = cell.Style.Fill;
                    fill.PatternType = ExcelFillStyle.Solid;
                    fill.BackgroundColor.SetColor(Color.White);
                    border = cell.Style.Border;
                    border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                    #endregion

                    #region Project
                    cell = sheet.Cells[rowIndex, 3];
                    cell.Value = item.Project;
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    fill = cell.Style.Fill;
                    fill.PatternType = ExcelFillStyle.Solid;
                    fill.BackgroundColor.SetColor(Color.White);
                    border = cell.Style.Border;
                    border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                    #endregion

                    #region Unit
                    cell = sheet.Cells[rowIndex, 4];
                    cell.Value = item.Unit;
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    fill = cell.Style.Fill;
                    fill.PatternType = ExcelFillStyle.Solid;
                    fill.BackgroundColor.SetColor(Color.White);
                    border = cell.Style.Border;
                    border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                    #endregion

                    #region Service
                    //cell = sheet.Cells[rowIndex, 5];
                    //cell.Value = item.Service;
                    //cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                    //cell.Style.VerticalAlignment = ExcelVerticalAlignment.Center;
                    //fill = cell.Style.Fill;
                    //fill.PatternType = ExcelFillStyle.Solid;
                    //fill.BackgroundColor.SetColor(Color.White);
                    //border = cell.Style.Border;
                    //border.Bottom.Style = border.Top.Style = border.Right.Style = border.Left.Style = ExcelBorderStyle.Thin;
                    #endregion

                    #region ammount
                    cell = sheet.Cells[rowIndex, 5];
                    cell.Value = item.Amount;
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