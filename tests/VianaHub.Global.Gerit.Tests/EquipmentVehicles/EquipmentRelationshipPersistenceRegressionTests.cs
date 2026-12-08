using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VianaHub.Global.Gerit.Domain.Entities.Billing;
using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Infra.Data.Context;
using VianaHub.Global.Gerit.Infra.Data.Repository.Business;

namespace VianaHub.Global.Gerit.Tests.EquipmentVehicles;

public sealed class EquipmentRelationshipPersistenceRegressionTests
{
    [Fact]
    public async Task EQ_REG_01A_DbSetUpdateOfDisconnectedGraphRestoresStaleForeignKeysAndMarksCatalogsModified()
    {
        var databaseName = $"equipment-relationship-attach-regression-{Guid.NewGuid():N}";
        var seeded = await SeedDatabaseAsync(databaseName);
        EquipmentEntity detached;

        await using (var readContext = new GeritDbContext(
                         new DbContextOptionsBuilder<GeritDbContext>()
                             .UseInMemoryDatabase(databaseName)
                             .Options))
        {
            detached = (await new EquipmentDataRepository(readContext)
                .GetByIdAsync(seeded.EquipmentId, CancellationToken.None))!;
        }

        detached.Update(
            seeded.AlternativeEquipmentTypeId,
            seeded.AlternativeStatusDefinitionId,
            seeded.StatusDomainId,
            "Updated equipment",
            "SERIAL-UPDATED",
            null,
            modifiedBy: 29);

        var requestedForeignKey = detached.StatusDefinitionId;
        var staleNavigationId = detached.StatusDefinition?.Id;
        string changeTrackerView;
        int foreignKeyImmediatelyAfterUpdate;
        int? navigationIdImmediatelyAfterUpdate;

        await using (var writeContext = new GeritDbContext(
                         new DbContextOptionsBuilder<GeritDbContext>()
                             .UseInMemoryDatabase(databaseName)
                             .Options))
        {
            writeContext.Set<EquipmentEntity>().Update(detached);
            foreignKeyImmediatelyAfterUpdate = detached.StatusDefinitionId;
            navigationIdImmediatelyAfterUpdate = detached.StatusDefinition?.Id;
            changeTrackerView = writeContext.ChangeTracker.DebugView.LongView;
            await writeContext.SaveChangesAsync();
        }

        await using var verifyContext = new GeritDbContext(
            new DbContextOptionsBuilder<GeritDbContext>()
                .UseInMemoryDatabase(databaseName)
                .Options);
        var persisted = await new EquipmentDataRepository(verifyContext)
            .GetByIdAsync(seeded.EquipmentId, CancellationToken.None);

        Assert.NotNull(persisted);
        Assert.NotEqual(requestedForeignKey, staleNavigationId);
        Assert.Equal(seeded.OriginalStatusDefinitionId, foreignKeyImmediatelyAfterUpdate);
        Assert.Equal(seeded.OriginalStatusDefinitionId, navigationIdImmediatelyAfterUpdate);
        Assert.Equal(seeded.OriginalStatusDefinitionId, persisted.StatusDefinitionId);
        Assert.Contains("EquipmentTypeEntity", changeTrackerView);
        Assert.Contains("StatusDefinitionEntity", changeTrackerView);
    }

    [Fact]
    public async Task EQ_REG_01_StatusDefinitionChangePersistsThroughTrackedRepositoryUpdate()
    {
        var result = await UpdateEquipmentAsync(changeEquipmentType: false, changeStatusDefinition: true);

        Assert.Equal(result.ExpectedStatusDefinitionId, result.StatusDefinitionIdBeforeAttach);
        Assert.True(
            result.ExpectedStatusDefinitionId == result.StatusDefinitionIdAfterUpdateAttach &&
            result.ExpectedStatusDefinitionId == result.PersistedStatusDefinitionId,
            $"Expected status definition {result.ExpectedStatusDefinitionId}; before attach FK/navigation were {result.StatusDefinitionIdBeforeAttach}/{result.StatusDefinitionNavigationIdBeforeAttach}; after DbSet.Update FK/navigation were {result.StatusDefinitionIdAfterUpdateAttach}/{result.StatusDefinitionNavigationIdAfterUpdateAttach}; after a fresh GET it was {result.PersistedStatusDefinitionId}.{Environment.NewLine}{result.ChangeTrackerView}");
    }

