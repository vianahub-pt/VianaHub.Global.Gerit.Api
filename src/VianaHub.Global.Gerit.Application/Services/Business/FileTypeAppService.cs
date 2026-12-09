using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Globalization;
using VianaHub.Global.Gerit.Application.Dtos.Base;
using VianaHub.Global.Gerit.Application.Dtos.Request.Business.FileType;
using VianaHub.Global.Gerit.Application.Dtos.Response.Business.FileType;
using VianaHub.Global.Gerit.Application.Mappings.Business;
using VianaHub.Global.Gerit.Application.Interfaces.Business;
using VianaHub.Global.Gerit.Application.Interfaces.Common;
using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Domain.Helpers;
using VianaHub.Global.Gerit.Domain.Interfaces.Business;
using VianaHub.Global.Gerit.Domain.Tools.Notifications;
using VianaHub.Global.Gerit.Domain.ReadModels;
using VianaHub.Global.Gerit.Domain.Interfaces.Base;

namespace VianaHub.Global.Gerit.Application.Services.Business;

public class FileTypeAppService : IFileTypeAppService
{
    private readonly IFileTypeDataRepository _repo;
    private readonly IFileTypeDomainService _domain;
    private readonly INotify _notify;
    private readonly ILocalizationService _localization;
    private readonly ICurrentUserService _currentUser;
    private readonly IFileValidationService _fileValidation;
    private readonly ILogger<FileTypeAppService> _logger;

    public FileTypeAppService(
        IFileTypeDataRepository repo,
        IFileTypeDomainService domain,
        INotify notify,
        ILocalizationService localization,
        ICurrentUserService currentUser,
        IFileValidationService fileValidation,
        ILogger<FileTypeAppService> logger)
    {
        _repo = repo;
        _domain = domain;
        _notify = notify;
        _localization = localization;
        _currentUser = currentUser;
        _fileValidation = fileValidation;
        _logger = logger;
    }

    public async Task<IEnumerable<FileTypeResponse>> GetAllAsync(CancellationToken ct)
    {
        var entities = await _repo.GetAllAsync(ct);
        return LocalizedCatalogMapper.ToFileTypeResponses(entities);
    }

    public async Task<FileTypeDetailResponse?> GetByIdAsync(int id, CancellationToken ct)
    {
        var entity = await _repo.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.FileType.GetById.ResourceNotFound"), 410);
            return null;
        }

