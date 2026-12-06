using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CyberManagementSystem.Services;

/// <summary>FR-27: exports any ReportTable to Excel (ClosedXML) or PDF (QuestPDF).</summary>
public class ExportService
{
    static ExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;   // free license for students / small projects
    }

    public byte[] ToExcel(ReportTable report)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(report.Title.Length > 30 ? report.Title[..30] : report.Title);
        ws.Cell(1, 1).Value = report.Title; ws.Cell(1, 1).Style.Font.Bold = true; ws.Cell(1, 1).Style.Font.FontSize = 16;
        ws.Cell(2, 1).Value = report.Subtitle;

        var row = 4;
        foreach (var (label, value) in report.Summary)
        {
            ws.Cell(row, 1).Value = label; ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 2).Value = value;
            row++;
        }
        row++;
        for (var c = 0; c < report.Columns.Length; c++)
        {
            var cell = ws.Cell(row, c + 1);
            cell.Value = report.Columns[c]; cell.Style.Font.Bold = true; cell.Style.Fill.BackgroundColor = XLColor.LightGray;
        }
        foreach (var r in report.Rows)
        {
            row++;
            for (var c = 0; c < r.Length; c++) ws.Cell(row, c + 1).Value = r[c];
        }
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ToPdf(ReportTable report)
    {
        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(30);
                page.DefaultTextStyle(x => x.FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().Text("Cyber Management System").FontSize(10).FontColor(Colors.Grey.Darken1);
                    col.Item().Text(report.Title).FontSize(20).Bold();
                    col.Item().Text(report.Subtitle).FontColor(Colors.Grey.Darken2);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    foreach (var (label, value) in report.Summary)
                        col.Item().Text(t => { t.Span(label + ": ").Bold(); t.Span(value); });

                    if (report.Columns.Length == 0) return;
                    col.Item().PaddingTop(10).Table(table =>
                    {
                        table.ColumnsDefinition(c => { foreach (var _ in report.Columns) c.RelativeColumn(); });
                        table.Header(h =>
                        {
                            foreach (var name in report.Columns)
                                h.Cell().Background(Colors.Grey.Lighten2).Padding(3).Text(name).Bold();
                        });
                        foreach (var r in report.Rows)
                            foreach (var v in r)
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(3).Text(v);
                    });
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("Page "); t.CurrentPageNumber(); t.Span(" / "); t.TotalPages();
                });
            });
        }).GeneratePdf();
    }
}
