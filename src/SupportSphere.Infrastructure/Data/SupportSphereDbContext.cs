using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SupportSphere.Domain.Entities;
using SupportSphere.Domain.Enums;
using SupportSphere.Infrastructure.Identity;

namespace SupportSphere.Infrastructure.Data;

public class SupportSphereDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    public SupportSphereDbContext(DbContextOptions<SupportSphereDbContext> options)
        : base(options)
    {
    }

    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<TicketAttachment> TicketAttachments => Set<TicketAttachment>();
    public DbSet<TicketHistory> TicketHistory => Set<TicketHistory>();
    public DbSet<AutomationRule> AutomationRules => Set<AutomationRule>();
    public DbSet<KnowledgeBaseArticle> KnowledgeBaseArticles => Set<KnowledgeBaseArticle>();
    public DbSet<KnowledgeBaseArticleVersion> KnowledgeBaseArticleVersions => Set<KnowledgeBaseArticleVersion>();
    public DbSet<KnowledgeBaseArticleRating> KnowledgeBaseArticleRatings => Set<KnowledgeBaseArticleRating>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<WebhookSubscription> WebhookSubscriptions => Set<WebhookSubscription>();
    public DbSet<CannedResponse> CannedResponses => Set<CannedResponse>();
    public DbSet<Macro> Macros => Set<Macro>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>().ToTable("Users");
        builder.Entity<ApplicationRole>().ToTable("Roles");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");

        builder.Entity<Ticket>(entity =>
        {
            entity.ToTable("Tickets");
            entity.Property(x => x.Priority).HasConversion<int>();
            entity.Property(x => x.Status).HasConversion<int>();
            entity.Property(x => x.Source).HasConversion<int>();
            entity.Property(x => x.IsArchived).HasDefaultValue(false);
            entity.Property(x => x.IsSpam).HasDefaultValue(false);
            entity.Property(x => x.IsDeleted).HasDefaultValue(false);
            entity.HasIndex(x => x.TicketNumber).IsUnique();
            entity.HasIndex(x => new { x.Status, x.Priority, x.CreatedDateUtc });
            entity.HasIndex(x => new { x.IsArchived, x.IsSpam, x.IsDeleted, x.Status });
            entity.HasIndex(x => x.AssignedAgentId);
            entity.HasIndex(x => x.CustomerId);
            entity.HasIndex(x => x.SlaDeadlineUtc);
            entity.HasOne(x => x.Category)
                .WithMany(x => x.Tickets)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TicketComment>(entity =>
        {
            entity.ToTable("TicketComments");
            entity.HasIndex(x => new { x.TicketId, x.CreatedDateUtc });
            entity.HasOne(x => x.Ticket)
                .WithMany(x => x.Comments)
                .HasForeignKey(x => x.TicketId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TicketAttachment>(entity =>
        {
            entity.ToTable("TicketAttachments");
            entity.HasIndex(x => x.TicketId);
            entity.HasOne(x => x.Ticket)
                .WithMany(x => x.Attachments)
                .HasForeignKey(x => x.TicketId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TicketHistory>(entity =>
        {
            entity.ToTable("TicketHistory");
            entity.HasIndex(x => new { x.TicketId, x.OccurredAtUtc });
            entity.HasOne(x => x.Ticket)
                .WithMany(x => x.History)
                .HasForeignKey(x => x.TicketId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TicketTag>(entity =>
        {
            entity.ToTable("TicketTags");
            entity.HasKey(x => new { x.TicketId, x.TagId });
            entity.HasOne(x => x.Ticket)
                .WithMany(x => x.TicketTags)
                .HasForeignKey(x => x.TicketId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Tag)
                .WithMany(x => x.TicketTags)
                .HasForeignKey(x => x.TagId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories");
            entity.HasIndex(x => x.Name).IsUnique();
        });

        builder.Entity<Tag>(entity =>
        {
            entity.ToTable("Tags");
            entity.HasIndex(x => x.Name).IsUnique();
        });

        builder.Entity<AutomationRule>(entity =>
        {
            entity.ToTable("AutomationRules");
            entity.Property(x => x.Trigger).HasConversion<int>();
            entity.HasIndex(x => new { x.Trigger, x.IsEnabled, x.PriorityOrder });
        });

        builder.Entity<KnowledgeBaseArticle>(entity =>
        {
            entity.ToTable("KnowledgeBaseArticles");
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasIndex(x => new { x.IsPublished, x.PublishedAtUtc });
            entity.HasOne(x => x.Category)
                .WithMany(x => x.KnowledgeBaseArticles)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<KnowledgeBaseArticleVersion>(entity =>
        {
            entity.ToTable("KnowledgeBaseArticleVersions");
            entity.HasIndex(x => new { x.ArticleId, x.VersionNumber }).IsUnique();
            entity.HasOne(x => x.Article)
                .WithMany(x => x.Versions)
                .HasForeignKey(x => x.ArticleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<KnowledgeBaseArticleRating>(entity =>
        {
            entity.ToTable("KnowledgeBaseArticleRatings");
            entity.HasIndex(x => new { x.ArticleId, x.UserId }).IsUnique();
            entity.HasOne(x => x.Article)
                .WithMany(x => x.Ratings)
                .HasForeignKey(x => x.ArticleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<KnowledgeBaseArticleTag>(entity =>
        {
            entity.ToTable("KnowledgeBaseArticleTags");
            entity.HasKey(x => new { x.ArticleId, x.TagId });
            entity.HasOne(x => x.Article)
                .WithMany(x => x.ArticleTags)
                .HasForeignKey(x => x.ArticleId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Tag)
                .WithMany(x => x.KnowledgeBaseArticleTags)
                .HasForeignKey(x => x.TagId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Notification>(entity =>
        {
            entity.ToTable("Notifications");
            entity.Property(x => x.Channel).HasConversion<int>();
            entity.HasIndex(x => new { x.RecipientUserId, x.IsRead, x.CreatedAtUtc });
        });

        builder.Entity<ActivityLog>(entity =>
        {
            entity.ToTable("ActivityLogs");
            entity.HasIndex(x => new { x.Action, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.EntityType, x.EntityId });
        });

        builder.Entity<ApiKey>(entity =>
        {
            entity.ToTable("ApiKeys");
            entity.HasIndex(x => x.HashedKey).IsUnique();
            entity.HasIndex(x => new { x.IsRevoked, x.ExpiresAtUtc });
        });

        builder.Entity<WebhookSubscription>(entity =>
        {
            entity.ToTable("WebhookSubscriptions");
            entity.HasIndex(x => new { x.EventName, x.IsActive });
        });

        builder.Entity<Macro>(entity =>
        {
            entity.ToTable("Macros");
            entity.HasIndex(x => x.Name);
        });

        builder.Entity<CannedResponse>(entity =>
        {
            entity.ToTable("CannedResponses");
            entity.HasIndex(x => x.Shortcut).IsUnique();
        });
    }
}
