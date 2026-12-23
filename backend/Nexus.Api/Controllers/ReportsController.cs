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
    public async Task<IActionResult> ExportAssetsExcel([FromQuery] Guid? branchId, CancellationToken ct)
    {
        var query = _db.Devices.AsNoTracking().Include(d => d.Hardware).Include(d => d.OperatingSystem).AsQueryable();
        if (branchId.HasValue) query = query.Where(d => d.BranchId == branchId.Value);
        var devices = await query.OrderBy(d => d.Hostname).ToListAsync(ct);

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
        return ExcelFile(wb, $"nexus-assets-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("assets/pdf")]
    public async Task<IActionResult> ExportAssetsPdf([FromQuery] Guid? branchId, CancellationToken ct)
    {
        var query = _db.Devices.AsNoTracking().Include(d => d.Hardware).AsQueryable();
        if (branchId.HasValue) query = query.Where(d => d.BranchId == branchId.Value);
        var devices = await query.OrderBy(d => d.Hostname).ToListAsync(ct);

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

    [HttpGet("storage/excel")]
    public async Task<IActionResult> ExportStorageExcel(CancellationToken ct)
    {
        var volumes = await _db.DeviceVolumes.AsNoTracking().Include(v => v.Device).OrderBy(v => v.FreePercent).ToListAsync(ct);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Storage Utilization");
        ws.Cell(1, 1).Value = "Hostname";
        ws.Cell(1, 2).Value = "Drive";
        ws.Cell(1, 3).Value = "File System";
        ws.Cell(1, 4).Value = "Total (GB)";
        ws.Cell(1, 5).Value = "Free (GB)";
        ws.Cell(1, 6).Value = "Free (%)";
        ws.Row(1).Style.Font.Bold = true;

        for (var i = 0; i < volumes.Count; i++)
        {
            var v = volumes[i];
            var r = i + 2;
            ws.Cell(r, 1).Value = v.Device.Hostname;
            ws.Cell(r, 2).Value = v.DriveLetter;
            ws.Cell(r, 3).Value = v.FileSystem ?? "";
            ws.Cell(r, 4).Value = Math.Round(v.TotalBytes / 1073741824.0, 1);
            ws.Cell(r, 5).Value = Math.Round(v.FreeBytes / 1073741824.0, 1);
            ws.Cell(r, 6).Value = v.FreePercent;
        }

        ws.Columns().AdjustToContents();
        return ExcelFile(wb, $"nexus-storage-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("bandwidth/excel")]
    public async Task<IActionResult> ExportBandwidthExcel(CancellationToken ct)
    {
        var usage = await _db.TrafficUsages.AsNoTracking().OrderByDescending(u => u.UsageDate).Take(1000).ToListAsync(ct);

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
        return ExcelFile(wb, $"nexus-bandwidth-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("incidents/pdf")]
    public async Task<IActionResult> ExportIncidentsPdf(CancellationToken ct)
    {
        var incidents = await _db.Incidents.AsNoTracking().Include(i => i.Device).OrderByDescending(i => i.CreatedAt).Take(200).ToListAsync(ct);

        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.Header().Text($"NEXUS Incident History Report — {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC").SemiBold().FontSize(14);
                page.Content().PaddingTop(12).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(3);
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(1);
                        cols.RelativeColumn(1);
                        cols.RelativeColumn(2);
                    });
                    table.Header(h =>
                    {
                        h.Cell().Text("Title").SemiBold();
                        h.Cell().Text("Device").SemiBold();
                        h.Cell().Text("Severity").SemiBold();
                        h.Cell().Text("Status").SemiBold();
                        h.Cell().Text("Created").SemiBold();
                    });
                    foreach (var i in incidents)
                    {
                        table.Cell().Text(i.Title);
                        table.Cell().Text(i.Device?.Hostname ?? "General");
                        table.Cell().Text(i.Severity.ToString());
                        table.Cell().Text(i.Status);
                        table.Cell().Text(i.CreatedAt.ToString("yyyy-MM-dd HH:mm"));
                    }
                });
            });
        }).GeneratePdf();

        return File(bytes, "application/pdf", $"nexus-incidents-{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    [HttpGet("remote-sessions/excel")]
    public async Task<IActionResult> ExportRemoteSessionsExcel(CancellationToken ct)
    {
        var sessions = await _db.RemoteSessions
            .AsNoTracking()
            .Include(s => s.Device)
            .Include(s => s.TechnicianUser)
            .OrderByDescending(s => s.StartedAt)
            .Take(500)
            .ToListAsync(ct);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Remote Sessions");
        ws.Cell(1, 1).Value = "Device";
        ws.Cell(1, 2).Value = "Technician";
        ws.Cell(1, 3).Value = "Status";
        ws.Cell(1, 4).Value = "Reason";
        ws.Cell(1, 5).Value = "Started";
        ws.Cell(1, 6).Value = "Ended";
        ws.Row(1).Style.Font.Bold = true;

        for (var i = 0; i < sessions.Count; i++)
        {
            var s = sessions[i];
            var r = i + 2;
            ws.Cell(r, 1).Value = s.Device.Hostname;
            ws.Cell(r, 2).Value = s.TechnicianUser.Username;
            ws.Cell(r, 3).Value = s.Status;
            ws.Cell(r, 4).Value = s.Reason ?? "";
            ws.Cell(r, 5).Value = s.StartedAt.ToString("u");
            ws.Cell(r, 6).Value = s.EndedAt?.ToString("u") ?? "";
        }

        ws.Columns().AdjustToContents();
        return ExcelFile(wb, $"nexus-remote-sessions-{DateTime.UtcNow:yyyyMMdd}.xlsx");
    }

    [HttpGet("db-backups/pdf")]
    public async Task<IActionResult> ExportDbBackupsPdf(CancellationToken ct)
    {
        var backups = await _db.BackupHistories.AsNoTracking().OrderByDescending(b => b.CreatedAt).Take(100).ToListAsync(ct);

        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.Header().Text($"NEXUS Database Backup & Integrity Report — {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC").SemiBold().FontSize(14);
                page.Content().PaddingTop(12).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(4);
                        cols.RelativeColumn(1);
                        cols.RelativeColumn(1);
                    });
                    table.Header(h =>
                    {
                        h.Cell().Text("Timestamp (UTC)").SemiBold();
                        h.Cell().Text("Backup File").SemiBold();
                        h.Cell().Text("Size (KB)").SemiBold();
                        h.Cell().Text("Status").SemiBold();
                    });
                    foreach (var b in backups)
                    {
                        table.Cell().Text(b.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"));
                        table.Cell().Text(b.FilePath);
                        table.Cell().Text((b.FileSizeBytes / 1024.0).ToString("F1"));
                        table.Cell().Text(b.Status);
                    }
                });
            });
        }).GeneratePdf();

        return File(bytes, "application/pdf", $"nexus-db-backups-{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    [HttpGet("firewall/pdf")]
    public async Task<IActionResult> ExportFirewallPdf(CancellationToken ct)
    {
        var policies = await _db.FirewallPolicies.AsNoTracking().OrderBy(p => p.Priority).ToListAsync(ct);

        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.Header().Text($"NEXUS Firewall & Security Policy Report — {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC").SemiBold().FontSize(14);
                page.Content().PaddingTop(12).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(1);
                        cols.RelativeColumn(3);
                        cols.RelativeColumn(2);
                        cols.RelativeColumn(1);
                        cols.RelativeColumn(2);
                    });
                    table.Header(h =>
                    {
                        h.Cell().Text("Priority").SemiBold();
                        h.Cell().Text("Policy Name").SemiBold();
                        h.Cell().Text("Type").SemiBold();
                        h.Cell().Text("Action").SemiBold();
                        h.Cell().Text("Gateway Applied").SemiBold();
                    });
                    foreach (var p in policies)
                    {
                        table.Cell().Text(p.Priority.ToString());
                        table.Cell().Text(p.Name);
                        table.Cell().Text(p.RuleType);
                        table.Cell().Text(p.Action);
                        table.Cell().Text(p.IsAppliedToGateway ? "Yes" : "Pending");
                    }
                });
            });
        }).GeneratePdf();

        return File(bytes, "application/pdf", $"nexus-firewall-{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    private FileContentResult ExcelFile(XLWorkbook wb, string filename)
    {
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", filename);
    }
}
