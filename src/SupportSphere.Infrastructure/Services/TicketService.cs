using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Application.Abstractions.Services;
using SupportSphere.Application.Common;
using SupportSphere.Application.DTOs.Tickets;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Services;

public class TicketService : ITicketService
{
    private static readonly HashSet<string> SystemSuggestedTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "request-support",
        "bug",
        "feature-request",
        "feedback",
        "urgent"
    };

    private readonly IUnitOfWork _unitOfWork;
    private readonly SupportSphereDbContext _context;
    private readonly IAutomationService _automationService;
    private readonly IAiAssistService _aiAssistService;
    private readonly INotificationService _notificationService;
    private readonly IFileStorageService _fileStorageService;
    private readonly IWebhookDispatcher _webhookDispatcher;
    private readonly ILogger<TicketService> _logger;

    public TicketService(
        IUnitOfWork unitOfWork,
        SupportSphereDbContext context,
        IAutomationService automationService,
        IAiAssistService aiAssistService,
        INotificationService notificationService,
        IFileStorageService fileStorageService,
        IWebhookDispatcher webhookDispatcher,
        ILogger<TicketService> logger)
    {
        _unitOfWork = unitOfWork;
        _context = context;
        _automationService = automationService;
        _aiAssistService = aiAssistService;
        _notificationService = notificationService;
        _fileStorageService = fileStorageService;
        _webhookDispatcher = webhookDispatcher;
        _logger = logger;
    }

    public async Task<TicketDto> CreateTicketAsync(CreateTicketRequest request, Guid customerId, string customerName, CancellationToken cancellationToken = default)
    {
        var aiSuggestion = await _aiAssistService.GenerateSuggestionAsync(request.Title, request.Description, cancellationToken);
        var categoryId = request.CategoryId ?? Guid.Empty;

        if (!string.IsNullOrWhiteSpace(request.NewCategoryName))
        {
            var category = new Category
            {
                Name = request.NewCategoryName.Trim(),
                Description = "Created from ticket",
                ColorHex = "#1f8ef1"
            };
            await _context.Categories.AddAsync(category, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            categoryId = category.Id;
        }
        else if (categoryId == Guid.Empty)
        {
            categoryId = await ResolveCategoryIdAsync(aiSuggestion.SuggestedCategory, cancellationToken);
        }

        var sequenceValue = await _unitOfWork.Tickets.GetNextGlobalTicketNumberAsync(cancellationToken);
        var ticket = new Ticket
        {
            TicketNumber = FormatTicketNumber(sequenceValue),
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            CategoryId = categoryId,
            Priority = request.Priority,
            Status = TicketStatus.Draft, // Set as Draft initially
            Source = request.Source,
            ExternalChannelReference = request.ExternalChannelReference,
            CustomerId = customerId,
            CreatedDateUtc = DateTime.UtcNow,
            UpdatedDateUtc = DateTime.UtcNow,
            SlaDeadlineUtc = CalculateSlaDeadline(request.Priority)
        };

        var createHistory = new TicketHistory
        {
            EventType = "Created",
            NewValue = $"Ticket created by {customerName}",
            PerformedByUserId = customerId,
            PerformedByDisplayName = customerName,
            OccurredAtUtc = DateTime.UtcNow
        };
        ticket.History.Add(createHistory);

        var allTags = request.InitialTags
            .Concat(aiSuggestion.SuggestedTags)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeTagName)
            .Where(x => x.Length > 0)
            .Distinct()
            .Take(8)
            .ToList();

        await AttachTagsAsync(ticket, allTags, cancellationToken);

        await _unitOfWork.Tickets.AddAsync(ticket, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _automationService.EvaluateRulesAsync(ticket, RuleTriggerType.OnTicketCreated, cancellationToken);
        await _notificationService.NotifyTicketUpdateAsync(ticket, "Ticket created and submitted.", cancellationToken);
        await _webhookDispatcher.DispatchAsync("ticket.created", new
        {
            ticket.Id,
            ticket.TicketNumber,
            ticket.Title,
            ticket.Priority,
            ticket.Status
        }, cancellationToken);

        _logger.LogInformation("Ticket {TicketNumber} created", ticket.TicketNumber);
        return await GetTicketByIdAsync(ticket.Id, cancellationToken) ?? MapTicket(ticket, new Dictionary<Guid, UserSnapshot>());
    }

    public async Task<TicketDto> AddTagAsync(Guid ticketId, string tagName, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(ticketId, cancellationToken)
            ?? throw new KeyNotFoundException("Ticket not found.");

        var normalizedTag = NormalizeTagName(tagName);
        if (string.IsNullOrWhiteSpace(normalizedTag))
        {
            throw new InvalidOperationException("Tag name is invalid.");
        }

        if (ticket.TicketTags.Any(x => x.Tag != null && x.Tag.Name == normalizedTag))
        {
            return await GetTicketByIdAsync(ticket.Id, cancellationToken) ?? MapTicket(ticket, new Dictionary<Guid, UserSnapshot>());
        }

        await AttachTagsAsync(ticket, new[] { normalizedTag }, cancellationToken);
        ticket.UpdatedDateUtc = DateTime.UtcNow;

        var history = new TicketHistory
        {
            EventType = "TagAdded",
            NewValue = normalizedTag,
            PerformedByUserId = performedByUserId,
            PerformedByDisplayName = performedBy,
            OccurredAtUtc = DateTime.UtcNow
        };
        ticket.History.Add(history);
        _context.Entry(history).State = EntityState.Added;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _automationService.EvaluateRulesAsync(ticket, RuleTriggerType.OnTagAdded, cancellationToken);
        return await GetTicketByIdAsync(ticket.Id, cancellationToken) ?? MapTicket(ticket, new Dictionary<Guid, UserSnapshot>());
    }

    public async Task<TicketDto> RemoveTagAsync(Guid ticketId, string tagName, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(ticketId, cancellationToken)
            ?? throw new KeyNotFoundException("Ticket not found.");

        var normalizedTag = NormalizeTagName(tagName);
        if (string.IsNullOrWhiteSpace(normalizedTag))
        {
            throw new InvalidOperationException("Tag name is invalid.");
        }

        var ticketTag = ticket.TicketTags
            .FirstOrDefault(x => x.Tag != null && x.Tag.Name == normalizedTag);

        if (ticketTag == null)
        {
            return await GetTicketByIdAsync(ticket.Id, cancellationToken) ?? MapTicket(ticket, new Dictionary<Guid, UserSnapshot>());
        }

        ticket.TicketTags.Remove(ticketTag);
        _context.Remove(ticketTag);
        ticket.UpdatedDateUtc = DateTime.UtcNow;

        var history = new TicketHistory
        {
            EventType = "TagRemoved",
            OldValue = normalizedTag,
            PerformedByUserId = performedByUserId,
            PerformedByDisplayName = performedBy,
            OccurredAtUtc = DateTime.UtcNow
        };
        ticket.History.Add(history);
        _context.Entry(history).State = EntityState.Added;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetTicketByIdAsync(ticket.Id, cancellationToken) ?? MapTicket(ticket, new Dictionary<Guid, UserSnapshot>());
    }

    public async Task<PagedResult<TicketDto>> GetTicketsAsync(TicketListFilter filter, CancellationToken cancellationToken = default)
    {
        var result = await _unitOfWork.Tickets.GetFilteredAsync(filter, cancellationToken);
        var users = await BuildUserLookupAsync(result.Items, cancellationToken);

        return new PagedResult<TicketDto>
        {
            Items = result.Items.Select(x => MapTicket(x, users)).ToList(),
            TotalCount = result.TotalCount,
            Page = result.Page,
            PageSize = result.PageSize
        };
    }

    public async Task<TicketDto?> GetTicketByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(id, cancellationToken);
        if (ticket == null)
        {
            return null;
        }

        var users = await BuildUserLookupAsync(new[] { ticket }, cancellationToken);
        return MapTicket(ticket, users);
    }

    public async Task AssignTicketAsync(Guid ticketId, Guid agentId, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(ticketId, cancellationToken)
            ?? throw new KeyNotFoundException("Ticket not found.");

        var previousAgent = ticket.AssignedAgentId;
        ticket.AssignedAgentId = agentId;
        ticket.UpdatedDateUtc = DateTime.UtcNow;

        var assignmentHistory = new TicketHistory
        {
            EventType = "Assigned",
            OldValue = previousAgent?.ToString() ?? "Unassigned",
            NewValue = agentId.ToString(),
            PerformedByUserId = performedByUserId,
            PerformedByDisplayName = performedBy,
            OccurredAtUtc = DateTime.UtcNow
        };
        ticket.History.Add(assignmentHistory);
        _context.Entry(assignmentHistory).State = EntityState.Added;

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _notificationService.NotifyTicketUpdateAsync(ticket, "Ticket assignment updated.", cancellationToken);
        await _webhookDispatcher.DispatchAsync("ticket.assigned", new { ticket.Id, ticket.AssignedAgentId }, cancellationToken);
    }

    public async Task UpdateStatusAsync(Guid ticketId, UpdateTicketStatusRequest request, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(ticketId, cancellationToken)
            ?? throw new KeyNotFoundException("Ticket not found.");

        var oldStatus = ticket.Status;
        ticket.Status = request.Status;
        ticket.UpdatedDateUtc = DateTime.UtcNow;

        if (request.Status is TicketStatus.Solved or TicketStatus.Resolved or TicketStatus.Closed)
        {
            ticket.ResolvedAtUtc = DateTime.UtcNow;
        }

        var statusHistory = new TicketHistory
        {
            EventType = "StatusChanged",
            OldValue = oldStatus.ToString(),
            NewValue = request.Status.ToString(),
            PerformedByUserId = performedByUserId,
            PerformedByDisplayName = performedBy,
            OccurredAtUtc = DateTime.UtcNow
        };
        ticket.History.Add(statusHistory);
        _context.Entry(statusHistory).State = EntityState.Added;

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        await _automationService.EvaluateRulesAsync(ticket, RuleTriggerType.OnTicketUpdated, cancellationToken);
        await _notificationService.NotifyTicketUpdateAsync(ticket, $"Ticket status changed to {request.Status}.", cancellationToken);
        await _webhookDispatcher.DispatchAsync("ticket.status-changed", new { ticket.Id, oldStatus, request.Status }, cancellationToken);
    }

    public async Task UpdatePriorityAsync(Guid ticketId, UpdateTicketPriorityRequest request, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(ticketId, cancellationToken)
            ?? throw new KeyNotFoundException("Ticket not found.");

        var oldPriority = ticket.Priority;
        ticket.Priority = request.Priority;
        ticket.UpdatedDateUtc = DateTime.UtcNow;
        ticket.SlaDeadlineUtc = CalculateSlaDeadline(request.Priority);

        var history = new TicketHistory
        {
            EventType = "PriorityChanged",
            OldValue = oldPriority.ToString(),
            NewValue = request.Priority.ToString(),
            PerformedByUserId = performedByUserId,
            PerformedByDisplayName = performedBy,
            OccurredAtUtc = DateTime.UtcNow
        };
        ticket.History.Add(history);
        _context.Entry(history).State = EntityState.Added;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateCategoryAsync(Guid ticketId, UpdateTicketCategoryRequest request, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(ticketId, cancellationToken)
            ?? throw new KeyNotFoundException("Ticket not found.");

        var oldCategory = ticket.CategoryId;
        ticket.CategoryId = request.CategoryId;
        ticket.UpdatedDateUtc = DateTime.UtcNow;

        var history = new TicketHistory
        {
            EventType = "CategoryChanged",
            OldValue = oldCategory.ToString(),
            NewValue = request.CategoryId.ToString(),
            PerformedByUserId = performedByUserId,
            PerformedByDisplayName = performedBy,
            OccurredAtUtc = DateTime.UtcNow
        };
        ticket.History.Add(history);
        _context.Entry(history).State = EntityState.Added;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task MoveTicketAsync(Guid ticketId, MoveTicketRequest request, Guid performedByUserId, string performedBy, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(ticketId, cancellationToken)
            ?? throw new KeyNotFoundException("Ticket not found.");

        var destination = request.Destination?.Trim().ToLowerInvariant() ?? string.Empty;
        var oldLocation = GetMailbox(ticket);

        switch (destination)
        {
            case "archive":
                ticket.IsArchived = true;
                ticket.IsSpam = false;
                ticket.IsDeleted = false;
                break;
            case "spam":
                ticket.IsArchived = false;
                ticket.IsSpam = true;
                ticket.IsDeleted = false;
                break;
            case "trash":
                ticket.IsArchived = false;
                ticket.IsSpam = false;
                ticket.IsDeleted = true;
                break;
            case "inbox":
            case "manage":
                ticket.IsArchived = false;
                ticket.IsSpam = false;
                ticket.IsDeleted = false;
                break;
            default:
                throw new InvalidOperationException("Unsupported move destination.");
        }

        ticket.UpdatedDateUtc = DateTime.UtcNow;
        var newLocation = GetMailbox(ticket);

        var history = new TicketHistory
        {
            EventType = "TicketMoved",
            OldValue = oldLocation,
            NewValue = newLocation,
            PerformedByUserId = performedByUserId,
            PerformedByDisplayName = performedBy,
            OccurredAtUtc = DateTime.UtcNow
        };
        ticket.History.Add(history);
        _context.Entry(history).State = EntityState.Added;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task AddCommentAsync(Guid ticketId, AddTicketCommentRequest request, Guid authorUserId, string authorName, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(ticketId, cancellationToken)
            ?? throw new KeyNotFoundException("Ticket not found.");

        var comment = new TicketComment
        {
            TicketId = ticket.Id,
            AuthorUserId = authorUserId,
            AuthorDisplayName = authorName,
            Body = request.Body,
            IsInternal = request.IsInternal,
            CreatedDateUtc = DateTime.UtcNow
        };
        ticket.Comments.Add(comment);
        _context.Entry(comment).State = EntityState.Added;

        if (!request.IsInternal && !ticket.FirstResponseAtUtc.HasValue && authorUserId != ticket.CustomerId)
        {
            ticket.FirstResponseAtUtc = DateTime.UtcNow;
        }

        var commentHistory = new TicketHistory
        {
            EventType = request.IsInternal ? "InternalNoteAdded" : "CommentAdded",
            NewValue = request.Body.Length > 120 ? request.Body[..120] : request.Body,
            PerformedByUserId = authorUserId,
            PerformedByDisplayName = authorName,
            OccurredAtUtc = DateTime.UtcNow
        };
        ticket.History.Add(commentHistory);
        _context.Entry(commentHistory).State = EntityState.Added;

        ticket.UpdatedDateUtc = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (!request.IsInternal)
        {
            await _notificationService.NotifyTicketUpdateAsync(ticket, "A new comment has been added to your ticket.", cancellationToken);
            await _webhookDispatcher.DispatchAsync("ticket.comment-added", new { ticket.Id, request.IsInternal }, cancellationToken);
        }
    }

    public async Task AddAttachmentAsync(Guid ticketId, AttachmentUploadRequest request, Guid uploaderUserId, CancellationToken cancellationToken = default)
    {
        var ticket = await _unitOfWork.Tickets.GetTicketWithDetailsAsync(ticketId, cancellationToken)
            ?? throw new KeyNotFoundException("Ticket not found.");

        var storedFileName = await _fileStorageService.SaveFileAsync(request.FileName, request.ContentType, request.Content, cancellationToken);

        var attachment = new TicketAttachment
        {
            TicketId = ticket.Id,
            FileName = request.FileName,
            StoredFileName = storedFileName,
            ContentType = request.ContentType,
            FileSizeBytes = request.Size,
            UploadedByUserId = uploaderUserId,
            UploadedAtUtc = DateTime.UtcNow
        };
        ticket.Attachments.Add(attachment);
        _context.Entry(attachment).State = EntityState.Added;

        var attachmentHistory = new TicketHistory
        {
            EventType = "AttachmentAdded",
            NewValue = request.FileName,
            PerformedByUserId = uploaderUserId,
            PerformedByDisplayName = "System",
            OccurredAtUtc = DateTime.UtcNow
        };
        ticket.History.Add(attachmentHistory);
        _context.Entry(attachmentHistory).State = EntityState.Added;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TicketDto>> GetSimilarTicketsAsync(string title, string description, int take = 5, CancellationToken cancellationToken = default)
    {
        var similar = await _unitOfWork.Tickets.GetSimilarAsync(title, description, take, cancellationToken);
        var users = await BuildUserLookupAsync(similar, cancellationToken);
        return similar.Select(x => MapTicket(x, users)).ToList();
    }

    private static DateTime CalculateSlaDeadline(TicketPriority priority)
    {
        return priority switch
        {
            TicketPriority.Critical => DateTime.UtcNow.AddHours(4),
            TicketPriority.High => DateTime.UtcNow.AddHours(8),
            TicketPriority.Medium => DateTime.UtcNow.AddHours(24),
            _ => DateTime.UtcNow.AddHours(48)
        };
    }

    private static string FormatTicketNumber(long nextValue) => $"#{nextValue:D4}";

    private async Task<Guid> ResolveCategoryIdAsync(string suggestedCategory, CancellationToken cancellationToken)
    {
        var bySuggestion = await _context.Categories
            .Where(x => x.Name == suggestedCategory)
            .Select(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (bySuggestion != Guid.Empty)
        {
            return bySuggestion;
        }

        return await _context.Categories.Select(x => x.Id).FirstAsync(cancellationToken);
    }

    private async Task AttachTagsAsync(Ticket ticket, IReadOnlyCollection<string> tagNames, CancellationToken cancellationToken)
    {
        foreach (var tagName in tagNames)
        {
            var existingTag = await _unitOfWork.Tickets.FindTagByNameAsync(tagName, cancellationToken);
            if (existingTag == null)
            {
                existingTag = new Tag
                {
                    Name = tagName,
                    IsSystemTag = SystemSuggestedTags.Contains(tagName)
                };
                await _context.Tags.AddAsync(existingTag, cancellationToken);
            }

            if (ticket.TicketTags.Any(x => x.TagId == existingTag.Id))
            {
                continue;
            }

            ticket.TicketTags.Add(new TicketTag
            {
                TicketId = ticket.Id,
                TagId = existingTag.Id,
                Tag = existingTag
            });
        }
    }

    private static string NormalizeTagName(string tagName)
    {
        if (string.IsNullOrWhiteSpace(tagName))
        {
            return string.Empty;
        }

        var cleaned = tagName.Trim().ToLowerInvariant();
        var chars = cleaned.Select(ch =>
        {
            if (char.IsLetterOrDigit(ch))
            {
                return ch;
            }

            return ch is '-' or '_' or ' ' ? '-' : '\0';
        }).Where(ch => ch != '\0').ToArray();

        var normalized = new string(chars)
            .Replace("_", "-")
            .Replace("--", "-")
            .Trim('-');

        while (normalized.Contains("--", StringComparison.Ordinal))
        {
            normalized = normalized.Replace("--", "-", StringComparison.Ordinal);
        }

        return normalized.Length > 60 ? normalized[..60] : normalized;
    }

    private async Task<Dictionary<Guid, UserSnapshot>> BuildUserLookupAsync(IEnumerable<Ticket> tickets, CancellationToken cancellationToken)
    {
        var userIds = tickets
            .Select(x => x.CustomerId)
            .Concat(tickets.Where(x => x.AssignedAgentId.HasValue).Select(x => x.AssignedAgentId!.Value))
            .Distinct()
            .ToList();

        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, UserSnapshot>();
        }

        return await _context.Users
            .AsNoTracking()
            .Where(x => userIds.Contains(x.Id))
            .Select(x => new UserSnapshot
            {
                Id = x.Id,
                DisplayName = x.DisplayName,
                Email = x.Email ?? string.Empty
            })
            .ToDictionaryAsync(x => x.Id, cancellationToken);
    }

    private static string GetMailbox(Ticket ticket)
    {
        if (ticket.IsDeleted)
        {
            return "trash";
        }

        if (ticket.IsSpam)
        {
            return "spam";
        }

        if (ticket.IsArchived)
        {
            return "archive";
        }

        return "inbox";
    }

    private static TicketDto MapTicket(Ticket ticket, IReadOnlyDictionary<Guid, UserSnapshot> users)
    {
        users.TryGetValue(ticket.CustomerId, out var requester);

        UserSnapshot? assignedAgent = null;
        if (ticket.AssignedAgentId.HasValue)
        {
            users.TryGetValue(ticket.AssignedAgentId.Value, out assignedAgent);
        }

        return new TicketDto
        {
            Id = ticket.Id,
            TicketNumber = ticket.TicketNumber,
            Title = ticket.Title,
            Description = ticket.Description,
            Category = ticket.Category?.Name ?? "Uncategorized",
            Priority = ticket.Priority,
            Status = ticket.Status,
            CreatedDateUtc = ticket.CreatedDateUtc,
            UpdatedDateUtc = ticket.UpdatedDateUtc,
            SlaDeadlineUtc = ticket.SlaDeadlineUtc,
            RequesterName = requester?.DisplayName ?? "Utilisateur",
            RequesterEmail = requester?.Email ?? string.Empty,
            AssignedAgentId = ticket.AssignedAgentId,
            AssignedAgentName = assignedAgent?.DisplayName,
            CustomerId = ticket.CustomerId,
            IsArchived = ticket.IsArchived,
            IsSpam = ticket.IsSpam,
            IsDeleted = ticket.IsDeleted,
            Tags = ticket.TicketTags.Select(x => x.Tag?.Name ?? string.Empty).Where(x => x.Length > 0).Distinct().ToList(),
            Attachments = ticket.Attachments
                .OrderByDescending(x => x.UploadedAtUtc)
                .Select(x => new TicketAttachmentDto
                {
                    Id = x.Id,
                    FileName = x.FileName,
                    StoredFileName = x.StoredFileName,
                    ContentType = x.ContentType,
                    FileSizeBytes = x.FileSizeBytes,
                    UploadedAtUtc = x.UploadedAtUtc
                })
                .ToList(),
            Comments = ticket.Comments
                .OrderBy(x => x.CreatedDateUtc)
                .Select(x => new TicketCommentDto
                {
                    Id = x.Id,
                    AuthorDisplayName = x.AuthorDisplayName,
                    Body = x.Body,
                    IsInternal = x.IsInternal,
                    CreatedDateUtc = x.CreatedDateUtc
                })
                .ToList(),
            History = ticket.History
                .OrderByDescending(x => x.OccurredAtUtc)
                .Select(x => new TicketHistoryEntryDto
                {
                    EventType = x.EventType,
                    OldValue = x.OldValue,
                    NewValue = x.NewValue,
                    PerformedBy = x.PerformedByDisplayName,
                    OccurredAtUtc = x.OccurredAtUtc
                })
                .ToList()
        };
    }

    private sealed class UserSnapshot
    {
        public Guid Id { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
    }
}
