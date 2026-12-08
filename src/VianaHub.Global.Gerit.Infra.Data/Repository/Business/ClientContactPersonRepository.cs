using Microsoft.EntityFrameworkCore;
using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Domain.Interfaces.Business;
using VianaHub.Global.Gerit.Domain.ReadModels;
using VianaHub.Global.Gerit.Domain.Tools.Pagination;
using VianaHub.Global.Gerit.Infra.Data.Context;

namespace VianaHub.Global.Gerit.Infra.Data.Repository.Business;

public class ClientContactPersonRepository : IClientContactPersonDataRepository
{
    private readonly GeritDbContext _context;

    public ClientContactPersonRepository(GeritDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<ClientContactPersonsEntity>> GetAllAsync(int clientId, CancellationToken ct)
    {
        return await _context.ClientContactPersons
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.Client)
            .Where(x => x.ClientId == clientId && !x.IsDeleted)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);
    }

    public async Task<ClientContactPersonsEntity?> GetByIdAsync(int clientId, int id, CancellationToken ct)
    {
        return await _context.ClientContactPersons
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.Client)
            .FirstOrDefaultAsync(x => x.ClientId == clientId && x.Id == id && !x.IsDeleted, ct);
    }

    public async Task<ClientContactPersonsEntity?> GetByIdForUpdateAsync(int clientId, int id, CancellationToken ct)
    {
        return await _context.ClientContactPersons
            .AsTracking()
            .AsSplitQuery()
            .Include(x => x.Client)
            .FirstOrDefaultAsync(x => x.ClientId == clientId && x.Id == id && !x.IsDeleted, ct);
    }

    public async Task<ListPage<ClientContactPersonsEntity>> GetPagedAsync(int clientId, PagedFilter filter, CancellationToken ct)
    {
        var query = _context.ClientContactPersons
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.Client)
            .Where(x => x.ClientId == clientId && !x.IsDeleted);

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim().ToLower();
            query = query.Where(x =>
                (x.Name != null && EF.Functions.Like(x.Name, $"%{search}%")) ||
                (x.Email != null && EF.Functions.Like(x.Email, $"%{search}%")));
        }

        if (filter.IsActive.HasValue)
        {
            query = query.Where(x => x.IsActive == filter.IsActive.Value);
        }

        var count = await query.CountAsync(ct);
        var orderedQuery = CreateSort.ApplyOrdering(query, filter);
        var pageNumber = filter.PageNumber ?? 1;
        var pageSize = filter.PageSize ?? Paging.MinPageSize();

        var result = await orderedQuery.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return new ListPage<ClientContactPersonsEntity>
        {
            Items = result,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalItems = count,
            TotalPages = (int)Math.Ceiling((double)count / pageSize)
        };
    }

    public async Task<bool> ExistsActiveByClientAndEmailAsync(int clientId, string? email, int? excludeId, CancellationToken ct)
    {
        return await _context.ClientContactPersons
            .AsNoTracking()
            .AnyAsync(x => x.ClientId == clientId &&
                           x.Email == email &&
                           x.IsActive && !x.IsDeleted &&
                           (!excludeId.HasValue || x.Id != excludeId.Value), ct);
    }

    public async Task<bool> ExistsActivePrimaryAsync(int clientId, int? excludeId, CancellationToken ct)
    {
        return await _context.ClientContactPersons
            .AsNoTracking()
            .AnyAsync(x => x.ClientId == clientId && x.IsPrimary && x.IsActive && !x.IsDeleted &&
                           (!excludeId.HasValue || x.Id != excludeId.Value), ct);
    }

    public async Task<bool> AddAsync(ClientContactPersonsEntity entity, CancellationToken ct)
    {
        await _context.ClientContactPersons
            .AddAsync(entity, ct);

        return await _context.SaveChangesAsync(ct) > 0;
    }

    public async Task<bool> UpdateAsync(ClientContactPersonsEntity entity, CancellationToken ct)
    {
        var entry = _context.Entry(entity);
        if (entry.State == EntityState.Detached)
            throw new InvalidOperationException("Entity must be loaded for update before persistence.");

        return await _context.SaveChangesAsync(ct) > 0;
    }
}