        return LocalizedCatalogMapper.ToFileTypeDetail(entity);
    }

    public async Task<ListPageResponse<FileTypeResponse>> GetPagedAsync(PagedFilterRequest request, CancellationToken ct)
    {
        var filter = new PagedFilter(request.Search, request.IsActive, request.PageNumber, request.PageSize, request.SortBy, request.SortDirection);
        var paged = await _repo.GetPagedAsync(filter, ct);
        return LocalizedCatalogMapper.ToFileTypePaged(paged);
    }

    public async Task<int> CreateAsync(CreateFileTypeRequest request, CancellationToken ct)
    {
        var code = CatalogCodeGenerator.ForFileExtension(request.Extension);
        if (string.IsNullOrEmpty(code))
        {
            _notify.Add(_localization.GetMessage("Application.Catalog.CodeSourceRequired"), 400);
            return 0;
        }
        if (await _repo.ExistsByCodeAsync(code, ct))
        {
            _notify.Add(_localization.GetMessage("Application.Catalog.CodeAlreadyExists"), 409);
            return 0;
        }
        var exists = await _repo.ExistsByMimeTypeAsync(request.MimeType, ct);
        if (exists)
        {
            _notify.Add(_localization.GetMessage("Application.Service.FileType.Create.ResourceAlreadyExists"), 409);
            return 0;
        }

        var entity = new FileTypeEntity(request.MimeType, request.Extension, code, _currentUser.GetUserId(), request.IsActive);
        var success = await _domain.CreateAsync(entity, ct);
        return success ? entity.Id : 0;
    }

    public async Task<bool> UpdateAsync(int id, UpdateFileTypeRequest request, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.FileType.Update.ResourceNotFound"), 410);
            return false;
        }

        var exists = await _repo.ExistsByMimeTypeAsync(request.MimeType, ct);
        if (exists)
        {
            _notify.Add(_localization.GetMessage("Application.Service.FileType.Update.ResourceAlreadyExists"), 409);
            return false;
        }

        entity.Update(request.MimeType, request.Extension, _currentUser.GetUserId(), request.IsActive);
        return await _domain.UpdateAsync(entity, ct);
    }

    public async Task<bool> ActivateAsync(int id, CancellationToken ct)
    {
        var entity = await _repo.GetByIdForUpdateAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            _notify.Add(_localization.GetMessage("Application.Service.FileType.Activate.ResourceNotFound"), 410);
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
            _notify.Add(_localization.GetMessage("Application.Service.FileType.Deactivate.ResourceNotFound"), 410);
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
            _notify.Add(_localization.GetMessage("Application.Service.FileType.Delete.ResourceNotFound"), 410);
            return false;
        }

        entity.Delete(_currentUser.GetUserId());
        return await _domain.DeleteAsync(entity, ct);
    }

    public async Task<bool> BulkUploadAsync(IFormFile? file, CancellationToken ct)
    {
        if (!_fileValidation.ValidateFile(file))
            return false;

        var items = ReadCsvFile(file);
        if (items == null)
            return false;

        if (!items.Any())
        {
            _notify.Add(_localization.GetMessage("Application.Service.FileType.BulkUpload.EmptyFile"), 400);
            return false;
        }

        return await ProcessBulkItemsAsync(items, ct);
    }

    private List<BulkUploadFileTypeItem>? ReadCsvFile(IFormFile file)
    {
        try
        {
            using var reader = file.OpenReadStream().CreateUtf8StreamReader();

            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true,
                Delimiter = ";",
                MissingFieldFound = null,
                HeaderValidated = null,
                TrimOptions = TrimOptions.Trim,
                BadDataFound = null
            };

            using var csv = new CsvReader(reader, config);
            var records = new List<BulkUploadFileTypeItem>();

            csv.Read();
            csv.ReadHeader();

            int rowCount = 0;
            int maxRows = DomainExtensions.GetMaxCsvRows();

            while (csv.Read() && rowCount < maxRows)
            {
                try
                {
                    var record = csv.GetRecord<BulkUploadFileTypeItem>();
                    if (record != null)
                    {
                        record.MimeType = record.MimeType?.SanitizeCsvInput().NormalizeUtf8();
                        record.Extension = record.Extension?.SanitizeCsvInput().NormalizeUtf8();

                        if (!string.IsNullOrEmpty(record.MimeType) && !record.MimeType.IsSafeCsvValue())
                        {
                            _notify.Add(_localization.GetMessage("Application.Service.FileType.ReadCsvFile.MimeType.IsSafeCsvValue", rowCount + 2), 400);
                            continue;
                        }

                        if (!string.IsNullOrEmpty(record.Extension) && !record.Extension.IsSafeCsvValue())
                        {
                            _notify.Add(_localization.GetMessage("Application.Service.FileType.ReadCsvFile.Extension.IsSafeCsvValue", rowCount + 2), 400);
                            continue;
                        }

                        records.Add(record);
                    }
                    rowCount++;
                }
                catch (CsvHelperException ex)
                {
                    _logger.LogWarning("Erro ao processar linha {RowNumber} do CSV de FileTypes | Exception: {ExceptionDetails}", rowCount + 2, LogValueSanitizer.ExceptionDetails(ex));
                    _notify.Add(_localization.GetMessage("Application.Service.FileType.ReadCsvFile.CsvHelperException", rowCount + 2), 400);
                    rowCount++;
                }
            }

            if (rowCount >= maxRows)
            {
                _notify.Add(_localization.GetMessage("Application.Service.FileType.ReadCsvFile.MaxRows", maxRows), 400);
                return null;
            }

            return records;
        }
        catch (Exception ex)
        {
            _logger.LogError("Erro ao ler arquivo CSV de FileTypes: {Message} | Exception: {ExceptionDetails}", LogValueSanitizer.Sanitize(ex.Message), LogValueSanitizer.ExceptionDetails(ex));
            _notify.Add(_localization.GetMessage("Application.Service.FileType.ReadCsvFile.Exception"), 400);
            return null;
        }
    }

    private async Task<bool> ProcessBulkItemsAsync(List<BulkUploadFileTypeItem> items, CancellationToken ct)
    {
        var hasErrors = false;

        foreach (var item in items)
        {
            if (!ValidateBulkItem(item))
            {
                hasErrors = true;
                continue;
            }

            var exists = await _repo.ExistsByMimeTypeAsync(item.MimeType, ct);
            if (exists)
            {
                _notify.Add(_localization.GetMessage("Application.Service.FileType.ProcessBulkItems.ExistsByMimeType", item.MimeType), 409);
                hasErrors = true;
                continue;
            }

            var code = CatalogCodeGenerator.ForFileExtension(item.Extension);
            if (string.IsNullOrEmpty(code))
            {
                _notify.Add(_localization.GetMessage("Application.Catalog.CodeSourceRequired"), 400);
                hasErrors = true;
                continue;
            }
            if (await _repo.ExistsByCodeAsync(code, ct))
            {
                _notify.Add(_localization.GetMessage("Application.Catalog.CodeAlreadyExists"), 409);
                hasErrors = true;
                continue;
            }
            var entity = new FileTypeEntity(item.MimeType, item.Extension, code, _currentUser.GetUserId());
            var success = await _domain.CreateAsync(entity, ct);

            if (!success)
            {
                _notify.Add(_localization.GetMessage("Application.Service.FileType.ProcessBulkItems.FailedToCreate", item.MimeType), 400);
                hasErrors = true;
            }
        }

        return !hasErrors;
    }

    private bool ValidateBulkItem(BulkUploadFileTypeItem item)
    {
        if (string.IsNullOrWhiteSpace(item.MimeType))
        {
            _notify.Add(_localization.GetMessage("Application.Service.FileType.ValidateBulkItem.MimeType"), 400);
            return false;
        }

        if (string.IsNullOrWhiteSpace(item.Extension))
        {
            _notify.Add(_localization.GetMessage("Application.Service.FileType.ValidateBulkItem.Extension"), 400);
            return false;
        }

        return true;
    }
}
