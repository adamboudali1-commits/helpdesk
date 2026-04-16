using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Data;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Identity;

namespace SupportSphere.Infrastructure.Data;

public static class SupportSphereDbSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SupportSphereDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        await context.Database.EnsureCreatedAsync(cancellationToken);
        await EnsureTicketNumberSequenceAsync(context, cancellationToken);
        await EnsureTicketLifecycleColumnsAsync(context, cancellationToken);

        var roles = new[] { "Agent helpdesk", "Agent technique", "Utilisateur" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new ApplicationRole { Name = role, NormalizedName = role.ToUpperInvariant() });
            }
        }

        var Admin = await EnsureUserAsync(userManager, "admin@supportsphere.local", "SupportSphere!123", "SupportSphere Admin", cancellationToken);
        var agent = await EnsureUserAsync(userManager, "agent@supportsphere.local", "SupportSphere!123", "Alex agent", cancellationToken);
        var Customer = await EnsureUserAsync(userManager, "Customer@supportsphere.local", "SupportSphere!123", "Casey Customer", cancellationToken);

        await EnsureRoleAsync(userManager, Admin, "Agent helpdesk");
        await EnsureRoleAsync(userManager, agent, "Agent technique");
        await EnsureRoleAsync(userManager, Customer, "Utilisateur");

        if (!await context.Categories.AnyAsync(cancellationToken))
        {
            var categories = new[]
            {
                new Category { Name = "Technical", Description = "Technical incidents and bugs", ColorHex = "#0f766e" },
                new Category { Name = "Billing", Description = "Invoices, refunds and payment issues", ColorHex = "#f59e0b" },
                new Category { Name = "Account", Description = "Authentication and profile requests", ColorHex = "#2563eb" }
            };

            await context.Categories.AddRangeAsync(categories, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        var requiredTags = new[]
        {
            "request-support",
            "bug",
            "feature-request",
            "feedback",
            "urgent"
        };

        var existingTags = await context.Tags
            .Select(x => x.Name)
            .ToListAsync(cancellationToken);

        var missingTags = requiredTags
            .Except(existingTags, StringComparer.OrdinalIgnoreCase)
            .Select(x => new Tag { Name = x, IsSystemTag = true })
            .ToList();

        if (missingTags.Count > 0)
        {
            await context.Tags.AddRangeAsync(missingTags, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        if (!await context.AutomationRules.AnyAsync(cancellationToken))
        {
            await context.AutomationRules.AddRangeAsync(
            [
                new AutomationRule
                {
                    Name = "High Priority to agent",
                    Description = "Assign high priority tickets to first available agent",
                    Trigger = RuleTriggerType.OnTicketCreated,
                    PriorityOrder = 1,
                    ConditionJson = "{\"priorityEquals\":\"High\"}",
                    ActionJson = "{\"assignToRole\":\"agent\",\"addTag\":\"urgent\"}",
                    IsEnabled = true
                },
                new AutomationRule
                {
                    Name = "48h No Reply Reminder",
                    Description = "Send reminder when no update in 48 hours",
                    Trigger = RuleTriggerType.Scheduled,
                    PriorityOrder = 2,
                    ConditionJson = "{\"hoursWithoutReplyGreaterThan\":48}",
                    ActionJson = "{\"sendReminder\":true}",
                    IsEnabled = true
                }
            ], cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        const string adminTicketAlertRule = "New Ticket Email To Admin";
        const string adminTicketAlertRuleActionJson = "{\"sendEmailSubject\":\"[SupportSphere] New ticket {TicketNumber}\",\"sendEmailBody\":\"A new ticket has been created in SupportSphere.\\n\\nTicket: {TicketNumber}\\nTitle: {Title}\\nPriority: {Priority}\\nStatus: {Status}\\nDescription:\\n{Description}\\n\\nPlease review it in the dashboard.\"}";
        const string legacyAdminTicketAlertRuleActionJson = "{\"sendEmailSubject\":\"[SupportSphere] New ticket {TicketNumber}\",\"sendEmailBody\":\"A new ticket was created.\\nTitle: {Title}\\nPriority: {Priority}\\nStatus: {Status}\\nDescription: {Description}\"}";

        var adminAlertRule = await context.AutomationRules
            .FirstOrDefaultAsync(x => x.Name == adminTicketAlertRule, cancellationToken);

        if (adminAlertRule is null)
        {
            var nextPriority = (await context.AutomationRules
                .Select(x => (int?)x.PriorityOrder)
                .MaxAsync(cancellationToken) ?? 0) + 1;

            await context.AutomationRules.AddAsync(new AutomationRule
            {
                Name = adminTicketAlertRule,
                Description = "When a new ticket is created, send an email notification to Admin.",
                Trigger = RuleTriggerType.OnTicketCreated,
                PriorityOrder = nextPriority,
                ConditionJson = "{}",
                ActionJson = adminTicketAlertRuleActionJson,
                IsEnabled = true
            }, cancellationToken);

            await context.SaveChangesAsync(cancellationToken);
        }
        else if (string.Equals(adminAlertRule.ActionJson, legacyAdminTicketAlertRuleActionJson, StringComparison.Ordinal))
        {
            adminAlertRule.ActionJson = adminTicketAlertRuleActionJson;
            adminAlertRule.UpdatedAtUtc = DateTime.UtcNow;
            await context.SaveChangesAsync(cancellationToken);
        }

        if (!await context.CannedResponses.AnyAsync(cancellationToken))
        {
            await context.CannedResponses.AddRangeAsync(
            [
                new CannedResponse
                {
                    Title = "Acknowledgement",
                    Shortcut = "/ack",
                    Body = "Thanks for contacting SupportSphere. We have received your ticket and assigned it to an agent.",
                    CreatedByUserId = Admin.Id,
                    IsShared = true
                },
                new CannedResponse
                {
                    Title = "Password Reset Guidance",
                    Shortcut = "/reset",
                    Body = "Please use the password reset link on the sign-in page. If the issue persists, reply with a screenshot and timestamp.",
                    CreatedByUserId = Admin.Id,
                    IsShared = true
                }
            ], cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        if (!await context.Macros.AnyAsync(cancellationToken))
        {
            await context.Macros.AddAsync(new Macro
            {
                Name = "Close as Solved",
                Description = "Set status to resolved, add solved note and notify Customer",
                JsonActions = "[{\"action\":\"setStatus\",\"value\":\"Resolved\"},{\"action\":\"addComment\",\"value\":\"Issue confirmed solved.\"}]",
                CreatedByUserId = Admin.Id,
                IsShared = true
            }, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        if (!await context.KnowledgeBaseArticles.AnyAsync(cancellationToken))
        {
            var technicalCategory = await context.Categories.FirstAsync(x => x.Name == "Technical", cancellationToken);
            await context.KnowledgeBaseArticles.AddAsync(new KnowledgeBaseArticle
            {
                Title = "How to reset your password",
                Slug = "how-to-reset-password",
                Summary = "Step-by-step account password reset instructions.",
                ContentMarkdown = "# Reset your password\n\n1. Open login page.\n2. Select **Forgot password**.\n3. Check your email and follow the secure link.",
                CategoryId = technicalCategory.Id,
                AuthorUserId = Admin.Id,
                IsPublished = true,
                PublishedAtUtc = DateTime.UtcNow,
                ViewCount = 120,
                HelpfulCount = 97,
                NotHelpfulCount = 8
            }, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        if (!await context.Tickets.AnyAsync(cancellationToken))
        {
            var technicalCategory = await context.Categories.FirstAsync(x => x.Name == "Technical", cancellationToken);
            var seedTicketNumber = await GetNextTicketNumberAsync(context, cancellationToken);
            var ticket = new Ticket
            {
                TicketNumber = seedTicketNumber,
                Title = "Cannot login after password reset",
                Description = "After resetting my password, login still fails with invalid credentials.",
                CategoryId = technicalCategory.Id,
                Priority = TicketPriority.High,
                Status = TicketStatus.Pending,
                Source = TicketSource.ContactForm,
                CustomerId = Customer.Id,
                AssignedAgentId = agent.Id,
                CreatedDateUtc = DateTime.UtcNow.AddHours(-6),
                UpdatedDateUtc = DateTime.UtcNow.AddHours(-2),
                SlaDeadlineUtc = DateTime.UtcNow.AddHours(8)
            };

            ticket.Comments.Add(new TicketComment
            {
                AuthorUserId = Customer.Id,
                AuthorDisplayName = Customer.DisplayName,
                Body = "I still cannot sign in even after changing the password.",
                IsInternal = false,
                CreatedDateUtc = DateTime.UtcNow.AddHours(-6)
            });

            ticket.Comments.Add(new TicketComment
            {
                AuthorUserId = agent.Id,
                AuthorDisplayName = agent.DisplayName,
                Body = "We are reviewing auth logs and will update shortly.",
                IsInternal = false,
                CreatedDateUtc = DateTime.UtcNow.AddHours(-5)
            });

            ticket.History.Add(new TicketHistory
            {
                EventType = "Created",
                NewValue = "Ticket created by Customer via contact form",
                PerformedByUserId = Customer.Id,
                PerformedByDisplayName = Customer.DisplayName,
                OccurredAtUtc = DateTime.UtcNow.AddHours(-6)
            });

            ticket.History.Add(new TicketHistory
            {
                EventType = "Assigned",
                OldValue = "Unassigned",
                NewValue = agent.DisplayName,
                PerformedByUserId = Admin.Id,
                PerformedByDisplayName = Admin.DisplayName,
                OccurredAtUtc = DateTime.UtcNow.AddHours(-5)
            });

            await context.Tickets.AddAsync(ticket, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string displayName,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user != null)
        {
            return user;
        }

        user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            DisplayName = displayName,
            IsActive = true,
            FullName = displayName,
            CreatedAtUtc = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Could not seed user {email}: {string.Join(", ", result.Errors.Select(x => x.Description))}");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return user;
    }

    private static async Task EnsureRoleAsync(UserManager<ApplicationUser> userManager, ApplicationUser user, string role)
    {
        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }
    }

    private static async Task EnsureTicketNumberSequenceAsync(SupportSphereDbContext context, CancellationToken cancellationToken)
    {
        if (!context.Database.IsSqlServer())
        {
            return;
        }

        const string sql = """
IF OBJECT_ID(N'dbo.TicketNumberSequence', N'SO') IS NULL
BEGIN
    DECLARE @start BIGINT;
    SELECT @start = COALESCE(MAX(
        TRY_CONVERT(BIGINT,
            CASE
                WHEN TicketNumber LIKE '#%' THEN SUBSTRING(TicketNumber, 2, LEN(TicketNumber) - 1)
                WHEN TicketNumber NOT LIKE '%[^0-9]%' THEN TicketNumber
                ELSE NULL
            END)
        ), 0) + 1
    FROM Tickets;

    DECLARE @statement NVARCHAR(400);
    SET @statement = N'CREATE SEQUENCE dbo.TicketNumberSequence AS BIGINT START WITH '
        + CAST(@start AS NVARCHAR(30))
        + N' INCREMENT BY 1 MINVALUE 1 NO MAXVALUE CACHE 50;';

    EXEC (@statement);
END
""";

        await context.Database.ExecuteSqlRawAsync(sql, cancellationToken);
    }

    private static async Task EnsureTicketLifecycleColumnsAsync(SupportSphereDbContext context, CancellationToken cancellationToken)
    {
        if (!context.Database.IsSqlServer())
        {
            return;
        }

        const string sql = """
IF COL_LENGTH('Tickets', 'IsArchived') IS NULL
BEGIN
    ALTER TABLE Tickets ADD IsArchived BIT NOT NULL CONSTRAINT DF_Tickets_IsArchived DEFAULT(0);
END

IF COL_LENGTH('Tickets', 'IsSpam') IS NULL
BEGIN
    ALTER TABLE Tickets ADD IsSpam BIT NOT NULL CONSTRAINT DF_Tickets_IsSpam DEFAULT(0);
END

IF COL_LENGTH('Tickets', 'IsDeleted') IS NULL
BEGIN
    ALTER TABLE Tickets ADD IsDeleted BIT NOT NULL CONSTRAINT DF_Tickets_IsDeleted DEFAULT(0);
END

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Tickets_LifecycleStatus' AND object_id = OBJECT_ID('Tickets'))
BEGIN
    CREATE INDEX IX_Tickets_LifecycleStatus ON Tickets(IsArchived, IsSpam, IsDeleted, Status);
END
""";

        await context.Database.ExecuteSqlRawAsync(sql, cancellationToken);
    }

    private static async Task<string> GetNextTicketNumberAsync(SupportSphereDbContext context, CancellationToken cancellationToken)
    {
        long nextValue;

        if (context.Database.IsSqlServer())
        {
            nextValue = await GetNextSequenceValueAsync(context, cancellationToken);
        }
        else
        {
            nextValue = await context.Tickets.LongCountAsync(cancellationToken) + 1;
        }

        return $"#{nextValue:D4}";
    }

    private static async Task<long> GetNextSequenceValueAsync(SupportSphereDbContext context, CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();
        var shouldCloseConnection = connection.State != ConnectionState.Open;

        if (shouldCloseConnection)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT NEXT VALUE FOR [dbo].[TicketNumberSequence]";
            var result = await command.ExecuteScalarAsync(cancellationToken)
                ?? throw new InvalidOperationException("Failed to get next ticket sequence value.");

            return Convert.ToInt64(result);
        }
        finally
        {
            if (shouldCloseConnection)
            {
                await connection.CloseAsync();
            }
        }
    }
}
