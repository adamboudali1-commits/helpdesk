using SupportSphere.Application.Abstractions.Persistence;
using SupportSphere.Domain.Entities;
using SupportSphere.Infrastructure.Data;

namespace SupportSphere.Infrastructure.Repositories;

public class ActivityLogRepository : GenericRepository<ActivityLog>, IActivityLogRepository
{
    public ActivityLogRepository(SupportSphereDbContext context)
        : base(context)
    {
    }
}
