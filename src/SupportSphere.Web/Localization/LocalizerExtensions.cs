using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Localization;
using SupportSphere.Application.DTOs.Tickets;
using SupportSphere.Domain.Enums;

namespace SupportSphere.Web.Localization;

public static class LocalizerExtensions
{
    public static string TextOrDefault(this IStringLocalizer localizer, string key, string fallback)
    {
        var localized = localizer[key];
        return localized.ResourceNotFound ? fallback : localized.Value;
    }

    public static string EnumText(this IStringLocalizer localizer, Enum value)
    {
        return localizer.TextOrDefault($"Enum.{value.GetType().Name}.{value}", value.ToString());
    }

    public static IEnumerable<SelectListItem> EnumOptions<TEnum>(this IStringLocalizer localizer, TEnum? selectedValue = null)
        where TEnum : struct, Enum
    {
        return Enum.GetValues<TEnum>().Select(value => new SelectListItem
        {
            Value = value.ToString(),
            Text = localizer.EnumText(value),
            Selected = selectedValue.HasValue && EqualityComparer<TEnum>.Default.Equals(value, selectedValue.Value)
        });
    }

    public static string NotificationTitle(this IStringLocalizer localizer, string title)
    {
        const string prefix = "Ticket ";
        const string suffix = " update";

        if (title.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && title.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            && title.Length > prefix.Length + suffix.Length)
        {
            var ticketNumber = title.Substring(prefix.Length, title.Length - prefix.Length - suffix.Length);
            return localizer["Ticket {0} update", ticketNumber];
        }

        return localizer.TextOrDefault($"Notification.{title}", title);
    }

    public static string NotificationBody(this IStringLocalizer localizer, string body)
    {
        const string prefix = "Ticket status changed to ";

        if (body.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && body.EndsWith("."))
        {
            var statusText = body.Substring(prefix.Length, body.Length - prefix.Length - 1);
            if (Enum.TryParse<TicketStatus>(statusText, true, out var status))
            {
                return localizer["Ticket status changed to {0}.", localizer.EnumText(status)];
            }
        }

        return localizer.TextOrDefault($"Notification.{body}", body);
    }

    public static string TicketSummaryText(this IStringLocalizer localizer, TicketDto ticket)
    {
        var lastComment = ticket.Comments.OrderByDescending(x => x.CreatedDateUtc).FirstOrDefault();
        var lastUpdate = lastComment == null
            ? localizer["No comments yet"].Value
            : lastComment.CreatedDateUtc.ToLocalTime().ToString("g");

        return localizer[
            "Ticket {0}: {1}. Status: {2}. Priority: {3}. Comments: {4}. Last update: {5}.",
            ticket.TicketNumber,
            localizer.TextOrDefault($"Seed.{ticket.Title}", ticket.Title),
            localizer.EnumText(ticket.Status),
            localizer.EnumText(ticket.Priority),
            ticket.Comments.Count,
            lastUpdate];
    }
}
