using SupportSphere.Application.Common;
using SupportSphere.Application.DTOs.Users;

namespace SupportSphere.Application.Abstractions.Services;

public interface IUserService
{
    Task<PagedResult<UserDto>> GetUsersAsync(UserListFilter filter, CancellationToken cancellationToken = default);
    Task<UserDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<UserDto> CreateUserAsync(CreateUserRequest request, Guid performedByUserId, CancellationToken cancellationToken = default);
    Task<UserDto> UpdateUserAsync(Guid userId, UpdateUserRequest request, Guid performedByUserId, CancellationToken cancellationToken = default);
    Task DeactivateUserAsync(Guid userId, Guid performedByUserId, CancellationToken cancellationToken = default);
    Task AssignRoleAsync(Guid userId, string role, Guid performedByUserId, CancellationToken cancellationToken = default);
    Task SoftDeleteUserAsync(Guid userId, Guid performedByUserId, CancellationToken cancellationToken = default);
}
