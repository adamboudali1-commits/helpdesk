/* SupportSphere SQL Server schema - production-oriented baseline */

IF OBJECT_ID(N'dbo.TicketNumberSequence', N'SO') IS NULL
BEGIN
    CREATE SEQUENCE dbo.TicketNumberSequence
        AS BIGINT
        START WITH 1
        INCREMENT BY 1
        MINVALUE 1
        NO MAXVALUE
        CACHE 50;
END;
GO

CREATE TABLE Categories (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    Name NVARCHAR(120) NOT NULL,
    Description NVARCHAR(500) NULL,
    ColorHex NVARCHAR(16) NOT NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL
);
GO

CREATE TABLE Tags (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    Name NVARCHAR(60) NOT NULL,
    IsSystemTag BIT NOT NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL
);
GO

CREATE UNIQUE INDEX IX_Tags_Name ON Tags(Name);
GO

CREATE TABLE Roles (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    Name NVARCHAR(256) NULL,
    NormalizedName NVARCHAR(256) NULL,
    ConcurrencyStamp NVARCHAR(MAX) NULL
);
GO

CREATE TABLE Users (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    FullName NVARCHAR(MAX) NULL,
    DisplayName NVARCHAR(MAX) NOT NULL,
    IsActive BIT NOT NULL,
    IsDeleted BIT NOT NULL CONSTRAINT DF_Users_IsDeleted DEFAULT(0),
    UserName NVARCHAR(256) NULL,
    NormalizedUserName NVARCHAR(256) NULL,
    Email NVARCHAR(256) NULL,
    NormalizedEmail NVARCHAR(256) NULL,
    EmailConfirmed BIT NOT NULL,
    PasswordHash NVARCHAR(MAX) NULL,
    SecurityStamp NVARCHAR(MAX) NULL,
    ConcurrencyStamp NVARCHAR(MAX) NULL,
    PhoneNumber NVARCHAR(MAX) NULL,
    PhoneNumberConfirmed BIT NOT NULL,
    TwoFactorEnabled BIT NOT NULL,
    LockoutEnd DATETIMEOFFSET NULL,
    LockoutEnabled BIT NOT NULL,
    AccessFailedCount INT NOT NULL,
    CreatedAtUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);
GO

CREATE TABLE Tickets (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    TicketNumber NVARCHAR(32) NOT NULL,
    Title NVARCHAR(200) NOT NULL,
    Description NVARCHAR(MAX) NOT NULL,
    CategoryId UNIQUEIDENTIFIER NOT NULL,
    Priority INT NOT NULL,
    Status INT NOT NULL,
    Source INT NOT NULL,
    CreatedDateUtc DATETIME2 NOT NULL,
    UpdatedDateUtc DATETIME2 NULL,
    FirstResponseAtUtc DATETIME2 NULL,
    ResolvedAtUtc DATETIME2 NULL,
    SlaDeadlineUtc DATETIME2 NULL,
    IsArchived BIT NOT NULL CONSTRAINT DF_Tickets_IsArchived DEFAULT(0),
    IsSpam BIT NOT NULL CONSTRAINT DF_Tickets_IsSpam DEFAULT(0),
    IsDeleted BIT NOT NULL CONSTRAINT DF_Tickets_IsDeleted DEFAULT(0),
    AssignedAgentId UNIQUEIDENTIFIER NULL,
    CustomerId UNIQUEIDENTIFIER NOT NULL,
    ExternalChannelReference NVARCHAR(120) NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL,
    CONSTRAINT FK_Tickets_Categories FOREIGN KEY (CategoryId) REFERENCES Categories(Id),
    CONSTRAINT FK_Tickets_AssignedAgent FOREIGN KEY (AssignedAgentId) REFERENCES Users(Id),
    CONSTRAINT FK_Tickets_Customer FOREIGN KEY (CustomerId) REFERENCES Users(Id)
);
GO

CREATE INDEX IX_Tickets_LifecycleStatus ON Tickets(IsArchived, IsSpam, IsDeleted, Status);
GO

CREATE TABLE TicketComments (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    TicketId UNIQUEIDENTIFIER NOT NULL,
    AuthorUserId UNIQUEIDENTIFIER NOT NULL,
    AuthorDisplayName NVARCHAR(160) NOT NULL,
    Body NVARCHAR(MAX) NOT NULL,
    IsInternal BIT NOT NULL,
    CreatedDateUtc DATETIME2 NOT NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL,
    CONSTRAINT FK_TicketComments_Tickets FOREIGN KEY (TicketId) REFERENCES Tickets(Id)
);
GO

