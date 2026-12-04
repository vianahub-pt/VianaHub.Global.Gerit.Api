using VianaHub.Global.Gerit.Domain.Entities.Identity;

namespace VianaHub.Global.Gerit.Domain.Interfaces.Identity;

public interface IUserRoleDataRepository
{
    Task<IList<UserRolesEntity>> GetAllAsync(int tenantId, CancellationToken ct);
    Task<UserRolesEntity?> GetByIdAsync(int tenantId, int userId, int roleId, CancellationToken ct);
    Task<IList<UserRolesEntity>> GetByUserAsync(int tenantId, int userId, CancellationToken ct);
    Task<IList<UserRolesEntity>> GetByRoleAsync(int tenantId, int roleId, CancellationToken ct);
    Task<bool> ExistsAsync(int tenantId, int userId, int roleId, CancellationToken ct);
    Task<bool> ExistsForUserAsync(int tenantId, int userId, CancellationToken ct);

    Task<bool> CreateAsync(UserRolesEntity entity, int actorUserId, CancellationToken ct);
    Task<bool> CreateManyAsync(IReadOnlyCollection<UserRolesEntity> entities, int actorUserId, string action, CancellationToken ct);
    Task<UserRoleUpdateOperation> ReplaceRoleAsync(int tenantId, int actorUserId, int userId, int roleId, CancellationToken ct);
    Task<bool> DeleteAsync(int tenantId, int actorUserId, int userId, int roleId, CancellationToken ct);
}

public enum UserRoleUpdateResult
{
    InvalidInput,
    Updated,
    AssociationNotFound,
    UserNotFound,
    RoleNotFound,
    MultipleAssociations
}

public sealed record UserRoleUpdateOperation(UserRoleUpdateResult Result, UserRolesEntity? Association = null);