    [Fact]
    public async Task EQ_REG_02_EquipmentTypeChangePersistsThroughTrackedRepositoryUpdate()
    {
        var result = await UpdateEquipmentAsync(changeEquipmentType: true, changeStatusDefinition: false);

        Assert.Equal(result.ExpectedEquipmentTypeId, result.EquipmentTypeIdBeforeAttach);
        Assert.True(
            result.ExpectedEquipmentTypeId == result.EquipmentTypeIdAfterUpdateAttach &&
            result.ExpectedEquipmentTypeId == result.PersistedEquipmentTypeId,
            $"Expected equipment type {result.ExpectedEquipmentTypeId}; before attach FK/navigation were {result.EquipmentTypeIdBeforeAttach}/{result.EquipmentTypeNavigationIdBeforeAttach}; after DbSet.Update FK/navigation were {result.EquipmentTypeIdAfterUpdateAttach}/{result.EquipmentTypeNavigationIdAfterUpdateAttach}; after a fresh GET it was {result.PersistedEquipmentTypeId}.{Environment.NewLine}{result.ChangeTrackerView}");
    }

    [Fact]
    public async Task EQ_REG_03_SimultaneousRelationshipChangesPersistThroughTrackedRepositoryUpdate()
    {
        var result = await UpdateEquipmentAsync(changeEquipmentType: true, changeStatusDefinition: true);

        Assert.True(
            result.ExpectedEquipmentTypeId == result.EquipmentTypeIdAfterUpdateAttach &&
            result.ExpectedStatusDefinitionId == result.StatusDefinitionIdAfterUpdateAttach &&
            result.ExpectedEquipmentTypeId == result.PersistedEquipmentTypeId &&
            result.ExpectedStatusDefinitionId == result.PersistedStatusDefinitionId,
            $"Expected type/status {result.ExpectedEquipmentTypeId}/{result.ExpectedStatusDefinitionId}; after DbSet.Update FK/navigation values were {result.EquipmentTypeIdAfterUpdateAttach}/{result.EquipmentTypeNavigationIdAfterUpdateAttach} and {result.StatusDefinitionIdAfterUpdateAttach}/{result.StatusDefinitionNavigationIdAfterUpdateAttach}; after a fresh GET they were {result.PersistedEquipmentTypeId}/{result.PersistedStatusDefinitionId}.{Environment.NewLine}{result.ChangeTrackerView}");
    }

    [Fact]
    public async Task EQ_REG_04_TrackedEquipmentUpdateDoesNotMarkRelatedCatalogsForWrite()
    {
        var result = await UpdateEquipmentAsync(changeEquipmentType: true, changeStatusDefinition: true);
        var modifiedCatalogEntries = result.TrackedEntries
            .Where(entry => entry.EntityType != nameof(EquipmentEntity))
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();

        Assert.True(
            modifiedCatalogEntries.Length == 0,
            $"Equipment update tracked related catalogs for write: {string.Join(", ", modifiedCatalogEntries.Select(x => $"{x.EntityType}:{x.State}"))}{Environment.NewLine}{result.ChangeTrackerView}");
    }

    [Fact]
    public async Task EQ_REG_05_TrackedUpdatePersistsEquipmentScalarsAndPreservesIdentityAndCreationAudit()
    {
        var result = await UpdateEquipmentAsync(changeEquipmentType: false, changeStatusDefinition: false);

        Assert.Equal(result.EquipmentId, result.PersistedId);
        Assert.Equal(result.TenantId, result.PersistedTenantId);
        Assert.Equal("Updated equipment", result.PersistedName);
        Assert.Equal("SERIAL-UPDATED", result.PersistedSerialNumber);
        Assert.Equal("https://example.test/equipment.png", result.PersistedUrlImage);
        Assert.False(result.PersistedIsActive);
        Assert.False(result.PersistedIsDeleted);
        Assert.Equal(17, result.PersistedCreatedBy);
        Assert.Equal(result.CreatedAt, result.PersistedCreatedAt);
        Assert.Equal(29, result.PersistedModifiedBy);
        Assert.NotNull(result.PersistedModifiedAt);
        Assert.Equal(result.OriginalStatusDomainId, result.PersistedStatusDomainId);
        Assert.True(result.RepositoryUpdateSucceeded);
    }