CREATE TABLE TicketAttachments (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    TicketId UNIQUEIDENTIFIER NOT NULL,
    FileName NVARCHAR(260) NOT NULL,
    StoredFileName NVARCHAR(260) NOT NULL,
    ContentType NVARCHAR(120) NOT NULL,
    FileSizeBytes BIGINT NOT NULL,
    UploadedByUserId UNIQUEIDENTIFIER NOT NULL,
    UploadedAtUtc DATETIME2 NOT NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL,
    CONSTRAINT FK_TicketAttachments_Tickets FOREIGN KEY (TicketId) REFERENCES Tickets(Id)
);
GO

CREATE TABLE TicketHistory (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    TicketId UNIQUEIDENTIFIER NOT NULL,
    EventType NVARCHAR(80) NOT NULL,
    OldValue NVARCHAR(4000) NULL,
    NewValue NVARCHAR(4000) NULL,
    PerformedByUserId UNIQUEIDENTIFIER NOT NULL,
    PerformedByDisplayName NVARCHAR(160) NOT NULL,
    OccurredAtUtc DATETIME2 NOT NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL,
    CONSTRAINT FK_TicketHistory_Tickets FOREIGN KEY (TicketId) REFERENCES Tickets(Id)
);
GO

CREATE TABLE TicketTags (
    TicketId UNIQUEIDENTIFIER NOT NULL,
    TagId UNIQUEIDENTIFIER NOT NULL,
    PRIMARY KEY (TicketId, TagId),
    CONSTRAINT FK_TicketTags_Tickets FOREIGN KEY (TicketId) REFERENCES Tickets(Id),
    CONSTRAINT FK_TicketTags_Tags FOREIGN KEY (TagId) REFERENCES Tags(Id)
);
GO

CREATE INDEX IX_TicketTags_TagId ON TicketTags(TagId);
GO

CREATE TABLE AutomationRules (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    Name NVARCHAR(150) NOT NULL,
    Description NVARCHAR(800) NULL,
    Trigger INT NOT NULL,
    IsEnabled BIT NOT NULL,
    ConditionJson NVARCHAR(4000) NOT NULL,
    ActionJson NVARCHAR(4000) NOT NULL,
    PriorityOrder INT NOT NULL,
    LastRunAtUtc DATETIME2 NULL,
    ExecutionCount INT NOT NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL
);
GO

CREATE TABLE KnowledgeBaseArticles (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    Title NVARCHAR(200) NOT NULL,
    Slug NVARCHAR(220) NOT NULL,
    Summary NVARCHAR(1000) NULL,
    ContentMarkdown NVARCHAR(MAX) NOT NULL,
    CategoryId UNIQUEIDENTIFIER NOT NULL,
    AuthorUserId UNIQUEIDENTIFIER NOT NULL,
    IsPublished BIT NOT NULL,
    PublishedAtUtc DATETIME2 NULL,
    ViewCount INT NOT NULL,
    HelpfulCount INT NOT NULL,
    NotHelpfulCount INT NOT NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL,
    CONSTRAINT FK_KBArticles_Categories FOREIGN KEY (CategoryId) REFERENCES Categories(Id),
    CONSTRAINT FK_KBArticles_Users FOREIGN KEY (AuthorUserId) REFERENCES Users(Id)
);
GO

CREATE TABLE KnowledgeBaseArticleVersions (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    ArticleId UNIQUEIDENTIFIER NOT NULL,
    VersionNumber INT NOT NULL,
    ContentMarkdown NVARCHAR(MAX) NOT NULL,
    EditedByUserId UNIQUEIDENTIFIER NOT NULL,
    EditedAtUtc DATETIME2 NOT NULL,
    ChangeSummary NVARCHAR(500) NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL,
    CONSTRAINT FK_KBVersions_Articles FOREIGN KEY (ArticleId) REFERENCES KnowledgeBaseArticles(Id)
);
GO

