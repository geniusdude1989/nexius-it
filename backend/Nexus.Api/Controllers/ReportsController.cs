using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Infrastructure.Persistence;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Nexus.Api.Controllers;

[ApiController]
[Route("api/v1/reports")]
[Authorize]
public class ReportsController : ControllerBase
{
    private readonly NexusDbContext _db;

    static ReportsController()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public ReportsController(NexusDbContext db)
    {
        _db = db;
    }

    [HttpGet("assets/excel")]
    public async Task<IActionResult> ExportAssetsExcel(CancellationToken ct)
    {
        var devices = await _db.Devices
            .AsNoTracking()
            .Include(d => d.Hardware)
            .Include(d => d.OperatingSystem)
            .OrderBy(d => d.Hostname)
            .ToListAsync(ct);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("IT Assets");
        ws.Cell(1, 1).Value = "Device UUID";
        ws.Cell(1, 2).Value = "Hostname";
        ws.Cell(1, 3).Value = "Category";
        ws.Cell(1, 4).Value = "Status";
        ws.Cell(1, 5).Value = "IP Address";
        ws.Cell(1, 6).Value = "MAC Address";
        ws.Cell(1, 7).Value = "CPU";
        ws.Cell(1, 8).Value = "RAM (GB)";
        ws.Cell(1, 9).Value = "Operating System";
        ws.Row(1).Style.Font.Bold = true;

        for (var i = 0; i < devices.Count; i++)
        {
            var d = devices[i];
            var r = i + 2;
            ws.Cell(r, 1).Value = d.Id.ToString();
            ws.Cell(r, 2).Value = d.Hostname;
            ws.Cell(r, 3).Value = d.Category.ToString();
            ws.Cell(r, 4).Value = d.Status.ToString();
            ws.Cell(r, 5).Value = d.PrimaryIpAddress ?? "";
            ws.Cell(r, 6).Value = d.PrimaryMacAddress ?? "";
            ws.Cell(r, 7).Value = d.Hardware?.CpuModel ?? "";
            ws.Cell(r, 8).Value = d.Hardware is not null ? Math.Round(d.Hardware.TotalRamBytes / 1073741824.0, 1) : 0;
            ws.Cell(r, 9).Value = d.OperatingSystem?.Name ?? "";
        }

        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"nexus-assets-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("assets/pdf")]
    public async Task<IActionResult> ExportAssetsPdf(CancellationToken ct)
    {
        var devices = await _db.Devices
            .AsNoTracking()
            .Include(d => d.Hardware)
            .OrderBy(d => d.Hostname)
            .ToListAsync(ct);

        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.Header().Text($"NEXUS IT Asset Inventory Report — {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC").SemiBold().FontSize(14);
                page.Content().PaddingTop(12).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(1);
                        cols.RelativeColumn(1);
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(3);
                    });

                    table.Header(h =>
                    {
                        h.Cell().Text("Hostname").SemiBold();
                        h.Cell().Text("Category").SemiBold();
                        h.Cell().Text("Status").SemiBold();
                        h.Cell().Text("IP Address").SemiBold();
                        h.Cell().Text("CPU").SemiBold();
                    });

                    foreach (var d in devices)
                    {
                        table.Cell().Text(d.Hostname);
                        table.Cell().Text(d.Category.ToString());
                        table.Cell().Text(d.Status.ToString());
                        table.Cell().Text(d.PrimaryIpAddress ?? "—");
                        table.Cell().Text(d.Hardware?.CpuModel ?? "—");
                    }
                });
            });
        }).GeneratePdf();

        return File(bytes, "application/pdf", $"nexus-assets-{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    [HttpGet("bandwidth/excel")]
    public async Task<IActionResult> ExportBandwidthExcel(CancellationToken ct)
    {
        var usage = await _db.TrafficUsages
            .AsNoTracking()
            .OrderByDescending(u => u.UsageDate)
            .Take(1000)
            .ToListAsync(ct);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Bandwidth Usage");
        ws.Cell(1, 1).Value = "Date";
        ws.Cell(1, 2).Value = "Source IP";
        ws.Cell(1, 3).Value = "Downloaded (MB)";
        ws.Cell(1, 4).Value = "Uploaded (MB)";
        ws.Row(1).Style.Font.Bold = true;

        for (var i = 0; i < usage.Count; i++)
        {
            var u = usage[i];
            var r = i + 2;
            ws.Cell(r, 1).Value = u.UsageDate.ToString("yyyy-MM-dd");
            ws.Cell(r, 2).Value = u.SourceIp;
            ws.Cell(r, 3).Value = Math.Round(u.BytesDownloaded / 1048576.0, 2);
            ws.Cell(r, 4).Value = Math.Round(u.BytesUploaded / 1048576.0, 2);
        }

        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"nexus-bandwidth-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }
}
