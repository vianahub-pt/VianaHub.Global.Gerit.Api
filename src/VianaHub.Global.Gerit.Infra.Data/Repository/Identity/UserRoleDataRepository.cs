using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VianaHub.Global.Gerit.Domain.Entities.Identity;
using VianaHub.Global.Gerit.Domain.Exceptions;
using VianaHub.Global.Gerit.Domain.Interfaces.Identity;
using VianaHub.Global.Gerit.Domain.Services.Identity;
using VianaHub.Global.Gerit.Infra.Data.Context;

namespace VianaHub.Global.Gerit.Infra.Data.Repository.Identity;

public class UserRoleDataRepository : IUserRoleDataRepository
{
    private readonly GeritDbContext _context;

    public UserRoleDataRepository(GeritDbContext context)
    {
        _context = context;
    }

    public async Task<IList<UserRolesEntity>> GetAllAsync(int tenantId, CancellationToken ct)
    {
        return await _context.UserRoles
            .AsNoTracking()
            .Include(x => x.Tenant)
            .Include(x => x.User)
            .Include(x => x.Role)
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.UserId)
            .ThenBy(x => x.RoleId)
            .ToListAsync(ct);
    }
    public async Task<UserRolesEntity?> GetByIdAsync(int tenantId, int userId, int roleId, CancellationToken ct)
    {
        return await _context.UserRoles
            .AsNoTracking()
            .Include(x => x.Tenant)
            .Include(x => x.User)
            .Include(x => x.Role)
            .FirstOrDefaultAsync(x => x.TenantId == tenantId &&
                                      x.UserId == userId &&
                                      x.RoleId == roleId, ct);
    }
    public async Task<IList<UserRolesEntity>> GetByUserAsync(int tenantId, int userId, CancellationToken ct)
    {
        return await _context.UserRoles
            .AsNoTracking()
            .Include(x => x.Tenant)
            .Include(x => x.User)
            .Include(x => x.Role)
            .Where(x => x.TenantId == tenantId && x.UserId == userId)
            .OrderBy(x => x.RoleId)
            .ToListAsync(ct);
    }
    public async Task<IList<UserRolesEntity>> GetByRoleAsync(int tenantId, int roleId, CancellationToken ct)
    {
        return await _context.UserRoles
            .AsNoTracking()
            .Include(x => x.Tenant)
            .Include(x => x.User)
            .Include(x => x.Role)
            .Where(x => x.TenantId == tenantId && x.RoleId == roleId)
            .OrderBy(x => x.UserId)
            .ToListAsync(ct);
    }
    public async Task<bool> ExistsAsync(int tenantId, int userId, int roleId, CancellationToken ct)
    {
        return await _context.UserRoles.AnyAsync(x => x.TenantId == tenantId && x.UserId == userId && x.RoleId == roleId, ct);
    }

    public Task<bool> ExistsForUserAsync(int tenantId, int userId, CancellationToken ct) =>
        _context.UserRoles.AnyAsync(x => x.TenantId == tenantId && x.UserId == userId, ct);

    public async Task<bool> CreateAsync(UserRolesEntity entity, int actorUserId, CancellationToken ct)
    {
        return await CreateManyAsync([entity], actorUserId, "Create", ct);
    }

    public async Task<bool> CreateManyAsync(IReadOnlyCollection<UserRolesEntity> entities, int actorUserId, string action, CancellationToken ct)
    {
        if (entities.Count == 0)
            return false;

        try
        {
            await using var transaction = _context.Database.IsRelational() &&
                _context.Database.CurrentTransaction is null
                ? await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct)
                : null;
            var tenantId = entities.First().TenantId;
            var users = entities.Select(entity => entity.UserId).Distinct().ToArray();
            var roles = entities.Select(entity => entity.RoleId).Distinct().ToArray();
            if (users.Length != entities.Count)
                throw new UserRoleConflictException();
            var actor = await LoadActorAuthorizationAsync(tenantId, actorUserId, action, ct);
            foreach (var entity in entities)
            {
                var target = await LoadTargetAuthorizationAsync(tenantId, entity.UserId, ct);
                var destinationRole = await LoadRoleNameAsync(tenantId, entity.RoleId, ct);
                EnsureAssignmentAllowed(actor, entity.UserId, target.RoleName, destinationRole);
                await EnsureLastAdministratorIsPreserved(tenantId, target, destinationRole, ct);
            }
            if (entities.Any(entity => entity.TenantId != tenantId) ||
                await _context.Set<UserEntity>().CountAsync(
                    user => user.TenantId == tenantId && !user.IsDeleted && Enumerable.Contains(users, user.Id), ct) != users.Length ||
                await _context.Set<RoleEntity>().CountAsync(
                    role => role.TenantId == tenantId && role.IsActive && !role.IsDeleted && Enumerable.Contains(roles, role.Id), ct) != roles.Length)
            {
                return false;
            }
            if (await _context.UserRoles.AnyAsync(
                association => association.TenantId == tenantId && Enumerable.Contains(users, association.UserId), ct))
                throw new UserRoleConflictException();

            _context.UserRoles.AddRange(entities);
            var saved = await _context.SaveChangesAsync(ct);
            if (transaction is not null)
                await transaction.CommitAsync(ct);
            return saved > 0;
        }
        catch (UserRoleConflictException)
        {
            Detach(entities);
            throw;
        }
        catch (Exception exception) when (IsUserRoleUniqueConflict(exception))
        {
            Detach(entities);
            throw new UserRoleConflictException(exception);
        }
        catch (Exception exception) when (IsDeadlock(exception))
        {
            Detach(entities);
            throw new UserRoleConcurrencyException(exception);
        }
        catch
        {
            Detach(entities);
            throw;
        }
    }

    public async Task<UserRoleUpdateOperation> ReplaceRoleAsync(int tenantId, int actorUserId, int userId, int roleId, CancellationToken ct)
    {
        UserRolesEntity? association = null;
        try
        {
            await using var transaction = _context.Database.IsRelational() && _context.Database.CurrentTransaction is null
                ? await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct)
                : null;

            var actor = await LoadActorAuthorizationAsync(tenantId, actorUserId, "Update", ct);

            var userExists = await _context.Set<UserEntity>().AnyAsync(
                user => user.Id == userId && user.TenantId == tenantId && !user.IsDeleted, ct);
            if (!userExists)
                return new(UserRoleUpdateResult.UserNotFound);

            var role = await _context.Set<RoleEntity>().SingleOrDefaultAsync(
                item => item.Id == roleId && item.TenantId == tenantId && item.IsActive && !item.IsDeleted, ct);
            if (role is null)
                return new(UserRoleUpdateResult.RoleNotFound);

            var associations = await _context.UserRoles
                .Include(item => item.User)
                .Include(item => item.Role)
                .Where(item => item.TenantId == tenantId && item.UserId == userId)
                .Take(2)
                .ToListAsync(ct);

            if (associations.Count == 0)
                return new(UserRoleUpdateResult.AssociationNotFound);
            if (associations.Count > 1)
                return new(UserRoleUpdateResult.MultipleAssociations);

            association = associations[0];
            var target = new UserRoleTargetAuthorization(association.UserId, association.User?.IsActive == true && association.User.IsDeleted == false, association.Role?.Name);
            EnsureAssignmentAllowed(actor, userId, target.RoleName, role.Name);
            await EnsureLastAdministratorIsPreserved(tenantId, target, role.Name, ct);
            if (association.RoleId == roleId)
            {
                if (transaction is not null)
                    await transaction.CommitAsync(ct);
                return new(UserRoleUpdateResult.Updated, association);
            }

            association.ReplaceRole(role);
            await _context.SaveChangesAsync(ct);
            if (transaction is not null)
                await transaction.CommitAsync(ct);
            return new(UserRoleUpdateResult.Updated, association);
        }
        catch (Exception exception) when (IsUserRoleUniqueConflict(exception))
        {
            Detach(association);
            throw new UserRoleConflictException(exception);
        }
        catch (Exception exception) when (IsDeadlock(exception))
        {
            Detach(association);
            throw new UserRoleConcurrencyException(exception);
        }
        catch
        {
            Detach(association);
            throw;
        }
    }

    private void Detach(IEnumerable<UserRolesEntity> entities)
    {
        foreach (var entity in entities)
            _context.Entry(entity).State = EntityState.Detached;
    }

    private void Detach(UserRolesEntity? entity)
    {
        if (entity is not null)
            _context.Entry(entity).State = EntityState.Detached;
    }

    private static bool IsUserRoleUniqueConflict(Exception exception)
    {
        var sqlException = FindSqlException(exception);
        return sqlException is { Number: 2601 or 2627 } &&
               sqlException.Message.Contains("'UQ_UserRoles'", StringComparison.Ordinal);
    }

    private static bool IsDeadlock(Exception exception) => FindSqlException(exception) is { Number: 1205 };

    private static SqlException? FindSqlException(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlException)
                return sqlException;
        }

        return null;
    }

    public async Task<bool> DeleteAsync(int tenantId, int actorUserId, int userId, int roleId, CancellationToken ct)
    {
        UserRolesEntity? entity = null;
        try
        {
            await using var transaction = _context.Database.IsRelational() && _context.Database.CurrentTransaction is null
                ? await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct)
                : null;
            var actor = await LoadActorAuthorizationAsync(tenantId, actorUserId, "Delete", ct);
            entity = await _context.UserRoles.FirstOrDefaultAsync(x => x.TenantId == tenantId &&
                                                                        x.UserId == userId &&
                                                                        x.RoleId == roleId, ct);
            if (entity is null) return false;
            var target = await LoadTargetAuthorizationAsync(tenantId, userId, ct);
            EnsureAssignmentAllowed(actor, userId, target.RoleName, null);
            await EnsureLastAdministratorIsPreserved(tenantId, target, null, ct);
            _context.UserRoles.Remove(entity);
            var deleted = await _context.SaveChangesAsync(ct) > 0;
            if (deleted && transaction is not null)
                await transaction.CommitAsync(ct);
            return deleted;
        }
        catch (Exception exception) when (exception is DbUpdateConcurrencyException || IsDeadlock(exception))
        {
            Detach(entity);
            throw new UserRoleConcurrencyException(exception);
        }
        catch
        {
            Detach(entity);
            throw;
        }
    }

    private async Task<UserRoleActorAuthorization> LoadActorAuthorizationAsync(int tenantId, int actorUserId, string action, CancellationToken ct)
    {
        var actorUser = await _context.Users.SingleOrDefaultAsync(
            user => user.Id == actorUserId && user.TenantId == tenantId && user.IsActive && !user.IsDeleted, ct);
        var assignments = await _context.UserRoles
            .Include(item => item.Role)
            .Where(item => item.TenantId == tenantId && item.UserId == actorUserId &&
                           item.Role != null && item.Role.TenantId == tenantId && item.Role.IsActive && !item.Role.IsDeleted)
            .Take(2)
            .ToListAsync(ct);

        if (actorUser is null || assignments.Count != 1 || assignments[0].Role is not { IsActive: true, IsDeleted: false } actorRole)
            throw new UserRoleAuthorizationException();

        var hasPermission = await _context.RolePermissions.AnyAsync(permission =>
            permission.TenantId == tenantId && permission.RoleId == actorRole.Id &&
            permission.Resource != null && permission.Resource.IsActive && !permission.Resource.IsDeleted && permission.Resource.Name == "UserRoles" &&
            permission.Action != null && permission.Action.IsActive && !permission.Action.IsDeleted && permission.Action.Name == action, ct);

        return new UserRoleActorAuthorization(actorUserId, actorRole.Name, hasPermission);
    }

    private async Task<UserRoleTargetAuthorization> LoadTargetAuthorizationAsync(int tenantId, int targetUserId, CancellationToken ct)
    {
        var targetUser = await _context.Users.SingleOrDefaultAsync(
            user => user.Id == targetUserId && user.TenantId == tenantId && !user.IsDeleted, ct);
        if (targetUser is null)
            throw new UserRoleAuthorizationException();

        var assignments = await _context.UserRoles
            .Include(item => item.Role)
            .Where(item => item.TenantId == tenantId && item.UserId == targetUserId &&
                           item.Role != null && item.Role.TenantId == tenantId)
            .Take(2)
            .ToListAsync(ct);

        if (assignments.Count > 1)
            throw new UserRoleAuthorizationException();

        return new UserRoleTargetAuthorization(
            targetUserId,
            targetUser.IsActive && !targetUser.IsDeleted,
            assignments.SingleOrDefault()?.Role?.Name);
    }

    private async Task<string?> LoadRoleNameAsync(int tenantId, int roleId, CancellationToken ct)
    {
        return await _context.Roles
            .Where(role => role.Id == roleId && role.TenantId == tenantId && role.IsActive && !role.IsDeleted)
            .Select(role => role.Name)
            .SingleOrDefaultAsync(ct);
    }

    private static void EnsureAssignmentAllowed(
        UserRoleActorAuthorization actor,
        int targetUserId,
        string? targetRoleName,
        string? destinationRoleName)
    {
        if (!UserRoleAuthorizationPolicy.CanManage(
                actor.UserId,
                targetUserId,
                actor.RoleName,
                targetRoleName,
                destinationRoleName,
                actor.HasPermission))
            throw new UserRoleAuthorizationException();
    }

    private async Task EnsureLastAdministratorIsPreserved(int tenantId, UserRoleTargetAuthorization target, string? destinationRoleName, CancellationToken ct)
    {
        var removesActiveAdministrator = target.IsActive &&
            string.Equals(target.RoleName, "Admin", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(destinationRoleName, "Admin", StringComparison.OrdinalIgnoreCase);
        if (!removesActiveAdministrator)
            return;

        var activeAdministrators = await _context.UserRoles.CountAsync(association =>
            association.TenantId == tenantId &&
            association.Role != null && association.Role.Name == "Admin" && association.Role.IsActive && !association.Role.IsDeleted &&
            association.User != null && association.User.IsActive && !association.User.IsDeleted, ct);
        if (activeAdministrators <= 1)
            throw new UserRoleAuthorizationException();
    }

    private sealed record UserRoleActorAuthorization(int UserId, string RoleName, bool HasPermission);
    private sealed record UserRoleTargetAuthorization(int UserId, bool IsActive, string? RoleName);
}
