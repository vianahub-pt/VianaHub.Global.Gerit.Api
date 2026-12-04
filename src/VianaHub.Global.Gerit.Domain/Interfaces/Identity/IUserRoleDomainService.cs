using VianaHub.Global.Gerit.Domain.Entities.Identity;

namespace VianaHub.Global.Gerit.Domain.Interfaces.Identity;

public interface IUserRoleDomainService
{
    Task<IList<UserRolesEntity>> GetAllAsync(int tenantId, CancellationToken ct);
    Task<UserRolesEntity?> GetByIdAsync(int tenantId, int userId, int roleId, CancellationToken ct);
    Task<IList<UserRolesEntity>> GetByUserAsync(int tenantId, int userId, CancellationToken ct);
    Task<IList<UserRolesEntity>> GetByRoleAsync(int tenantId, int roleId, CancellationToken ct);
    Task<bool> ExistsAsync(int tenantId, int userId, int roleId, CancellationToken ct);
    Task<bool> ExistsForUserAsync(int tenantId, int userId, CancellationToken ct);

    Task<bool> CreateAsync(UserRolesEntity entity, int actorUserId, CancellationToken ct);
    Task<bool> CreateManyAsync(IReadOnlyCollection<UserRolesEntity> entities, int actorUserId, CancellationToken ct);
    Task<UserRoleUpdateOperation> ReplaceRoleAsync(int tenantId, int actorUserId, int userId, int roleId, CancellationToken ct);
    Task<bool> DeleteAsync(int tenantId, int actorUserId, int userId, int roleId, CancellationToken ct);
}
