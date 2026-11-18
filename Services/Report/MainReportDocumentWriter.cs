using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using HossamFullAuth.ViewModels.Report;

namespace HossamFullAuth.Services.Report;

internal static class MainReportDocumentWriter
{
    private static readonly string[] Headers =
    [
        "Unit",
        "Contract Start",
        "Contract End",
        "Contract Value",
        "Collected Amount",
        "Outstanding Amount",
        "Awaiting Cheque Clearance",
        "Returned Amount",
        "Requires Review",
        "Collected - Date Unknown",
        "Paid Unit Expenses",
        "Net Income",
        "Vacant Days",
        "Current Status",
        "Previous Year Collected",
        "Current Year Collected",
        "Deferred to Next Year",
        "Unclassified Collected",
        "Total Applicable Obligations"
    ];

    internal static byte[] CreateExcel(MainReportViewModel report)
        => CreateWorkbook(BuildWorksheet(report), "Main Report");

    private static byte[] CreateWorkbook(string worksheet, string title)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZipEntry(archive, "[Content_Types].xml", ContentTypesXml);
            WriteZipEntry(archive, "_rels/.rels", PackageRelationshipsXml);
            WriteZipEntry(archive, "xl/workbook.xml", WorkbookXml.Replace("Main Report", Xml(title)));
            WriteZipEntry(archive, "xl/_rels/workbook.xml.rels", WorkbookRelationshipsXml);
            WriteZipEntry(archive, "xl/styles.xml", StylesXml);
            WriteZipEntry(archive, "xl/worksheets/sheet1.xml", worksheet);
        }

        return output.ToArray();
    }

    internal static byte[] CreateListExcel(string title, IReadOnlyList<string> headers, IEnumerable<object?[]> rows)
    {
        var builder = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
        builder.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
        builder.Append($"<cols><col min=\"1\" max=\"{headers.Count}\" width=\"24\" customWidth=\"1\"/></cols><sheetData>");
        AppendRow(builder, 1, headers.Select((header, column) => TextCell(CellReference(column + 1, 1), header, 3)));
        var rowNumber = 2;
        foreach (var row in rows)
        {
            AppendRow(builder, rowNumber, row.Select((value, column) => value switch
            {
                decimal amount => NumberCell(CellReference(column + 1, rowNumber), amount, 4),
                int number => IntegerCell(CellReference(column + 1, rowNumber), number, 5),
                DateTime date => TextCell(CellReference(column + 1, rowNumber), date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), 5),
                _ => TextCell(CellReference(column + 1, rowNumber), value?.ToString() ?? "", 5)
            }));
            rowNumber++;
        }
        builder.Append($"</sheetData><autoFilter ref=\"A1:{CellReference(headers.Count, rowNumber - 1)}\"/></worksheet>");
        return CreateWorkbook(builder.ToString(), title);
    }

    internal static byte[] CreatePdf(MainReportViewModel report)
    {
        var pages = BuildPdfPages(report);
        var objects = new List<byte[]>();
        objects.Add(PdfBytes("<< /Type /Catalog /Pages 2 0 R >>"));

        var pageReferences = string.Join(' ', Enumerable.Range(0, pages.Count)
            .Select(index => $"{4 + index * 2} 0 R"));
        objects.Add(PdfBytes($"<< /Type /Pages /Kids [{pageReferences}] /Count {pages.Count} >>"));
        objects.Add(PdfBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));

        for (var index = 0; index < pages.Count; index++)
        {
            var contentObjectId = 5 + index * 2;
            objects.Add(PdfBytes(
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentObjectId} 0 R >>"));
            var content = PdfBytes(pages[index]);
            using var streamObject = new MemoryStream();
            WriteAscii(streamObject, $"<< /Length {content.Length} >>\nstream\n");
            streamObject.Write(content);
            WriteAscii(streamObject, "\nendstream");
            objects.Add(streamObject.ToArray());
        }

        using var output = new MemoryStream();
        WriteAscii(output, "%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");
        var offsets = new List<long> { 0 };
        for (var index = 0; index < objects.Count; index++)
        {
            offsets.Add(output.Position);
            WriteAscii(output, $"{index + 1} 0 obj\n");
            output.Write(objects[index]);
            WriteAscii(output, "\nendobj\n");
        }

        var xrefOffset = output.Position;
        WriteAscii(output, $"xref\n0 {objects.Count + 1}\n");
        WriteAscii(output, "0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1))
        {
            WriteAscii(output, $"{offset:0000000000} 00000 n \n");
        }

        WriteAscii(output,
            $"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF");
        return output.ToArray();
    }

    private static string BuildWorksheet(MainReportViewModel report)
    {
        var builder = new StringBuilder();
        builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
            .Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">")
            .Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"5\" topLeftCell=\"A6\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>")
            .Append("<cols>")
            .Append("<col min=\"1\" max=\"1\" width=\"16\" customWidth=\"1\"/>")
            .Append("<col min=\"2\" max=\"3\" width=\"15\" customWidth=\"1\"/>")
            .Append("<col min=\"4\" max=\"13\" width=\"22\" customWidth=\"1\"/>")
            .Append("<col min=\"14\" max=\"14\" width=\"16\" customWidth=\"1\"/>")
            .Append("<col min=\"15\" max=\"19\" width=\"22\" customWidth=\"1\"/>")
            .Append("</cols><sheetData>");

        var row = 1;
        AppendRow(builder, row++, [TextCell("A1", "Main Property Financial Report", 1)]);
        AppendRow(builder, row++, [TextCell("A2", $"Property: {report.PropertyName}", 2)]);
        AppendRow(builder, row++, [TextCell("A3", $"Report period: {report.Filters.FromDate:dd MMM yyyy} - {report.Filters.ToDate:dd MMM yyyy}", 2)]);
        row++;

        AppendRow(builder, row, Headers.Select((header, index) =>
            TextCell(CellReference(index + 1, row), header, 3)));
        row++;

        foreach (var item in report.Rows)
        {
            var cells = new List<string>
            {
                TextCell(CellReference(1, row), item.UnitNumber, 5),
                TextCell(CellReference(2, row), FormatDate(item.ContractStartDate), 5),
                TextCell(CellReference(3, row), FormatDate(item.ContractEndDate), 5),
                NumberCell(CellReference(4, row), item.ContractValue, 4),
                NumberCell(CellReference(5, row), item.CollectedAmount, 4),
                NumberCell(CellReference(6, row), item.PendingAmount, 4),
                NumberCell(CellReference(7, row), item.AwaitingChequeClearanceAmount, 4),
                NumberCell(CellReference(8, row), item.ReturnedAmount, 4),
                NumberCell(CellReference(9, row), item.RequiresReviewAmount, 4),
                NumberCell(CellReference(10, row), item.CollectedDateUnknownAmount, 4),
                NumberCell(CellReference(11, row), item.UnitExpenses, 4),
                NumberCell(CellReference(12, row), item.NetIncome, 4),
                IntegerCell(CellReference(13, row), item.VacantDays, 5),
                TextCell(CellReference(14, row), item.CurrentStatus, 5),
                NullableMoneyCell(CellReference(15, row), item.PreviousYearCollected),
                NullableMoneyCell(CellReference(16, row), item.CurrentYearCollected),
                NullableMoneyCell(CellReference(17, row), item.DeferredToNextYear),
                NumberCell(CellReference(18, row), item.UnclassifiedCollected, 4),
                NumberCell(CellReference(19, row), item.TotalApplicableObligations, 4)
            };
            AppendRow(builder, row++, cells);
        }

        var lastDataRow = Math.Max(5, row - 1);

        AppendRow(builder, row,
        [
            TextCell(CellReference(1, row), "TOTAL", 6),
            TextCell(CellReference(2, row), string.Empty, 6),
            TextCell(CellReference(3, row), string.Empty, 6),
            NumberCell(CellReference(4, row), report.Totals.ContractValue, 7),
            NumberCell(CellReference(5, row), report.Totals.CollectedAmount, 7),
            NumberCell(CellReference(6, row), report.Totals.PendingAmount, 7),
            NumberCell(CellReference(7, row), report.Totals.AwaitingChequeClearanceAmount, 7),
            NumberCell(CellReference(8, row), report.Totals.ReturnedAmount, 7),
            NumberCell(CellReference(9, row), report.Totals.RequiresReviewAmount, 7),
            NumberCell(CellReference(10, row), report.Totals.CollectedDateUnknownAmount, 7),
            NumberCell(CellReference(11, row), report.Totals.UnitExpenses, 7),
            NumberCell(CellReference(12, row), report.Totals.NetIncome, 7),
            IntegerCell(CellReference(13, row), report.Totals.VacantDays, 6),
            TextCell(CellReference(14, row), string.Empty, 6),
            NullableMoneyCell(CellReference(15, row), report.Totals.PreviousYearCollected, 7),
            NullableMoneyCell(CellReference(16, row), report.Totals.CurrentYearCollected, 7),
            NullableMoneyCell(CellReference(17, row), report.Totals.DeferredToNextYear, 7),
            NumberCell(CellReference(18, row), report.Totals.UnclassifiedCollected, 7),
            NumberCell(CellReference(19, row), report.Totals.TotalApplicableObligations, 7)
        ]);

        row += 2;
        AppendRow(builder, row,
        [
            TextCell(CellReference(1, row), report.PaymentClassificationMessage, 8)
        ]);

        builder.Append("</sheetData>")
            .Append($"<autoFilter ref=\"A5:S{lastDataRow}\"/>")
            .Append("<mergeCells count=\"4\">")
            .Append("<mergeCell ref=\"A1:S1\"/><mergeCell ref=\"A2:S2\"/><mergeCell ref=\"A3:S3\"/>")
            .Append($"<mergeCell ref=\"A{row}:S{row}\"/>")
            .Append("</mergeCells>")
            .Append("<pageSetup orientation=\"landscape\" fitToWidth=\"1\" fitToHeight=\"0\" paperSize=\"9\"/>")
            .Append("</worksheet>");
        return builder.ToString();
    }

    private static List<string> BuildPdfPages(MainReportViewModel report)
    {
        const int rowsPerPage = 20;
        var pageCount = Math.Max(1, (int)Math.Ceiling(report.Rows.Count / (decimal)rowsPerPage));
        var pages = new List<string>(pageCount);
        for (var pageIndex = 0; pageIndex < pageCount; pageIndex++)
        {
            var rows = report.Rows.Skip(pageIndex * rowsPerPage).Take(rowsPerPage).ToList();
            var builder = new StringBuilder();
            PdfText(builder, 28, 568, 16, "Main Property Financial Report", bold: false);
            PdfText(builder, 28, 550, 9, $"Property: {report.PropertyName}");
            PdfText(builder, 28, 537, 8,
                $"Report period: {report.Filters.FromDate:dd MMM yyyy} - {report.Filters.ToDate:dd MMM yyyy}");
            PdfText(builder, 755, 568, 8, $"Page {pageIndex + 1} of {pageCount}");

            if (pageIndex == 0 && !report.PaymentClassificationAvailable)
            {
                PdfText(builder, 28, 520, 7,
                    Truncate(report.PaymentClassificationMessage, 180));
            }

            var top = pageIndex == 0 && !report.PaymentClassificationAvailable ? 503d : 520d;
            DrawPdfTableHeader(builder, top);
            var y = top - 18;
            foreach (var row in rows)
            {
                DrawPdfRow(builder, y, row);
                y -= 18;
            }

            if (pageIndex == pageCount - 1)
            {
                DrawPdfTotalRow(builder, y, report.Totals);
                y -= 24;
                PdfText(builder, 28, Math.Max(24, y), 6.5,
                    Truncate(report.PaymentClassificationMessage, 185));
            }

            pages.Add(builder.ToString());
        }

        AppendPaymentClassificationPages(report, pages);

        return pages;
    }

    private static void AppendPaymentClassificationPages(
        MainReportViewModel report,
        ICollection<string> pages)
    {
        if (report.Rows.Count == 0)
        {
            return;
        }

        const int rowsPerPage = 28;
        var pageCount = (int)Math.Ceiling(report.Rows.Count / (decimal)rowsPerPage);
        for (var pageIndex = 0; pageIndex < pageCount; pageIndex++)
        {
            var builder = new StringBuilder();
            PdfText(builder, 28, 568, 16, "Payment Period Classification");
            PdfText(builder, 28, 550, 8,
                "Classification uses immutable obligation periods only; collection dates are never used as a substitute.");
            PdfText(builder, 755, 568, 8, $"Appendix {pageIndex + 1} of {pageCount}");

            builder.Append("0.043 0.145 0.271 rg 28 515 764 20 re f\n");
            var headings = new[] { "Unit", "Previous", "Current", "Deferred", "Unclassified", "Collected Total" };
            var positions = new[] { 34d, 150d, 270d, 390d, 510d, 650d };
            for (var index = 0; index < headings.Length; index++)
            {
                PdfText(builder, positions[index], 522, 7, headings[index], white: true);
            }

            var y = 498d;
            foreach (var row in report.Rows.Skip(pageIndex * rowsPerPage).Take(rowsPerPage))
            {
                builder.Append(CultureInfo.InvariantCulture,
                    $"0.86 0.89 0.93 RG 28 {y - 5:0.##} m 792 {y - 5:0.##} l S\n");
                var values = new[]
                {
                    row.UnitNumber,
                    FormatMoney(row.PreviousYearCollected),
                    FormatMoney(row.CurrentYearCollected),
                    FormatMoney(row.DeferredToNextYear),
                    FormatMoney(row.UnclassifiedCollected),
                    FormatMoney(row.CollectedAmount)
                };
                for (var index = 0; index < values.Length; index++)
                {
                    PdfText(builder, positions[index], y, 7, Truncate(values[index], 18));
                }
                y -= 16;
            }

            if (pageIndex == pageCount - 1)
            {
                builder.Append(CultureInfo.InvariantCulture,
                    $"0.91 0.95 1 rg 28 {y - 6:0.##} 764 20 re f\n");
                var totals = new[]
                {
                    "TOTAL",
                    FormatMoney(report.Totals.PreviousYearCollected),
                    FormatMoney(report.Totals.CurrentYearCollected),
                    FormatMoney(report.Totals.DeferredToNextYear),
                    FormatMoney(report.Totals.UnclassifiedCollected),
                    FormatMoney(report.Totals.CollectedAmount)
                };
                for (var index = 0; index < totals.Length; index++)
                {
                    PdfText(builder, positions[index], y, 7, Truncate(totals[index], 18), bold: true);
                }
            }

            pages.Add(builder.ToString());
        }
    }

    private static readonly double[] PdfColumnWidths = [60, 65, 65, 82, 82, 78, 75, 82, 58, 55, 62];

    private static void DrawPdfTableHeader(StringBuilder builder, double top)
    {
        builder.Append(CultureInfo.InvariantCulture,
            $"0.043 0.145 0.271 rg 28 {top - 18:0.##} 764 18 re f\n");
        var x = 28d;
        var labels = new[] { "Unit", "Contract", "Contract", "Contract", "Collected", "Pending", "Paid Unit", "Net", "Vacant", "Current", "Unclass." };
        var subLabels = new[] { "", "Start", "End", "Value", "Amount", "Amount", "Expenses", "Income", "Days", "Status", "Collected" };
        for (var index = 0; index < labels.Length; index++)
        {
            PdfText(builder, x + 3, top - 8, 6.2, labels[index], white: true);
            if (subLabels[index].Length > 0)
            {
                PdfText(builder, x + 3, top - 15, 6.2, subLabels[index], white: true);
            }
            x += PdfColumnWidths[index];
        }
    }

    private static void DrawPdfRow(StringBuilder builder, double y, MainReportRowViewModel row)
    {
        builder.Append(CultureInfo.InvariantCulture, $"0.86 0.89 0.93 RG 28 {y - 4:0.##} m 792 {y - 4:0.##} l S\n");
        var values = new[]
        {
            row.UnitNumber,
            FormatDate(row.ContractStartDate),
            FormatDate(row.ContractEndDate),
            FormatMoney(row.ContractValue),
            FormatMoney(row.CollectedAmount),
            FormatMoney(row.PendingAmount),
            FormatMoney(row.UnitExpenses),
            FormatMoney(row.NetIncome),
            row.VacantDays.ToString(CultureInfo.InvariantCulture),
            row.CurrentStatus,
            FormatMoney(row.UnclassifiedCollected)
        };
        DrawPdfValues(builder, y, values, bold: false);
    }

    private static void DrawPdfTotalRow(StringBuilder builder, double y, MainReportTotalsViewModel totals)
    {
        builder.Append(CultureInfo.InvariantCulture,
            $"0.91 0.95 1 rg 28 {y - 5:0.##} 764 18 re f\n");
        var values = new[]
        {
            "TOTAL",
            string.Empty,
            string.Empty,
            FormatMoney(totals.ContractValue),
            FormatMoney(totals.CollectedAmount),
            FormatMoney(totals.PendingAmount),
            FormatMoney(totals.UnitExpenses),
            FormatMoney(totals.NetIncome),
            totals.VacantDays.ToString(CultureInfo.InvariantCulture),
            string.Empty,
            FormatMoney(totals.UnclassifiedCollected)
        };
        DrawPdfValues(builder, y, values, bold: true);
    }

    private static void DrawPdfValues(StringBuilder builder, double y, IReadOnlyList<string> values, bool bold)
    {
        var x = 28d;
        for (var index = 0; index < values.Count; index++)
        {
            var maximumCharacters = Math.Max(5, (int)(PdfColumnWidths[index] / 4.3));
            PdfText(builder, x + 3, y + 2, 6.5, Truncate(values[index], maximumCharacters), bold: bold);
            x += PdfColumnWidths[index];
        }
    }

    private static void PdfText(
        StringBuilder builder,
        double x,
        double y,
        double size,
        string value,
        bool bold = false,
        bool white = false)
    {
        var escaped = EscapePdfText(value);
        builder.Append(white ? "1 1 1 rg\n" : "0.12 0.17 0.24 rg\n");
        builder.Append(CultureInfo.InvariantCulture,
            $"BT /F1 {size:0.##} Tf {(bold ? "0.25" : "0")} Tc {x:0.##} {y:0.##} Td ({escaped}) Tj ET\n");
    }

    private static string EscapePdfText(string value)
    {
        var latin = Encoding.Latin1.GetString(Encoding.Latin1.GetBytes(value));
        return latin.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)")
            .Replace("\r", " ").Replace("\n", " ");
    }

    private static string Truncate(string value, int maximumCharacters) =>
        value.Length <= maximumCharacters ? value : value[..Math.Max(1, maximumCharacters - 1)] + "…";

    private static string FormatDate(DateTime? date) => date?.ToString("dd MMM yyyy") ?? "—";

    private static string FormatMoney(decimal value) => value.ToString("N2", CultureInfo.InvariantCulture);

    private static string FormatMoney(decimal? value) =>
        value.HasValue ? FormatMoney(value.Value) : "Unavailable";

    private static void AppendRow(StringBuilder builder, int rowNumber, IEnumerable<string> cells)
    {
        builder.Append("<row r=\"").Append(rowNumber).Append("\">");
        foreach (var cell in cells)
        {
            builder.Append(cell);
        }
        builder.Append("</row>");
    }

    private static string TextCell(string reference, string value, int style = 0) =>
        $"<c r=\"{reference}\" t=\"inlineStr\" s=\"{style}\"><is><t xml:space=\"preserve\">{Xml(value)}</t></is></c>";

    private static string NumberCell(string reference, decimal value, int style) =>
        $"<c r=\"{reference}\" s=\"{style}\"><v>{value.ToString(CultureInfo.InvariantCulture)}</v></c>";

    private static string IntegerCell(string reference, int value, int style) =>
        $"<c r=\"{reference}\" s=\"{style}\"><v>{value.ToString(CultureInfo.InvariantCulture)}</v></c>";

    private static string NullableMoneyCell(string reference, decimal? value, int style = 4) =>
        value.HasValue ? NumberCell(reference, value.Value, style) : TextCell(reference, "Unavailable", style == 7 ? 6 : 5);

    private static string CellReference(int column, int row)
    {
        var name = string.Empty;
        while (column > 0)
        {
            column--;
            name = (char)('A' + column % 26) + name;
            column /= 26;
        }
        return name + row;
    }

    private static string Xml(string value) => SecurityElement.Escape(value) ?? string.Empty;

    private static void WriteZipEntry(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.Fastest);
        using var stream = entry.Open();
        var bytes = new UTF8Encoding(false).GetBytes(content);
        stream.Write(bytes);
    }

    private static byte[] PdfBytes(string value) => Encoding.Latin1.GetBytes(value);

    private static void WriteAscii(Stream stream, string value)
    {
        var bytes = Encoding.Latin1.GetBytes(value);
        stream.Write(bytes);
    }

    private const string ContentTypesXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
          <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
          <Default Extension="xml" ContentType="application/xml"/>
          <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
          <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
          <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
        </Types>
        """;

    private const string PackageRelationshipsXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
        </Relationships>
        """;

    private const string WorkbookXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
          <sheets><sheet name="Main Report" sheetId="1" r:id="rId1"/></sheets>
        </workbook>
        """;

    private const string WorkbookRelationshipsXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
          <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
        </Relationships>
        """;

    private const string StylesXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
          <numFmts count="1"><numFmt numFmtId="164" formatCode="#,##0.00"/></numFmts>
          <fonts count="4">
            <font><sz val="10"/><name val="Calibri"/></font>
            <font><b/><sz val="18"/><color rgb="FF0B2545"/><name val="Calibri"/></font>
            <font><b/><sz val="10"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font>
            <font><b/><sz val="10"/><color rgb="FF0B2545"/><name val="Calibri"/></font>
          </fonts>
          <fills count="4">
            <fill><patternFill patternType="none"/></fill>
            <fill><patternFill patternType="gray125"/></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FF0B2545"/><bgColor indexed="64"/></patternFill></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FFE8F1FA"/><bgColor indexed="64"/></patternFill></fill>
          </fills>
          <borders count="2">
            <border><left/><right/><top/><bottom/><diagonal/></border>
            <border><left style="thin"><color rgb="FFD7DEE8"/></left><right style="thin"><color rgb="FFD7DEE8"/></right><top style="thin"><color rgb="FFD7DEE8"/></top><bottom style="thin"><color rgb="FFD7DEE8"/></bottom><diagonal/></border>
          </borders>
          <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
          <cellXfs count="9">
            <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
            <xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0"><alignment horizontal="center"/></xf>
            <xf numFmtId="0" fontId="3" fillId="0" borderId="0" xfId="0"/>
            <xf numFmtId="0" fontId="2" fillId="2" borderId="1" xfId="0"><alignment horizontal="center" vertical="center" wrapText="1"/></xf>
            <xf numFmtId="164" fontId="0" fillId="0" borderId="1" xfId="0"><alignment horizontal="right"/></xf>
            <xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0"><alignment vertical="center"/></xf>
            <xf numFmtId="0" fontId="3" fillId="3" borderId="1" xfId="0"/>
            <xf numFmtId="164" fontId="3" fillId="3" borderId="1" xfId="0"><alignment horizontal="right"/></xf>
            <xf numFmtId="0" fontId="0" fillId="3" borderId="0" xfId="0"><alignment wrapText="1"/></xf>
          </cellXfs>
          <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
        </styleSheet>
        """;
}
