using VianaHub.Global.Gerit.Domain.Helpers;
using VianaHub.Global.Gerit.Domain.Constants;
using Microsoft.Extensions.Logging;
using VianaHub.Global.Gerit.Application.Dtos.Base;
using VianaHub.Global.Gerit.Application.Dtos.Request.Business.PartyType;
using VianaHub.Global.Gerit.Application.Dtos.Response.Business.PartyType;
using VianaHub.Global.Gerit.Application.Mappings.Business;
using VianaHub.Global.Gerit.Application.Interfaces.Business;
using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Domain.Interfaces.Base;
using VianaHub.Global.Gerit.Domain.Interfaces.Business;
using VianaHub.Global.Gerit.Domain.ReadModels;
using VianaHub.Global.Gerit.Domain.Tools.Notifications;

namespace VianaHub.Global.Gerit.Application.Services.Business;

/// <summary>
/// Serviço de aplicação para Tipos de Party (Pessoa Física / Jurídica).
/// Orquestra operações CRUD e gere traduções como sub-recurso.
/// Catálogo global — não possui TenantId.
/// </summary>
public class PartyTypeAppService : IPartyTypeAppService
{
    private readonly IPartyTypeDataRepository _repo;
    private readonly IPartyTypeDomainService _domain;
    private readonly INotify _notify;
    private readonly ILocalizationService _localization;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<PartyTypeAppService> _logger;

    public PartyTypeAppService(
        IPartyTypeDataRepository repo,
        IPartyTypeDomainService domain,
        INotify notify,
        ILocalizationService localization,
        ICurrentUserService currentUser,
        ILogger<PartyTypeAppService> logger)
    {
        _repo = repo;
        _domain = domain;
        _notify = notify;
        _localization = localization;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<IEnumerable<PartyTypeResponse>> GetAllAsync(CancellationToken ct)
    {
        var entities = await _repo.GetAllAsync(ct);
        return LocalizedCatalogMapper.ToPartyTypeResponses(entities);
    }

    public async Task<PartyTypeDetailResponse?> GetByIdAsync(byte id, CancellationToken ct)
    {
        var entity = await _repo.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.PartyType.GetById.ResourceNotFound"), 410);
            return null;
        }
        return LocalizedCatalogMapper.ToPartyTypeDetail(entity);
    }

    public async Task<ListPageResponse<PartyTypeResponse>> GetPagedAsync(PagedFilterRequest request, CancellationToken ct)
    {
        var filter = new PagedFilter(request.Search, request.IsActive, request.PageNumber, request.PageSize, request.SortBy, request.SortDirection);
        var paged = await _repo.GetPagedAsync(filter, ct);
        return LocalizedCatalogMapper.ToPartyTypePaged(paged);
    }

    public async Task<byte> CreateAsync(CreatePartyTypeRequest request, CancellationToken ct)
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
            _notify.Add(_localization.GetMessage("Application.Service.PartyType.Create.CodeAlreadyExists"), 409);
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
        var entity = new PartyTypeEntity(
            code,
            _currentUser.GetUserId(), request.IsActive);

        foreach (var translation in request.Translations!)
        {
            entity.Translations.Add(new PartyTypeTranslationsEntity(entity.Id, translation.LanguageCode, translation.Name, translation.Description));
        }
        var success = await _domain.CreateAsync(entity, ct);
        return success ? entity.Id : (byte)0;
    }

    public async Task<bool> UpdateAsync(byte id, UpdatePartyTypeRequest request, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.PartyType.Update.ResourceNotFound"), 410);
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
            entity.Translations.Add(new PartyTypeTranslationsEntity(entity.Id, "pt-PT", request.Name, request.Description));
        }

        return await _domain.UpdateAsync(entity, ct);
    }

    public async Task<bool> ActivateAsync(byte id, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.PartyType.Activate.ResourceNotFound"), 410);
            return false;
        }

        entity.Activate(_currentUser.GetUserId());
        return await _domain.ActivateAsync(entity, ct);
    }

    public async Task<bool> DeactivateAsync(byte id, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.PartyType.Deactivate.ResourceNotFound"), 410);
            return false;
        }

        entity.Deactivate(_currentUser.GetUserId());
        return await _domain.DeactivateAsync(entity, ct);
    }

    public async Task<bool> DeleteAsync(byte id, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.PartyType.Delete.ResourceNotFound"), 410);
            return false;
        }

        entity.Delete(_currentUser.GetUserId());
        return await _domain.DeleteAsync(entity, ct);
    }

    public async Task<int> CreateTranslationAsync(byte id, CreatePartyTypeTranslationRequest request, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.PartyType.Translation.ResourceNotFound"), 410);
            return 0;
        }

        var translation = new PartyTypeTranslationsEntity(
            entity.Id,
            request.LanguageCode,
            request.Name,
            request.Description);

        entity.Translations.Add(translation);
        await _repo.UpdateAsync(entity, ct);
        return translation.Id;
    }

    public async Task<bool> UpdateTranslationAsync(byte id, int translationId, UpdatePartyTypeTranslationRequest request, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.PartyType.Translation.ResourceNotFound"), 410);
            return false;
        }

        var translation = entity.Translations.FirstOrDefault(t => t.Id == translationId);
        if (translation == null)
        {
            _notify.Add(_localization.GetMessage("Application.Service.PartyType.Translation.TranslationNotFound"), 410);
            return false;
        }

        translation.Update(request.Name, request.Description);
        return await _repo.UpdateAsync(entity, ct);
    }

    public async Task<bool> DeleteTranslationAsync(byte id, int translationId, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.PartyType.Translation.ResourceNotFound"), 410);
            return false;
        }

        var translation = entity.Translations.FirstOrDefault(t => t.Id == translationId);
        if (translation == null)
        {
            _notify.Add(_localization.GetMessage("Application.Service.PartyType.Translation.TranslationNotFound"), 410);
            return false;
        }

        entity.Translations.Remove(translation);
        return await _repo.UpdateAsync(entity, ct);
    }
}
