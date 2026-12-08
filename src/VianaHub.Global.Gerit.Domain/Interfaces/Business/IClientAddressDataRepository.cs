using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Domain.ReadModels;
using VianaHub.Global.Gerit.Domain.Tools.Pagination;

namespace VianaHub.Global.Gerit.Domain.Interfaces.Business;

/// <summary>
/// Interface de reposit�rio para ClientAddress
/// </summary>
public interface IClientAddressDataRepository
{
    Task<ClientAddressesEntity?> GetByIdAsync(int clientId, int id, CancellationToken ct);
    Task<ClientAddressesEntity?> GetByIdForUpdateAsync(int clientId, int id, CancellationToken ct);
    Task<IEnumerable<ClientAddressesEntity>> GetAllAsync(int clientId, CancellationToken ct);
    Task<ListPage<ClientAddressesEntity>> GetPagedAsync(int clientId, PagedFilter request, CancellationToken ct);
    Task<bool> ExistsByIdAsync(int id, CancellationToken ct);
    Task<bool> ExistsByClientIdAsync(int clientId, string? countryCode, string? street, string? streetNumber, string? neighborhood, string? city, string? district, string? postalCode, CancellationToken ct);
    Task<bool> ExistsByIdentityAsync(int clientId, int? excludeId, string? countryCode, string? street, string? streetNumber, string? neighborhood, string? city, string? district, string? postalCode, CancellationToken ct);
    Task<bool> ExistsPrimaryAsync(int clientId, int? excludeId, CancellationToken ct);
    Task<bool> ExistsByClientAndAddressTypeAsync(int clientId, int addressTypeId, CancellationToken ct);
    Task<bool> CreateAsync(ClientAddressesEntity entity, CancellationToken ct);
    Task<bool> CreateManyAsync(IReadOnlyCollection<ClientAddressesEntity> entities, CancellationToken ct);
    Task<bool> UpdateAsync(ClientAddressesEntity entity, CancellationToken ct);
    Task<bool> DeleteAsync(ClientAddressesEntity entity, CancellationToken ct);
}
