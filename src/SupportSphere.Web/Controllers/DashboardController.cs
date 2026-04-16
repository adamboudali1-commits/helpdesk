using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using SupportSphere.Application.Abstractions.Security;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.DTOs.Analytics;
using SupportSphere.Domain.Enums;
using SupportSphere.Web.ViewModels.Dashboard;
using SupportSphere.Web.Localization;
using SupportSphere.Web;
using System.Globalization;
using System.Text;

namespace SupportSphere.Web.Controllers;

[Authorize(Policy = "AdminOnly")]
public class DashboardController : Controller
{
    private const int DashboardWindowDays = 90;

    private readonly IAnalyticsService _analyticsService;
    private readonly INotificationService _notificationService;
    private readonly ICurrentUserContext _currentUser;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public DashboardController(
        IAnalyticsService analyticsService,
        INotificationService notificationService,
        ICurrentUserContext currentUser,
        IStringLocalizer<SharedResource> localizer)
    {
        _analyticsService = analyticsService;
        _notificationService = notificationService;
        _currentUser = currentUser;
        _localizer = localizer;
    }

    public async Task<IActionResult> Index()
    {
        var toUtc = DateTime.UtcNow;
        var fromUtc = toUtc.AddDays(-DashboardWindowDays);

        var summary = await _analyticsService.GetDashboardSummaryAsync(fromUtc, toUtc, HttpContext.RequestAborted);
        var notifications = await _notificationService.GetUnreadAsync(_currentUser.UserId, 8, HttpContext.RequestAborted);

        var model = new DashboardViewModel
        {
            Summary = summary,
            UnreadNotifications = notifications,
            FromUtc = fromUtc,
            ToUtc = toUtc
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Snapshot()
    {
        var toUtc = DateTime.UtcNow;
        var fromUtc = toUtc.AddDays(-DashboardWindowDays);

        var summary = await _analyticsService.GetDashboardSummaryAsync(fromUtc, toUtc, HttpContext.RequestAborted);

        return Json(new
        {
            refreshedAtUtc = toUtc,
            summary = new
            {
                openTickets = summary.OpenTickets,
                pendingTickets = summary.PendingTickets,
                resolvedTickets = summary.ResolvedTickets,
                closedTickets = summary.ClosedTickets,
                slaBreaches = summary.SlaBreaches,
                ticketsAtRiskNextTwoHours = summary.TicketsAtRiskNextTwoHours,
                escalationAlertsCount = summary.EscalationAlertsCount,
                activeAgents = summary.ActiveAgents,
                availableAgents = summary.AvailableAgents,
                busyAgents = summary.BusyAgents,
                averageResponseMinutes = summary.AverageResponseMinutes,
                meanTimeToResolutionMinutes = summary.MeanTimeToResolutionMinutes,
                firstContactResolutionRate = summary.FirstContactResolutionRate,
                firstResponseSlaRate = summary.FirstResponseSlaRate,
                resolutionSlaRate = summary.ResolutionSlaRate,
                slaComplianceRate = summary.SlaComplianceRate,
                resolutionRate = summary.ResolutionRate,
                csatScore = summary.CsatScore,
                csatPositiveRate = summary.CsatPositiveRate,
                csatResponses = summary.CsatResponses,
                ticketsPerDay = summary.TicketsPerDay.Select(x => new { label = x.Label, value = x.Value }),
                categoriesDistribution = summary.CategoriesDistribution.Select(x => new
                {
                    label = _localizer.TextOrDefault($"Category.{x.Label}", x.Label),
                    value = x.Value
                }),
                slaComplianceBySource = summary.SlaComplianceBySource.Select(x => new
                {
                    label = _localizer.TextOrDefault($"Enum.TicketSource.{x.Label}", x.Label),
                    value = x.Value
                }),
                slaBreachesByPriority = summary.SlaBreachesByPriority.Select(x => new
                {
                    label = _localizer.TextOrDefault($"Enum.TicketPriority.{x.Label}", x.Label),
                    value = x.Value
                }),
                agentAvailability = summary.AgentAvailability.Select(x => new
                {
                    agentId = x.AgentId,
                    agentName = x.AgentName,
                    activeTickets = x.ActiveTickets,
                    utilizationRate = x.UtilizationRate,
                    isAvailable = x.IsAvailable,
                    performanceRating = x.PerformanceRating,
                    performanceFeedbackCount = x.PerformanceFeedbackCount,
                    availabilityStatus = x.AvailabilityStatus
                }),
                escalationAlerts = summary.EscalationAlerts.Select(x => new
                {
                    ticketId = x.TicketId,
                    ticketNumber = x.TicketNumber,
                    title = x.Title,
                    priority = _localizer.EnumText(x.Priority),
                    status = _localizer.EnumText(x.Status),
                    assignedAgentName = string.IsNullOrWhiteSpace(x.AssignedAgentName)
                        ? _localizer["Non assigné"].Value
                        : x.AssignedAgentName,
                    customerName = x.CustomerName,
                    minutesToDeadline = x.MinutesToDeadline,
                    isBreached = x.IsBreached
                })
            }
        });
    }

    [HttpGet]
    public async Task<IActionResult> Drilldown(string metricId)
    {
        var toUtc = DateTime.UtcNow;
        var fromUtc = toUtc.AddDays(-DashboardWindowDays);

        var drilldown = await _analyticsService.GetKpiDrilldownAsync(metricId, fromUtc, toUtc, HttpContext.RequestAborted);
        var rows = LocalizeDrilldownRows(drilldown);

        return Json(new
        {
            metricId = drilldown.MetricId,
            title = drilldown.Title,
            summary = drilldown.Summary,
            generatedAtUtc = drilldown.GeneratedAtUtc,
            rows = rows.Select(row => new
            {
                dimension = row.Dimension,
                segment = row.Segment,
                metricValue = row.MetricValue,
                ticketCount = row.TicketCount,
                sharePercent = row.SharePercent,
                insight = row.Insight
            })
        });
    }

    [HttpGet]
    public async Task<IActionResult> DrilldownExport(string metricId, string format = "excel")
    {
        var toUtc = DateTime.UtcNow;
        var fromUtc = toUtc.AddDays(-DashboardWindowDays);

        var drilldown = await _analyticsService.GetKpiDrilldownAsync(metricId, fromUtc, toUtc, HttpContext.RequestAborted);
        var rows = LocalizeDrilldownRows(drilldown);

        var safeMetric = string.IsNullOrWhiteSpace(drilldown.MetricId)
            ? "metric"
            : drilldown.MetricId.Trim().ToLowerInvariant();

        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

        if (string.Equals(format, "pdf", StringComparison.OrdinalIgnoreCase))
        {
            var pdfBytes = BuildDrilldownPdf(drilldown, rows);
            var fileName = $"kpi-{safeMetric}-{timestamp}.pdf";
            return File(pdfBytes, "application/pdf", fileName);
        }

        var csvBytes = BuildDrilldownCsv(drilldown, rows);
        var csvName = $"kpi-{safeMetric}-{timestamp}.csv";
        return File(csvBytes, "text/csv; charset=utf-8", csvName);
    }

    private IReadOnlyList<LocalizedDrilldownRow> LocalizeDrilldownRows(KpiDrilldownDto drilldown)
    {
        return drilldown.Rows.Select(row =>
        {
            var segment = row.Segment;
            if (string.Equals(row.Dimension, "Category", StringComparison.OrdinalIgnoreCase))
            {
                segment = _localizer.TextOrDefault($"Category.{row.Segment}", row.Segment);
            }
            else if (string.Equals(row.Dimension, "Channel", StringComparison.OrdinalIgnoreCase)
                && Enum.TryParse<TicketSource>(row.Segment, true, out var source))
            {
                segment = _localizer.EnumText(source);
            }

            return new LocalizedDrilldownRow(
                row.Dimension,
                segment,
                row.MetricValue,
                row.TicketCount,
                row.SharePercent,
                row.Insight);
        }).ToList();
    }

    private static byte[] BuildDrilldownCsv(KpiDrilldownDto drilldown, IReadOnlyList<LocalizedDrilldownRow> rows)
    {
        var builder = new StringBuilder();
        builder.AppendLine("MetricId,Title,Summary,GeneratedAtUtc");
        builder.AppendLine($"{EscapeCsv(drilldown.MetricId)},{EscapeCsv(drilldown.Title)},{EscapeCsv(drilldown.Summary)},{EscapeCsv(drilldown.GeneratedAtUtc.ToString("u", CultureInfo.InvariantCulture))}");
        builder.AppendLine();
        builder.AppendLine("Dimension,Segment,MetricValue,TicketCount,SharePercent,Insight");

        foreach (var row in rows)
        {
            builder.AppendLine($"{EscapeCsv(row.Dimension)},{EscapeCsv(row.Segment)},{row.MetricValue.ToString("0.##", CultureInfo.InvariantCulture)},{row.TicketCount},{row.SharePercent.ToString("0.##", CultureInfo.InvariantCulture)},{EscapeCsv(row.Insight)}");
        }

        var bodyBytes = Encoding.UTF8.GetBytes(builder.ToString());
        var bom = Encoding.UTF8.GetPreamble();
        var result = new byte[bom.Length + bodyBytes.Length];
        Buffer.BlockCopy(bom, 0, result, 0, bom.Length);
        Buffer.BlockCopy(bodyBytes, 0, result, bom.Length, bodyBytes.Length);
        return result;
    }

    private static byte[] BuildDrilldownPdf(KpiDrilldownDto drilldown, IReadOnlyList<LocalizedDrilldownRow> rows)
    {
        var lines = new List<string>
        {
            drilldown.Title,
            drilldown.Summary,
            $"Generated: {drilldown.GeneratedAtUtc:u}",
            string.Empty,
            "Dimension | Segment | Metric | Tickets | Share | Insight"
        };

        const int maxRowsInPdf = 35;
        foreach (var row in rows.Take(maxRowsInPdf))
        {
            lines.Add($"{row.Dimension} | {row.Segment} | {row.MetricValue:0.##} | {row.TicketCount} | {row.SharePercent:0.##}% | {row.Insight}");
        }

        if (rows.Count > maxRowsInPdf)
        {
            lines.Add($"... +{rows.Count - maxRowsInPdf} more rows");
        }

        return BuildSimplePdf(lines);
    }

    private static byte[] BuildSimplePdf(IReadOnlyList<string> lines)
    {
        var renderedLines = lines
            .Select(line => EscapePdfText(ToPdfAscii(Truncate(line, 130))))
            .ToList();

        var streamBuilder = new StringBuilder();
        streamBuilder.AppendLine("BT");
        streamBuilder.AppendLine("/F1 10 Tf");
        streamBuilder.AppendLine("40 760 Td");

        const int maxLines = 48;
        for (var i = 0; i < renderedLines.Count && i < maxLines; i++)
        {
            if (i > 0)
            {
                streamBuilder.AppendLine("0 -14 Td");
            }

            streamBuilder.AppendLine($"({renderedLines[i]}) Tj");
        }

        streamBuilder.AppendLine("ET");

        var stream = streamBuilder.ToString();
        var streamLength = Encoding.ASCII.GetByteCount(stream);

        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>",
            $"<< /Length {streamLength} >>\nstream\n{stream}endstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"
        };

        using var memoryStream = new MemoryStream();
        using var writer = new StreamWriter(memoryStream, Encoding.ASCII, 1024, leaveOpen: true);

        writer.Write("%PDF-1.4\n");
        writer.Flush();

        var offsets = new List<long>();

        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(memoryStream.Position);
            writer.Write($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
            writer.Flush();
        }

        var xrefOffset = memoryStream.Position;

        writer.Write($"xref\n0 {objects.Count + 1}\n");
        writer.Write("0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            writer.Write($"{offset:0000000000} 00000 n \n");
        }

        writer.Write($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF");
        writer.Flush();

        return memoryStream.ToArray();
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var escaped = value.Replace("\"", "\"\"");
        return $"\"{escaped}\"";
    }

    private static string EscapePdfText(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("(", "\\(", StringComparison.Ordinal)
            .Replace(")", "\\)", StringComparison.Ordinal);
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
        {
            return value;
        }

        return value[..Math.Max(0, maxLength - 3)] + "...";
    }

    private static string ToPdfAscii(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);

        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (character is >= ' ' and <= '~')
            {
                builder.Append(character);
            }
            else
            {
                builder.Append('?');
            }
        }

        return builder.ToString();
    }

    private sealed record LocalizedDrilldownRow(
        string Dimension,
        string Segment,
        decimal MetricValue,
        int TicketCount,
        decimal SharePercent,
        string Insight);
}
