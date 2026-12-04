using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VianaHub.Global.Gerit.Domain.Entities.Identity;
using VianaHub.Global.Gerit.Domain.Exceptions;
using VianaHub.Global.Gerit.Domain.Interfaces.Identity;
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

    public async Task<bool> CreateAsync(UserRolesEntity entity, CancellationToken ct)
    {
        return await CreateManyAsync([entity], ct);
    }

    public async Task<bool> CreateManyAsync(IReadOnlyCollection<UserRolesEntity> entities, CancellationToken ct)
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
            if (entities.Any(entity => entity.TenantId != tenantId) ||
                await _context.Set<UserEntity>().CountAsync(
                    user => user.TenantId == tenantId && !user.IsDeleted && users.Contains(user.Id), ct) != users.Length ||
                await _context.Set<RoleEntity>().CountAsync(
                    role => role.TenantId == tenantId && role.IsActive && !role.IsDeleted && roles.Contains(role.Id), ct) != roles.Length)
            {
                return false;
            }
            if (await _context.UserRoles.AnyAsync(
                association => association.TenantId == tenantId && users.Contains(association.UserId), ct))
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

    public async Task<UserRoleUpdateOperation> ReplaceRoleAsync(int tenantId, int userId, int roleId, CancellationToken ct)
    {
        UserRolesEntity? association = null;
        try
        {
            await using var transaction = _context.Database.IsRelational() && _context.Database.CurrentTransaction is null
                ? await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct)
                : null;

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

    public async Task<bool> DeleteAsync(int tenantId, int userId, int roleId, CancellationToken ct)
    {
        UserRolesEntity? entity = null;
        try
        {
            await using var transaction = _context.Database.IsRelational() && _context.Database.CurrentTransaction is null
                ? await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct)
                : null;
            entity = await _context.UserRoles.FirstOrDefaultAsync(x => x.TenantId == tenantId &&
                                                                        x.UserId == userId &&
                                                                        x.RoleId == roleId, ct);
            if (entity is null) return false;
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
}
