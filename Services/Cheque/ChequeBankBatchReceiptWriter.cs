using System.Globalization;
using System.Text;
using HossamFullAuth.ViewModels.Cheque;

namespace HossamFullAuth.Services.Cheques;

internal static class ChequeBankBatchReceiptWriter
{
    internal static byte[] CreatePdf(ChequeBankBatchDetailsViewModel batch)
    {
        const int rowsPerPage = 24;
        var pageCount = Math.Max(1, (int)Math.Ceiling(batch.Cheques.Count / (decimal)rowsPerPage));
        var pages = new List<string>();
        for (var page = 0; page < pageCount; page++)
            pages.Add(BuildPage(batch, page, pageCount, rowsPerPage));

        var objects = new List<byte[]>
        {
            Bytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Bytes($"<< /Type /Pages /Kids [{string.Join(' ', Enumerable.Range(0, pages.Count).Select(i => $"{4 + i * 2} 0 R"))}] /Count {pages.Count} >>"),
            Bytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>")
        };
        for (var index = 0; index < pages.Count; index++)
        {
            objects.Add(Bytes($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 792 612] /Resources << /Font << /F1 3 0 R >> >> /Contents {5 + index * 2} 0 R >>"));
            var content = Bytes(pages[index]);
            using var stream = new MemoryStream();
            Write(stream, $"<< /Length {content.Length} >>\nstream\n");
            stream.Write(content);
            Write(stream, "\nendstream");
            objects.Add(stream.ToArray());
        }

        using var output = new MemoryStream();
        Write(output, "%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");
        var offsets = new List<long> { 0 };
        for (var index = 0; index < objects.Count; index++)
        {
            offsets.Add(output.Position);
            Write(output, $"{index + 1} 0 obj\n");
            output.Write(objects[index]);
            Write(output, "\nendobj\n");
        }
        var xref = output.Position;
        Write(output, $"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1)) Write(output, $"{offset:0000000000} 00000 n \n");
        Write(output, $"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return output.ToArray();
    }

    private static string BuildPage(ChequeBankBatchDetailsViewModel batch, int page, int pageCount, int rowsPerPage)
    {
        var builder = new StringBuilder();
        Text(builder, 30, 580, 17, "EstatePro - Cheque Bank Submission Receipt");
        Text(builder, 675, 580, 8, $"Page {page + 1} of {pageCount}");
        Text(builder, 30, 555, 10, $"Batch: {batch.BatchNumber}");
        Text(builder, 300, 555, 10, $"Submission date: {batch.SubmissionDate:dd MMM yyyy}");
        Text(builder, 30, 537, 9, $"Bank / account: {batch.BankAccountName}");
        Text(builder, 430, 537, 9, $"Submitted by: {batch.SubmittedBy}");
        Text(builder, 30, 519, 9, $"Bank receipt: {(string.IsNullOrWhiteSpace(batch.BankReceiptReference) ? "Pending" : batch.BankReceiptReference)}");
        Text(builder, 430, 519, 9, $"Receipt date: {(batch.BankReceiptDate?.ToString("dd MMM yyyy") ?? "Pending")}");

        builder.Append("0.043 0.145 0.271 rg 30 482 732 22 re f\n");
        var columns = new[] { (35d, "#"), (55d, "Cheque"), (135d, "Payer"), (280d, "Issuing Bank"), (420d, "Due Date"), (510d, "Amount (AED)"), (625d, "Status") };
        foreach (var column in columns) Text(builder, column.Item1, 490, 7, column.Item2, true);

        var y = 463d;
        var pageCheques = batch.Cheques.Skip(page * rowsPerPage).Take(rowsPerPage).ToList();
        for (var row = 0; row < pageCheques.Count; row++)
        {
            var cheque = pageCheques[row];
            builder.Append(CultureInfo.InvariantCulture, $"0.86 0.89 0.93 RG 30 {y - 5:0.##} m 762 {y - 5:0.##} l S\n");
            Text(builder, 35, y, 7, (page * rowsPerPage + row + 1).ToString(CultureInfo.InvariantCulture));
            Text(builder, 55, y, 7, cheque.ChequeNo);
            Text(builder, 135, y, 7, Short(cheque.PayerName, 23));
            Text(builder, 280, y, 7, Short(cheque.IssuingBank, 22));
            Text(builder, 420, y, 7, cheque.DueDate?.ToString("dd MMM yyyy") ?? "-");
            Text(builder, 510, y, 7, cheque.Amount.ToString("N2", CultureInfo.InvariantCulture));
            Text(builder, 625, y, 7, cheque.Status.ToString());
            y -= 17;
        }

        if (page == pageCount - 1)
        {
            builder.Append(CultureInfo.InvariantCulture, $"0.91 0.95 1 rg 30 {Math.Max(62, y - 12):0.##} 732 28 re f\n");
            Text(builder, 35, Math.Max(73, y), 9, $"Cheques: {batch.ChequeCount}");
            Text(builder, 190, Math.Max(73, y), 9, $"Total: AED {batch.TotalAmount:N2}");
            Text(builder, 410, Math.Max(73, y), 9, $"Batch status: {batch.Status}");
            Text(builder, 30, 43, 7, $"Notes: {Short(batch.Notes, 135)}");
            Text(builder, 30, 20, 7, "Company Signature: ____________________");
            Text(builder, 280, 20, 7, "Bank Receiver: ____________________");
            Text(builder, 525, 20, 7, "Bank Stamp / Signature: ____________________");
        }
        return builder.ToString();
    }

    private static void Text(StringBuilder builder, double x, double y, double size, string value, bool white = false)
    {
        builder.Append(white ? "1 1 1 rg\n" : "0.12 0.17 0.24 rg\n");
        builder.Append(CultureInfo.InvariantCulture, $"BT /F1 {size:0.##} Tf {x:0.##} {y:0.##} Td ({Escape(value)}) Tj ET\n");
    }

    private static string Escape(string value) => Encoding.Latin1.GetString(Encoding.Latin1.GetBytes(value))
        .Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)")
        .Replace("\r", " ").Replace("\n", " ");
    private static string Short(string value, int max) => string.IsNullOrWhiteSpace(value)
        ? "-" : value.Length <= max ? value : value[..(max - 3)] + "...";
    private static byte[] Bytes(string value) => Encoding.Latin1.GetBytes(value);
    private static void Write(Stream stream, string value) => stream.Write(Bytes(value));
}
