using VianaHub.Global.Gerit.Domain.Helpers;
using VianaHub.Global.Gerit.Domain.Constants;
using Microsoft.Extensions.Logging;
using VianaHub.Global.Gerit.Application.Dtos.Base;
using VianaHub.Global.Gerit.Application.Dtos.Request.Business.StatusDomain;
using VianaHub.Global.Gerit.Application.Dtos.Response.Business.StatusDomain;
using VianaHub.Global.Gerit.Application.Mappings.Business;
using VianaHub.Global.Gerit.Application.Interfaces.Business;
using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Domain.Interfaces.Base;
using VianaHub.Global.Gerit.Domain.Interfaces.Business;
using VianaHub.Global.Gerit.Domain.ReadModels;
using VianaHub.Global.Gerit.Domain.Tools.Notifications;

namespace VianaHub.Global.Gerit.Application.Services.Business;

/// <summary>
/// Serviço de aplicação para Domínios de Status.
/// Orquestra operações CRUD e gere traduções como sub-recurso.
/// Catálogo global — não possui TenantId.
/// </summary>
public class StatusDomainAppService : IStatusDomainAppService
{
    private readonly IStatusDomainDataRepository _repo;
    private readonly IStatusDomainDomainService _domain;
    private readonly INotify _notify;
    private readonly ILocalizationService _localization;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<StatusDomainAppService> _logger;

    public StatusDomainAppService(
        IStatusDomainDataRepository repo,
        IStatusDomainDomainService domain,
        INotify notify,
        ILocalizationService localization,
        ICurrentUserService currentUser,
        ILogger<StatusDomainAppService> logger)
    {
        _repo = repo;
        _domain = domain;
        _notify = notify;
        _localization = localization;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<IEnumerable<StatusDomainResponse>> GetAllAsync(CancellationToken ct)
    {
        var entities = await _repo.GetAllAsync(ct);
        return LocalizedCatalogMapper.ToStatusDomainResponses(entities);
    }

    public async Task<StatusDomainDetailResponse?> GetByIdAsync(int id, CancellationToken ct)
    {
        var entity = await _repo.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.StatusDomain.GetById.ResourceNotFound"), 410);
            return null;
        }
        return LocalizedCatalogMapper.ToStatusDomainDetail(entity);
    }

    public async Task<ListPageResponse<StatusDomainResponse>> GetPagedAsync(PagedFilterRequest request, CancellationToken ct)
    {
        var filter = new PagedFilter(request.Search, request.IsActive, request.PageNumber, request.PageSize, request.SortBy, request.SortDirection);
        var paged = await _repo.GetPagedAsync(filter, ct);
        return LocalizedCatalogMapper.ToStatusDomainPaged(paged);
    }

    public async Task<int> CreateAsync(CreateStatusDomainRequest request, CancellationToken ct)
    {
        var code = CatalogCodeGenerator.FromCanonicalTranslation(request.Translations, t => t.LanguageCode, t => t.Name);
        if (string.IsNullOrEmpty(code))
        {
            _notify.Add(_localization.GetMessage("Application.Catalog.CanonicalEnglishNameRequired"), 400);
            return 0;
        }
        // Verificar duplicidade: código já existe?
        var existsByCode = await _repo.ExistsByCodeAsync(code, ct);
        if (existsByCode)
        {
            _notify.Add(_localization.GetMessage("Application.Service.StatusDomain.Create.CodeAlreadyExists"), 409);
            return 0;
        }

        foreach (var translation in request.Translations!)
        {
            if (await _repo.ExistsByTranslationAsync(translation.LanguageCode, translation.Name, ct))
            {
                _notify.Add(_localization.GetMessage("Application.Catalog.TranslationAlreadyExists"), 409);
                return 0;
            }
        }
        var entity = new StatusDomainEntity(
            code,
            _currentUser.GetUserId(), request.IsActive);

        foreach (var translation in request.Translations!)
        {
            entity.Translations.Add(new StatusDomainTranslationsEntity(entity.Id, translation.LanguageCode, translation.Name, translation.Description));
        }
        var success = await _domain.CreateAsync(entity, ct);
        return success ? entity.Id : 0;
    }

    public async Task<bool> UpdateAsync(int id, UpdateStatusDomainRequest request, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.StatusDomain.Update.ResourceNotFound"), 410);
            return false;
        }

        entity.MarkModified(_currentUser.GetUserId(), request.IsActive);

        // Atualizar a tradução no idioma padrão (pt-PT)
        var translation = entity.Translations.FirstOrDefault(t => t.LanguageCode == "pt-PT");
        if (translation != null)
        {
            translation.Update(request.Name, request.Description);
        }
        else
        {
            // Se não existir tradução pt-PT, cria uma nova
            entity.Translations.Add(new StatusDomainTranslationsEntity(entity.Id, "pt-PT", request.Name, request.Description));
        }

        return await _domain.UpdateAsync(entity, ct);
    }

    public async Task<bool> ActivateAsync(int id, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.StatusDomain.Activate.ResourceNotFound"), 410);
            return false;
        }

        entity.Activate(_currentUser.GetUserId());
        return await _domain.ActivateAsync(entity, ct);
    }

    public async Task<bool> DeactivateAsync(int id, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.StatusDomain.Deactivate.ResourceNotFound"), 410);
            return false;
        }

        entity.Deactivate(_currentUser.GetUserId());
        return await _domain.DeactivateAsync(entity, ct);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.StatusDomain.Delete.ResourceNotFound"), 410);
            return false;
        }

        entity.Delete(_currentUser.GetUserId());
        return await _domain.DeleteAsync(entity, ct);
    }

    public async Task<int> CreateTranslationAsync(int id, CreateStatusDomainTranslationRequest request, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.StatusDomain.Translation.ResourceNotFound"), 410);
            return 0;
        }

        var translation = new StatusDomainTranslationsEntity(
            entity.Id,
            request.LanguageCode,
            request.Name,
            request.Description);

        entity.Translations.Add(translation);
        await _repo.UpdateAsync(entity, ct);
        return translation.Id;
    }

    public async Task<bool> UpdateTranslationAsync(int id, int translationId, UpdateStatusDomainTranslationRequest request, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.StatusDomain.Translation.ResourceNotFound"), 410);
            return false;
        }

        var translation = entity.Translations.FirstOrDefault(t => t.Id == translationId);
        if (translation == null)
        {
            _notify.Add(_localization.GetMessage("Application.Service.StatusDomain.Translation.TranslationNotFound"), 410);
            return false;
        }

        translation.Update(request.Name, request.Description);
        return await _repo.UpdateAsync(entity, ct);
    }

    public async Task<bool> DeleteTranslationAsync(int id, int translationId, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.StatusDomain.Translation.ResourceNotFound"), 410);
            return false;
        }

        var translation = entity.Translations.FirstOrDefault(t => t.Id == translationId);
        if (translation == null)
        {
            _notify.Add(_localization.GetMessage("Application.Service.StatusDomain.Translation.TranslationNotFound"), 410);
            return false;
        }

        entity.Translations.Remove(translation);
        return await _repo.UpdateAsync(entity, ct);
    }
}