    private static async Task<UpdateResult> UpdateEquipmentAsync(
        bool changeEquipmentType,
        bool changeStatusDefinition)
    {
        var databaseName = $"equipment-relationship-regression-{Guid.NewGuid():N}";
        var seeded = await SeedDatabaseAsync(databaseName);
        var capture = new ChangeTrackerCaptureInterceptor();
        var options = new DbContextOptionsBuilder<GeritDbContext>()
            .UseInMemoryDatabase(databaseName)
            .AddInterceptors(capture)
            .Options;

        int originalEquipmentTypeId;
        int originalStatusDefinitionId;
        int equipmentId;
        int tenantId;
        int statusDomainId;
        DateTime createdAt;
        int equipmentTypeIdBeforeAttach;
        int statusDefinitionIdBeforeAttach;
        int? equipmentTypeNavigationIdBeforeAttach;
        int? statusDefinitionNavigationIdBeforeAttach;
        bool repositoryUpdateSucceeded;

        await using (var updateContext = new GeritDbContext(options))
        {
            var repository = new EquipmentDataRepository(updateContext);
            var equipment = await repository.GetByIdForUpdateAsync(seeded.EquipmentId, CancellationToken.None);

            Assert.NotNull(equipment);
            Assert.Equal(EntityState.Unchanged, updateContext.Entry(equipment).State);
            Assert.Equal(seeded.OriginalEquipmentTypeId, equipment.EquipmentTypeId);
            Assert.Equal(seeded.OriginalStatusDefinitionId, equipment.StatusDefinitionId);

            originalEquipmentTypeId = equipment.EquipmentTypeId;
            originalStatusDefinitionId = equipment.StatusDefinitionId;
            equipmentId = equipment.Id;
            tenantId = equipment.TenantId;
            statusDomainId = equipment.StatusDomainId;
            createdAt = equipment.CreatedAt;

            var expectedEquipmentTypeId = changeEquipmentType ? seeded.AlternativeEquipmentTypeId : originalEquipmentTypeId;
            var expectedStatusDefinitionId = changeStatusDefinition ? seeded.AlternativeStatusDefinitionId : originalStatusDefinitionId;

            equipment.Update(
                expectedEquipmentTypeId,
                expectedStatusDefinitionId,
                statusDomainId,
                "Updated equipment",
                "SERIAL-UPDATED",
                "https://example.test/equipment.png",
                modifiedBy: 29,
                isActive: false);

            equipmentTypeIdBeforeAttach = equipment.EquipmentTypeId;
            statusDefinitionIdBeforeAttach = equipment.StatusDefinitionId;
            equipmentTypeNavigationIdBeforeAttach = equipment.EquipmentType?.Id;
            statusDefinitionNavigationIdBeforeAttach = equipment.StatusDefinition?.Id;

            Assert.Equal(EntityState.Modified, updateContext.Entry(equipment).State);
            repositoryUpdateSucceeded = await repository.UpdateAsync(equipment, CancellationToken.None);

            Assert.NotNull(capture.Snapshot);
        }

        await using var verifyContext = new GeritDbContext(
            new DbContextOptionsBuilder<GeritDbContext>()
                .UseInMemoryDatabase(databaseName)
                .Options);
        var persisted = await new EquipmentDataRepository(verifyContext)
            .GetByIdAsync(equipmentId, CancellationToken.None);

        Assert.NotNull(persisted);

        return new UpdateResult(
            EquipmentId: equipmentId,
            TenantId: tenantId,
            CreatedAt: createdAt,
            OriginalEquipmentTypeId: originalEquipmentTypeId,
            OriginalStatusDefinitionId: originalStatusDefinitionId,
            OriginalStatusDomainId: statusDomainId,
            ExpectedEquipmentTypeId: changeEquipmentType ? seeded.AlternativeEquipmentTypeId : originalEquipmentTypeId,
            ExpectedStatusDefinitionId: changeStatusDefinition ? seeded.AlternativeStatusDefinitionId : originalStatusDefinitionId,
            EquipmentTypeIdBeforeAttach: equipmentTypeIdBeforeAttach,
            StatusDefinitionIdBeforeAttach: statusDefinitionIdBeforeAttach,
            EquipmentTypeNavigationIdBeforeAttach: equipmentTypeNavigationIdBeforeAttach,
            StatusDefinitionNavigationIdBeforeAttach: statusDefinitionNavigationIdBeforeAttach,
            EquipmentTypeIdAfterUpdateAttach: capture.Snapshot!.EquipmentTypeId,
            StatusDefinitionIdAfterUpdateAttach: capture.Snapshot.StatusDefinitionId,
            EquipmentTypeNavigationIdAfterUpdateAttach: capture.Snapshot.EquipmentTypeNavigationId,
            StatusDefinitionNavigationIdAfterUpdateAttach: capture.Snapshot.StatusDefinitionNavigationId,
            TrackedEntries: capture.Snapshot.Entries,
            ChangeTrackerView: capture.Snapshot.LongView,
            RepositoryUpdateSucceeded: repositoryUpdateSucceeded,
            PersistedId: persisted.Id,
            PersistedTenantId: persisted.TenantId,
            PersistedEquipmentTypeId: persisted.EquipmentTypeId,
            PersistedStatusDefinitionId: persisted.StatusDefinitionId,
            PersistedStatusDomainId: persisted.StatusDomainId,
            PersistedName: persisted.Name,
            PersistedSerialNumber: persisted.SerialNumber,
            PersistedUrlImage: persisted.UrlImage,
            PersistedIsActive: persisted.IsActive,
            PersistedIsDeleted: persisted.IsDeleted,
            PersistedCreatedBy: persisted.CreatedBy,
            PersistedCreatedAt: persisted.CreatedAt,
            PersistedModifiedBy: persisted.ModifiedBy,
            PersistedModifiedAt: persisted.ModifiedAt);
    }