CREATE TABLE Notifications (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    RecipientUserId UNIQUEIDENTIFIER NOT NULL,
    Title NVARCHAR(200) NOT NULL,
    Body NVARCHAR(2000) NOT NULL,
    Url NVARCHAR(400) NULL,
    Channel INT NOT NULL,
    IsRead BIT NOT NULL,
    ReadAtUtc DATETIME2 NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL,
    CONSTRAINT FK_Notifications_Users FOREIGN KEY (RecipientUserId) REFERENCES Users(Id)
);
GO

CREATE TABLE ActivityLogs (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    UserId UNIQUEIDENTIFIER NULL,
    UserDisplayName NVARCHAR(160) NULL,
    Action NVARCHAR(120) NOT NULL,
    EntityType NVARCHAR(120) NOT NULL,
    EntityId UNIQUEIDENTIFIER NULL,
    MetadataJson NVARCHAR(4000) NULL,
    IpAddress NVARCHAR(80) NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL
);
GO

CREATE TABLE ApiKeys (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    Name NVARCHAR(120) NOT NULL,
    HashedKey NVARCHAR(256) NOT NULL,
    ScopesCsv NVARCHAR(250) NOT NULL,
    ExpiresAtUtc DATETIME2 NULL,
    IsRevoked BIT NOT NULL,
    LastUsedAtUtc DATETIME2 NULL,
    CreatedByUserId UNIQUEIDENTIFIER NOT NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL,
    CONSTRAINT FK_ApiKeys_Users FOREIGN KEY (CreatedByUserId) REFERENCES Users(Id)
);
GO

CREATE TABLE WebhookSubscriptions (
    Id UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    Name NVARCHAR(150) NOT NULL,
    TargetUrl NVARCHAR(400) NOT NULL,
    EventName NVARCHAR(200) NOT NULL,
    Secret NVARCHAR(180) NOT NULL,
    IsActive BIT NOT NULL,
    LastDeliveryAtUtc DATETIME2 NULL,
    CreatedAtUtc DATETIME2 NOT NULL,
    UpdatedAtUtc DATETIME2 NULL
);
GO

/* Core indexes */
CREATE UNIQUE INDEX UX_Categories_Name ON Categories(Name);
CREATE UNIQUE INDEX UX_Tags_Name ON Tags(Name);
CREATE UNIQUE INDEX UX_Tickets_TicketNumber ON Tickets(TicketNumber);
CREATE INDEX IX_Tickets_Status_Priority_Created ON Tickets(Status, Priority, CreatedDateUtc);
CREATE INDEX IX_Tickets_AssignedAgent ON Tickets(AssignedAgentId);
CREATE INDEX IX_Tickets_Customer ON Tickets(CustomerId);
CREATE INDEX IX_Tickets_SlaDeadline ON Tickets(SlaDeadlineUtc);
CREATE INDEX IX_TicketComments_Ticket_Created ON TicketComments(TicketId, CreatedDateUtc);
CREATE INDEX IX_TicketAttachments_TicketId ON TicketAttachments(TicketId);
CREATE INDEX IX_TicketHistory_Ticket_Occurred ON TicketHistory(TicketId, OccurredAtUtc);
CREATE INDEX IX_AutomationRules_Trigger_Enabled_Order ON AutomationRules(Trigger, IsEnabled, PriorityOrder);
CREATE UNIQUE INDEX UX_KBArticles_Slug ON KnowledgeBaseArticles(Slug);
CREATE INDEX IX_KBArticles_Published ON KnowledgeBaseArticles(IsPublished, PublishedAtUtc);
CREATE UNIQUE INDEX UX_KBVersions_Article_Version ON KnowledgeBaseArticleVersions(ArticleId, VersionNumber);
CREATE INDEX IX_Notifications_User_Read_Created ON Notifications(RecipientUserId, IsRead, CreatedAtUtc);
CREATE INDEX IX_ActivityLogs_Action_Created ON ActivityLogs(Action, CreatedAtUtc);
CREATE INDEX IX_ActivityLogs_Entity ON ActivityLogs(EntityType, EntityId);
CREATE UNIQUE INDEX UX_ApiKeys_HashedKey ON ApiKeys(HashedKey);
CREATE INDEX IX_ApiKeys_Revoked_Expires ON ApiKeys(IsRevoked, ExpiresAtUtc);
CREATE INDEX IX_Webhooks_Event_Active ON WebhookSubscriptions(EventName, IsActive);
GO
