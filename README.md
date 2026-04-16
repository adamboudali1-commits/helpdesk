# SupportSphere

SupportSphere is a production-grade HelpDesk SaaS web application built with:

- ASP.NET Core 8 MVC
- Entity Framework Core
- SQL Server
- Clean Architecture
- Repository Pattern + Unit Of Work
- ASP.NET Identity + JWT + API key support

## Solution Structure

- `src/SupportSphere.Domain` - core entities and enums
- `src/SupportSphere.Application` - DTOs, contracts, interfaces
- `src/SupportSphere.Infrastructure` - EF Core, repositories, services, seeders
- `src/SupportSphere.Web` - MVC + API presentation layer and SaaS UI
- `database/schema.sql` - SQL Server schema script
- `docs/architecture.md` - architecture diagram
- `docs/tableau-de-bord-pro.md` - advanced dashboard and analytics blueprint

## Quick Start

1. SQL Server is configured for this instance by default:
   - Server: `localhost\\SQLEXPRESS`
   - Database: `SupportSphereDb` (production), `SupportSphereDb.Dev` (development)

   Connection strings are in:
   - `src/SupportSphere.Web/appsettings.json`
   - `src/SupportSphere.Web/appsettings.Development.json`
2. Build solution:

```powershell
dotnet restore SupportSphere.sln
dotnet build SupportSphere.sln
```

3. Run web application:

```powershell
dotnet run --project src/SupportSphere.Web/SupportSphere.Web.csproj
```

## Seeded Accounts

- Admin: `Admin@supportsphere.local`
- agentUser tech : agent@supportsphere.local
- user : `Customer@supportsphere.local`
- Password: `SupportSphere!123`                                      

## Feature Highlights

- Role-based ticket lifecycle and SLA tracking
- Internal notes, history timeline, attachments, and comments
- Rule-based automation engine + scheduled reminders
- AI simulation: categorization, tags, summary, suggested responses
- Knowledge base with markdown, search, ratings, versions, analytics
- Dashboard and reports with Chart.js visualizations
- Multi-channel intake: contact form, live chat simulation, API, email ingestion API
- API keys and webhook subscriptions for integrations