    private static async Task<SeededEquipment> SeedDatabaseAsync(string databaseName)
    {
        var options = new DbContextOptionsBuilder<GeritDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        await using var context = new GeritDbContext(options);

        var partyType = new PartyTypeEntity("REGRESSION_PARTY", createdBy: 17);
        var acquisitionSource = new AcquisitionSourceTypeEntity("REGRESSION_SOURCE", createdBy: 17);
        context.AddRange(partyType, acquisitionSource);
        await context.SaveChangesAsync();

        var tenant = new TenantEntity(
            partyType.Id,
            acquisitionSource.Id,
            "Equipment regression tenant",
            "equipment-regression@example.test",
            null,
            null,
            null,
            createdBy: 17);
        context.Tenants.Add(tenant);
        await context.SaveChangesAsync();

        var statusDomain = new StatusDomainEntity("EQUIPMENT_REGRESSION", createdBy: 17);
        var originalEquipmentType = new EquipmentTypeEntity(tenant.Id, "Regression type A", "Type A", createdBy: 17);
        var alternativeEquipmentType = new EquipmentTypeEntity(tenant.Id, "Regression type B", "Type B", createdBy: 17);
        context.AddRange(statusDomain, originalEquipmentType, alternativeEquipmentType);
        await context.SaveChangesAsync();

        var originalStatusDefinition = new StatusDefinitionEntity(
            tenant.Id,
            statusDomain.Id,
            "REGRESSION_A",
            displayOrder: 1,
            isSystem: false,
            createdBy: 17);
        var alternativeStatusDefinition = new StatusDefinitionEntity(
            tenant.Id,
            statusDomain.Id,
            "REGRESSION_B",
            displayOrder: 2,
            isSystem: false,
            createdBy: 17);
        context.AddRange(originalStatusDefinition, alternativeStatusDefinition);
        await context.SaveChangesAsync();

        statusDomain.Translations.Add(new StatusDomainTranslationsEntity(
            statusDomain.Id,
            "en-US",
            "Equipment regression domain",
            null));
        context.StatusDefinitionTranslations.AddRange(
            new StatusDefinitionTranslationsEntity(tenant.Id, statusDomain.Id, originalStatusDefinition.Id, "en-US", "State A", null),
            new StatusDefinitionTranslationsEntity(tenant.Id, statusDomain.Id, alternativeStatusDefinition.Id, "en-US", "State B", null));
        await context.SaveChangesAsync();

        var equipment = new EquipmentEntity(
            tenant.Id,
            originalEquipmentType.Id,
            originalStatusDefinition.Id,
            statusDomain.Id,
            "Original equipment",
            "SERIAL-ORIGINAL",
            null,
            createdBy: 17);
        context.Equipments.Add(equipment);
        await context.SaveChangesAsync();

        return new SeededEquipment(
            equipment.Id,
            tenant.Id,
            statusDomain.Id,
            originalEquipmentType.Id,
            alternativeEquipmentType.Id,
            originalStatusDefinition.Id,
            alternativeStatusDefinition.Id);
    }

    private sealed class ChangeTrackerCaptureInterceptor : SaveChangesInterceptor
    {
        public ChangeTrackerSnapshot? Snapshot { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var context = eventData.Context ?? throw new InvalidOperationException("SaveChanges did not provide its DbContext.");
            var equipment = context.ChangeTracker.Entries<EquipmentEntity>().Single().Entity;

            Snapshot = new ChangeTrackerSnapshot(
                equipment.EquipmentTypeId,
                equipment.StatusDefinitionId,
                equipment.EquipmentType?.Id,
                equipment.StatusDefinition?.Id,
                context.ChangeTracker.Entries()
                    .Select(entry => new TrackedEntry(entry.Metadata.ClrType.Name, entry.State))
                    .ToArray(),
                context.ChangeTracker.DebugView.LongView);

            return ValueTask.FromResult(result);
        }
    }

    private sealed record SeededEquipment(
        int EquipmentId,
        int TenantId,
        int StatusDomainId,
        int OriginalEquipmentTypeId,
        int AlternativeEquipmentTypeId,
        int OriginalStatusDefinitionId,
        int AlternativeStatusDefinitionId);

    private sealed record TrackedEntry(string EntityType, EntityState State);

    private sealed record ChangeTrackerSnapshot(
        int EquipmentTypeId,
        int StatusDefinitionId,
        int? EquipmentTypeNavigationId,
        int? StatusDefinitionNavigationId,
        IReadOnlyList<TrackedEntry> Entries,
        string LongView);

    private sealed record UpdateResult(
        int EquipmentId,
        int TenantId,
        DateTime CreatedAt,
        int OriginalEquipmentTypeId,
        int OriginalStatusDefinitionId,
        int OriginalStatusDomainId,
        int ExpectedEquipmentTypeId,
        int ExpectedStatusDefinitionId,
        int EquipmentTypeIdBeforeAttach,
        int StatusDefinitionIdBeforeAttach,
        int? EquipmentTypeNavigationIdBeforeAttach,
        int? StatusDefinitionNavigationIdBeforeAttach,
        int EquipmentTypeIdAfterUpdateAttach,
        int StatusDefinitionIdAfterUpdateAttach,
        int? EquipmentTypeNavigationIdAfterUpdateAttach,
        int? StatusDefinitionNavigationIdAfterUpdateAttach,
        IReadOnlyList<TrackedEntry> TrackedEntries,
        string ChangeTrackerView,
        bool RepositoryUpdateSucceeded,
        int PersistedId,
        int PersistedTenantId,
        int PersistedEquipmentTypeId,
        int PersistedStatusDefinitionId,
        int PersistedStatusDomainId,
        string? PersistedName,
        string? PersistedSerialNumber,
        string? PersistedUrlImage,
        bool PersistedIsActive,
        bool PersistedIsDeleted,
        int PersistedCreatedBy,
        DateTime PersistedCreatedAt,
        int? PersistedModifiedBy,
        DateTime? PersistedModifiedAt);
}
