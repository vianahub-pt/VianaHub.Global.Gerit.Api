using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VianaHub.Global.Gerit.Domain.Entities.Billing;
using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Infra.Data.Context;
using VianaHub.Global.Gerit.Infra.Data.Repository.Billing;
using VianaHub.Global.Gerit.Infra.Data.Repository.Business;
using VianaHub.Global.Gerit.Tests.Infrastructure;

namespace VianaHub.Global.Gerit.Tests.GraphUpdateRisk;

[Collection("Graph update risk SQL")]
public sealed class TranslatedCatalogDetachedGraphCharacterizationTests
{
    private const string PartyTypeFixtureCode = "__GERIT_GRAPH_RISK_PARTYTYPE_FIXTURE_V1__";
    private const string PartyTypeFixtureLock = "Gerit.Tests.GraphUpdateRisk.PartyTypeFixture.v1";
    private const int PartyTypeFixtureCreatedBy = 1;
    private const string PartyTypeFixtureOwner = "__GERIT_GRAPH_RISK_PARTYTYPE_OWNER_V1__";

    public static IEnumerable<object[]> Catalogs => CatalogCases.All.Select(catalog => new object[] { catalog });
    public static IEnumerable<object[]> CatalogsWithRemovableTranslations => CatalogCases.All
        .Where(catalog => catalog.RemoveTranslation is not null)
        .Select(catalog => new object[] { catalog });

    [Theory]
    [MemberData(nameof(Catalogs))]
    public async Task InMemoryLifecycleUpdatePreservesConcurrentTranslation(CatalogCase catalog)
    {
        var databaseName = $"GraphRisk-{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<GeritDbContext>().UseInMemoryDatabase(databaseName).Options;
        await CharacterizeAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
            .UseInMemoryDatabase(databaseName).AddInterceptors(interceptors).Options, null);
    }

    [SqlServerIntegrationTheory]
    [MemberData(nameof(Catalogs))]
    public async Task SqlServerLifecycleUpdatePreservesConcurrentTranslation(CatalogCase catalog)
    {
        var connectionString = await GetValidatedSqlConnectionStringAsync();
        await RunWithCatalogFixtureAsync(catalog, connectionString, async () =>
        {
            var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(connectionString).Options;
            await CharacterizeAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
                .UseSqlServer(connectionString).AddInterceptors(interceptors).Options, connectionString);
        });
    }

    [Theory]
    [MemberData(nameof(Catalogs))]
    public async Task InMemoryTrackedTranslationUpdate_PersistsIntendedLocaleAndPreservesOthers(CatalogCase catalog)
    {
        var databaseName = $"GraphRisk-{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<GeritDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        await AssertTranslationMutationAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
            .UseInMemoryDatabase(databaseName)
            .AddInterceptors(interceptors).Options, null);
    }

    [SqlServerIntegrationTheory]
    [MemberData(nameof(Catalogs))]
    public async Task SqlServerTrackedTranslationUpdate_PersistsIntendedLocaleAndPreservesOthers(CatalogCase catalog)
    {
        var connectionString = await GetValidatedSqlConnectionStringAsync();
        await RunWithCatalogFixtureAsync(catalog, connectionString, async () =>
        {
            var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(connectionString).Options;
            await AssertTranslationMutationAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
                .UseSqlServer(connectionString).AddInterceptors(interceptors).Options, connectionString);
        });
    }

    [Theory]
    [MemberData(nameof(CatalogsWithRemovableTranslations))]
    public async Task InMemoryTrackedTranslationRemoval_RemovesOnlyRequestedLocale(CatalogCase catalog)
    {
        var databaseName = $"GraphRisk-{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<GeritDbContext>().UseInMemoryDatabase(databaseName).Options;
        await AssertTranslationRemovalAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
            .UseInMemoryDatabase(databaseName).AddInterceptors(interceptors).Options, null);
    }

    [SqlServerIntegrationTheory]
    [MemberData(nameof(CatalogsWithRemovableTranslations))]
    public async Task SqlServerTrackedTranslationRemoval_RemovesOnlyRequestedLocale(CatalogCase catalog)
    {
        var connectionString = await GetValidatedSqlConnectionStringAsync();
        await RunWithCatalogFixtureAsync(catalog, connectionString, async () =>
        {
            var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(connectionString).Options;
            await AssertTranslationRemovalAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
                .UseSqlServer(connectionString).AddInterceptors(interceptors).Options, connectionString);
        });
    }

    [SqlServerIntegrationFact]
    public async Task SqlServerPartyTypeFixtureCleanup_RestoresOwnedHiddenRowAfterPartialFailure()
    {
        var connectionString = await GetValidatedSqlConnectionStringAsync();
        PartyTypeFixtureSnapshot? beforeFailure = null;

        var error = await Record.ExceptionAsync(() => RunWithCatalogFixtureAsync(
            CatalogCases.All.Single(catalog => catalog.Name == "PartyType"),
            connectionString,
            async () =>
            {
                beforeFailure = await ReadPartyTypeFixtureSnapshotAsync(connectionString);
                await AssertPartyTypeHiddenFromApplicationReadsAsync(connectionString, beforeFailure.Id);

                var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(connectionString).Options;
                await using var context = new GeritDbContext(options);
                var fixture = await context.PartyTypes.IgnoreQueryFilters()
                    .Include(entity => entity.Translations)
                    .SingleAsync(entity => entity.Id == beforeFailure.Id);
                fixture.Activate(PartyTypeFixtureCreatedBy);
                var failureSuffix = Guid.NewGuid().ToString("N");
                var failureName = $"Graph Risk Original partial failure {failureSuffix}";
                await using (var mutationContext = new GeritDbContext(options))
                {
                    mutationContext.PartyTypeTranslations.AddRange(
                        new PartyTypeTranslationsEntity(fixture.Id, "en-US", failureName, PartyTypeFixtureOwner),
                        new PartyTypeTranslationsEntity(fixture.Id, "pt-BR", $"{failureName} pt-BR", PartyTypeFixtureOwner),
                        new PartyTypeTranslationsEntity(fixture.Id, "pt-PT", $"{failureName} pt-PT", PartyTypeFixtureOwner));
                    await mutationContext.SaveChangesAsync();
                    var translation = await mutationContext.PartyTypeTranslations
                        .SingleAsync(item => item.PartyTypeId == fixture.Id && item.LanguageCode == "en-US");
                    translation.Update($"Graph Risk Partial Failure {failureSuffix}", PartyTypeFixtureOwner);
                    await mutationContext.SaveChangesAsync();
                }
                await AssertPartyTypeHiddenFromApplicationReadsAsync(connectionString, fixture.Id);

                // Simulate failure after fixture mutation but before a caller assigns its entity ID.
                throw new PartyTypeFixtureControlledFailureException();
            }));

        Assert.True(error is PartyTypeFixtureControlledFailureException, error?.ToString());
        Assert.NotNull(beforeFailure);

        var afterFailure = await ReadPartyTypeFixtureSnapshotAsync(connectionString);
        Assert.Equal(beforeFailure.Id, afterFailure.Id);
        Assert.Equal(beforeFailure.CreatedAt, afterFailure.CreatedAt);
        Assert.Equal(beforeFailure.CreatedBy, afterFailure.CreatedBy);
        Assert.False(afterFailure.IsActive);
        Assert.True(afterFailure.IsDeleted);
        Assert.Null(afterFailure.ModifiedBy);
        Assert.Null(afterFailure.ModifiedAt);
        AssertPartyTypeFixtureTranslationsRestored(afterFailure.Translations);
        await AssertPartyTypeHiddenFromApplicationReadsAsync(connectionString, afterFailure.Id);

        await using (var fixtureLock = await AcquirePartyTypeFixtureLockAsync(
                         CatalogCases.All.Single(catalog => catalog.Name == "PartyType"), connectionString))
        {
            Assert.NotNull(fixtureLock);
        }

        await RunWithCatalogFixtureAsync(
            CatalogCases.All.Single(catalog => catalog.Name == "PartyType"),
            connectionString,
            async () =>
            {
                var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(connectionString).Options;
                await CharacterizeAsync(CatalogCases.All.Single(catalog => catalog.Name == "PartyType"), options,
                    interceptors => new DbContextOptionsBuilder<GeritDbContext>()
                        .UseSqlServer(connectionString).AddInterceptors(interceptors).Options, connectionString);
            });

        var afterNormalRun = await ReadPartyTypeFixtureSnapshotAsync(connectionString);
        Assert.Equal(afterFailure.Id, afterNormalRun.Id);
        AssertPartyTypeFixtureTranslationsRestored(afterNormalRun.Translations);
        await AssertPartyTypeHiddenFromApplicationReadsAsync(connectionString, afterNormalRun.Id);
    }

    private static async Task AssertTranslationMutationAsync(
        CatalogCase catalog,
        DbContextOptions<GeritDbContext> seedOptions,
        Func<IInterceptor[], DbContextOptions<GeritDbContext>> updateOptionsFactory,
        string? sqlConnectionString)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var code = catalog.ReusableFixtureCode ?? $"GR-{suffix}";
        var originalName = $"Graph Risk Original {suffix}";
        var updatedPortugueseName = $"Graph Risk updated pt-PT {suffix}";
        var spanishName = $"Graph Risk Spanish {suffix}";
        var id = 0;
        try
        {
            await using (var seed = new GeritDbContext(seedOptions))
            {
                var entity = await catalog.CreateAsync(seed, code, originalName);
                id = catalog.Id(entity);
            }

            var saveCapture = new GraphSaveCapture();
            var commandCapture = new GraphCommandCapture();
            await using (var updateContext = new GeritDbContext(updateOptionsFactory([saveCapture, commandCapture])))
            {
                var repository = catalog.Repository(updateContext);
                var entity = await catalog.ReadForUpdateAsync(repository, id);
                Assert.NotNull(entity);
                var rootEntry = updateContext.Entry(entity);
                Assert.Equal(EntityState.Unchanged, rootEntry.State);

                catalog.UpdateTranslations(entity, updatedPortugueseName, spanishName);
                catalog.AddTranslation(entity, "es-ES", spanishName);
                Assert.Equal(EntityState.Unchanged, rootEntry.State);
                var translationEntries = updateContext.ChangeTracker.Entries()
                    .Where(entry => entry.Entity.GetType().Name.EndsWith("TranslationsEntity", StringComparison.Ordinal))
                    .ToArray();
                Assert.Single(translationEntries.Where(entry => entry.State == EntityState.Modified));
                Assert.Single(translationEntries.Where(entry => entry.State == EntityState.Added));
                Assert.Empty(translationEntries.Where(entry => entry.State == EntityState.Deleted));

                Assert.True(await catalog.UpdateAsync(repository, entity));
                Assert.False(saveCapture.RootWasModified);
                Assert.True(saveCapture.AnyTranslationWasModified);
                if (sqlConnectionString is not null)
                {
                    Assert.Contains(commandCapture.Commands, command => command.Contains(catalog.TranslationUpdateSql, StringComparison.OrdinalIgnoreCase));
                    Assert.Contains(commandCapture.Commands, command => command.Contains(catalog.TranslationInsertSql, StringComparison.OrdinalIgnoreCase));
                    Assert.DoesNotContain(commandCapture.Commands, command => command.Contains(catalog.TranslationDeleteSql, StringComparison.OrdinalIgnoreCase));
                }
            }

            await using var verification = new GeritDbContext(seedOptions);
            var translations = await catalog.ReadTranslationsAsync(verification, id);
            Assert.Equal(originalName, translations["en-US"]);
            Assert.Equal($"{originalName} pt-BR", translations["pt-BR"]);
            Assert.Equal(updatedPortugueseName, translations["pt-PT"]);
            Assert.Equal(spanishName, translations["es-ES"]);
        }
        finally
        {
            if (sqlConnectionString is not null && id != 0)
                await catalog.DeleteOwnedFixtureAsync(sqlConnectionString, id, code);
        }
    }

    private static async Task AssertTranslationRemovalAsync(
        CatalogCase catalog,
        DbContextOptions<GeritDbContext> seedOptions,
        Func<IInterceptor[], DbContextOptions<GeritDbContext>> updateOptionsFactory,
        string? sqlConnectionString)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var code = catalog.ReusableFixtureCode ?? $"GR-REMOVE-{suffix}";
        var originalName = $"Graph Risk Original {suffix}";
        var id = 0;
        try
        {
            await using (var seed = new GeritDbContext(seedOptions))
            {
                var entity = await catalog.CreateAsync(seed, code, originalName);
                id = catalog.Id(entity);
            }

            var saveCapture = new GraphSaveCapture();
            var commandCapture = new GraphCommandCapture();
            await using (var updateContext = new GeritDbContext(updateOptionsFactory([saveCapture, commandCapture])))
            {
                var repository = catalog.Repository(updateContext);
                var entity = await catalog.ReadForUpdateAsync(repository, id);
                Assert.NotNull(entity);
                var rootEntry = updateContext.Entry(entity);
                var removedTranslation = catalog.TranslationToRemove!(entity);
                var translationEntry = updateContext.Entry(removedTranslation);
                Assert.Equal(EntityState.Unchanged, rootEntry.State);
                Assert.Equal(EntityState.Unchanged, translationEntry.State);

                catalog.RemoveTranslation!(entity);
                Assert.Equal(EntityState.Unchanged, rootEntry.State);
                Assert.Equal(EntityState.Unchanged, translationEntry.State);
                Assert.True(await catalog.UpdateAsync(repository, entity));
                Assert.False(saveCapture.RootWasModified);
                Assert.False(saveCapture.AnyTranslationWasModified);
                Assert.True(saveCapture.AnyTranslationWasDeleted);
                if (sqlConnectionString is not null)
                {
                    Assert.Contains(commandCapture.Commands, command => command.Contains(catalog.TranslationDeleteSql!, StringComparison.OrdinalIgnoreCase));
                    Assert.DoesNotContain(commandCapture.Commands, command => command.Contains(catalog.RootUpdateSql, StringComparison.OrdinalIgnoreCase));
                }
            }

            await using var verification = new GeritDbContext(seedOptions);
            var translations = await catalog.ReadTranslationsAsync(verification, id);
            Assert.Equal(originalName, translations["en-US"]);
            Assert.Equal($"{originalName} pt-PT", translations["pt-PT"]);
            Assert.False(translations.ContainsKey("pt-BR"));
        }
        finally
        {
            if (sqlConnectionString is not null && id != 0)
                await catalog.DeleteOwnedFixtureAsync(sqlConnectionString, id, code);
        }
    }

    private static async Task CharacterizeAsync(
        CatalogCase catalog,
        DbContextOptions<GeritDbContext> seedOptions,
        Func<IInterceptor[], DbContextOptions<GeritDbContext>> updateOptionsFactory,
        string? sqlConnectionString)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var code = catalog.ReusableFixtureCode ?? $"GR-{suffix}";
        var originalName = $"Graph Risk Original {suffix}";
        var concurrentName = $"Graph Risk Concurrent {suffix}";
        var options = seedOptions;
        var id = 0;
        var translationId = 0;
        var createdBy = 0;
        var createdAt = default(DateTime);
        try
        {
            await using (var seed = new GeritDbContext(options))
            {
                var entity = await catalog.CreateAsync(seed, code, originalName);
                id = catalog.Id(entity);
                translationId = catalog.TranslationId(entity);
                createdBy = ReadProperty<int>(entity, "CreatedBy");
                createdAt = ReadProperty<DateTime>(entity, "CreatedAt");
            }

            var saveCapture = new GraphSaveCapture();
            var commandCapture = new GraphCommandCapture();
            options = updateOptionsFactory([saveCapture, commandCapture]);
            await using var updateContext = new GeritDbContext(options);
            var repository = catalog.Repository(updateContext);
            var detached = await catalog.ReadForUpdateAsync(repository, id);
            Assert.NotNull(detached);
            Assert.Equal(originalName, catalog.TranslationName(detached!));
            Assert.NotEqual(EntityState.Detached, updateContext.Entry(detached!).State);

            await using (var concurrentContext = new GeritDbContext(seedOptions))
            {
                await catalog.UpdateTranslationAsync(concurrentContext, translationId, concurrentName);
            }

            catalog.Deactivate(detached!);
            Assert.True(await catalog.UpdateAsync(repository, detached!));
            Assert.True(saveCapture.RootWasModified, "Lifecycle update should persist the root state.");
            Assert.False(saveCapture.AnyTranslationWasModified, "A lifecycle-only update must not modify the included translation.");
            if (sqlConnectionString is not null)
                Assert.DoesNotContain(commandCapture.Commands, command => command.Contains(catalog.TranslationUpdateSql, StringComparison.OrdinalIgnoreCase));

            if (catalog.Name != "PartyType")
            {
                catalog.Activate(detached!);
                Assert.True(await catalog.UpdateAsync(repository, detached!));
                Assert.True(saveCapture.RootWasModified);
                Assert.False(saveCapture.AnyTranslationWasModified);
            }

            catalog.Delete(detached!);
            Assert.True(await catalog.UpdateAsync(repository, detached!));
            Assert.True(saveCapture.RootWasModified);
            Assert.False(saveCapture.AnyTranslationWasModified);
            if (sqlConnectionString is not null)
                Assert.DoesNotContain(commandCapture.Commands, command => command.Contains(catalog.TranslationUpdateSql, StringComparison.OrdinalIgnoreCase));

            await using var verification = new GeritDbContext(seedOptions);
            Assert.Equal(concurrentName, await catalog.ReadTranslationNameAsync(verification, translationId));
            var persisted = await catalog.ReadEntityIncludingDeletedAsync(verification, id);
            Assert.NotNull(persisted);
            Assert.False(ReadProperty<bool>(persisted, "IsActive"));
            Assert.True(ReadProperty<bool>(persisted, "IsDeleted"));
            Assert.Equal(createdBy, ReadProperty<int>(persisted, "CreatedBy"));
            Assert.Equal(createdAt, ReadProperty<DateTime>(persisted, "CreatedAt"));
            Assert.Equal(1, ReadProperty<int?>(persisted, "ModifiedBy"));
        }
        finally
        {
            if (sqlConnectionString is not null && id != 0)
                await catalog.DeleteOwnedFixtureAsync(sqlConnectionString, id, code);
        }
    }

    private static T ReadProperty<T>(object entity, string propertyName) =>
        (T)entity.GetType().GetProperty(propertyName)!.GetValue(entity)!;

    public sealed class CatalogCase
    {
        public required string Name { get; init; }
        public required string TranslationUpdateSql { get; init; }
        public required string TranslationInsertSql { get; init; }
        public required string TranslationDeleteSql { get; init; }
        public required string RootUpdateSql { get; init; }
        public required Func<GeritDbContext, string, string, Task<object>> CreateAsync { get; init; }
        public required Func<object, int> Id { get; init; }
        public required Func<object, int> TranslationId { get; init; }
        public required Func<object, string?> TranslationName { get; init; }
        public required Func<object, object> Repository { get; init; }
        public required Func<object, int, Task<object?>> ReadForUpdateAsync { get; init; }
        public required Func<GeritDbContext, int, Task<object?>> ReadEntityIncludingDeletedAsync { get; init; }
        public required Func<GeritDbContext, int, Task<IReadOnlyDictionary<string, string?>>> ReadTranslationsAsync { get; init; }
        public required Action<object, string, string> AddTranslation { get; init; }
        public required Action<object> Activate { get; init; }
        public required Action<object> Deactivate { get; init; }
        public required Action<object> Delete { get; init; }
        public required Action<object, string, string> UpdateTranslations { get; init; }
        public Action<object>? RemoveTranslation { get; init; }
        public Func<object, object>? TranslationToRemove { get; init; }
        public required Func<object, object, Task<bool>> UpdateAsync { get; init; }
        public required Func<GeritDbContext, int, string, Task> UpdateTranslationAsync { get; init; }
        public required Func<GeritDbContext, int, Task<string?>> ReadTranslationNameAsync { get; init; }
        public required Func<string, int, string, Task> DeleteOwnedFixtureAsync { get; init; }
        public string? ReusableFixtureCode { get; init; }
    }

    private static class CatalogCases
    {
        public static IReadOnlyList<CatalogCase> All { get; } = [
            AcquisitionSourceType(), AddressType(), DocumentType(), FileType(), PartyType(), StatusDomain(), Plan()];

        private static CatalogCase AcquisitionSourceType() => new()
        {
            Name = "AcquisitionSourceType",
            TranslationUpdateSql = "UPDATE [dbo].[AcquisitionSourceTypeTranslations]",
            TranslationInsertSql = "INSERT INTO [dbo].[AcquisitionSourceTypeTranslations]",
            TranslationDeleteSql = "DELETE FROM [dbo].[AcquisitionSourceTypeTranslations]",
            RootUpdateSql = "UPDATE [dbo].[AcquisitionSourceTypes]",
            CreateAsync = async (db, code, name) => { var e = new AcquisitionSourceTypeEntity(code, 1); e.AddTranslation(new(0, "en-US", name, "fixture")); e.AddTranslation(new(0, "pt-BR", $"{name} pt-BR", "fixture")); e.AddTranslation(new(0, "pt-PT", $"{name} pt-PT", "fixture")); await new AcquisitionSourceTypeDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((AcquisitionSourceTypeEntity)e).Id,
            TranslationId = e => ((AcquisitionSourceTypeEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Id,
            TranslationName = e => ((AcquisitionSourceTypeEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Name,
            Repository = db => new AcquisitionSourceTypeDataRepository((GeritDbContext)db),
            ReadForUpdateAsync = async (r, id) => await ((AcquisitionSourceTypeDataRepository)r).GetByIdForUpdateAsync(id, default),
            ReadEntityIncludingDeletedAsync = async (db, id) => await db.AcquisitionSourceTypes.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id),
            ReadTranslationsAsync = async (db, id) => await db.AcquisitionSourceTypeTranslations.AsNoTracking().Where(x => x.AcquisitionSourceTypeId == id).ToDictionaryAsync(x => x.LanguageCode!, x => x.Name),
            AddTranslation = (entity, language, name) => ((AcquisitionSourceTypeEntity)entity).AddTranslation(new(((AcquisitionSourceTypeEntity)entity).Id, language, name, "fixture")),
            Activate = e => ((AcquisitionSourceTypeEntity)e).Activate(1),
            Deactivate = e => ((AcquisitionSourceTypeEntity)e).Deactivate(1),
            Delete = e => ((AcquisitionSourceTypeEntity)e).Delete(1),
            UpdateTranslations = (e, name, _) => ((AcquisitionSourceTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-PT").Update(name, "updated fixture"),
            UpdateAsync = async (r, e) => await ((AcquisitionSourceTypeDataRepository)r).UpdateAsync((AcquisitionSourceTypeEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.AcquisitionSourceTypeTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.AcquisitionSourceTypeTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "AcquisitionSourceTypeTranslations", "AcquisitionSourceTypeId", "AcquisitionSourceTypes", id, code)
        };

        private static CatalogCase AddressType() => new()
        {
            Name = "AddressType",
            TranslationUpdateSql = "UPDATE [dbo].[AddressTypeTranslations]",
            TranslationInsertSql = "INSERT INTO [dbo].[AddressTypeTranslations]",
            TranslationDeleteSql = "DELETE FROM [dbo].[AddressTypeTranslations]",
            RootUpdateSql = "UPDATE [dbo].[AddressTypes]",
            CreateAsync = async (db, code, name) => { var e = new AddressTypeEntity(code, 1); e.AddTranslation(new(0, "en-US", name, "fixture")); e.AddTranslation(new(0, "pt-BR", $"{name} pt-BR", "fixture")); e.AddTranslation(new(0, "pt-PT", $"{name} pt-PT", "fixture")); await new AddressTypeDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((AddressTypeEntity)e).Id,
            TranslationId = e => ((AddressTypeEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Id,
            TranslationName = e => ((AddressTypeEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Name,
            Repository = db => new AddressTypeDataRepository((GeritDbContext)db),
            ReadForUpdateAsync = async (r, id) => await ((AddressTypeDataRepository)r).GetByIdForUpdateAsync(id, default),
            ReadEntityIncludingDeletedAsync = async (db, id) => await db.AddressTypes.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id),
            ReadTranslationsAsync = async (db, id) => await db.AddressTypeTranslations.AsNoTracking().Where(x => x.AddressTypeId == id).ToDictionaryAsync(x => x.LanguageCode!, x => x.Name),
            AddTranslation = (entity, language, name) => ((AddressTypeEntity)entity).AddTranslation(new(((AddressTypeEntity)entity).Id, language, name, "fixture")),
            Activate = e => ((AddressTypeEntity)e).Activate(1),
            Deactivate = e => ((AddressTypeEntity)e).Deactivate(1),
            Delete = e => ((AddressTypeEntity)e).Delete(1),
            UpdateTranslations = (e, name, _) => ((AddressTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-PT").Update(name, "updated fixture"),
            UpdateAsync = async (r, e) => await ((AddressTypeDataRepository)r).UpdateAsync((AddressTypeEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.AddressTypeTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.AddressTypeTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "AddressTypeTranslations", "AddressTypeId", "AddressTypes", id, code)
        };

        private static CatalogCase DocumentType() => new()
        {
            Name = "DocumentType",
            TranslationUpdateSql = "UPDATE [dbo].[DocumentTypeTranslations]",
            TranslationInsertSql = "INSERT INTO [dbo].[DocumentTypeTranslations]",
            TranslationDeleteSql = "DELETE FROM [dbo].[DocumentTypeTranslations]",
            RootUpdateSql = "UPDATE [dbo].[DocumentTypes]",
            CreateAsync = async (db, code, name) => { var e = new DocumentTypeEntity(code, 1); e.Translations.Add(new(0, "en-US", name, "fixture")); e.Translations.Add(new(0, "pt-BR", $"{name} pt-BR", "fixture")); e.Translations.Add(new(0, "pt-PT", $"{name} pt-PT", "fixture")); await new DocumentTypeDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((DocumentTypeEntity)e).Id,
            TranslationId = e => ((DocumentTypeEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Id,
            TranslationName = e => ((DocumentTypeEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Name,
            Repository = db => new DocumentTypeDataRepository((GeritDbContext)db),
            ReadForUpdateAsync = async (r, id) => await ((DocumentTypeDataRepository)r).GetByIdForUpdateAsync(id, default),
            ReadEntityIncludingDeletedAsync = async (db, id) => await db.DocumentTypes.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id),
            ReadTranslationsAsync = async (db, id) => await db.DocumentTypeTranslations.AsNoTracking().Where(x => x.DocumentTypeId == id).ToDictionaryAsync(x => x.LanguageCode!, x => x.Name),
            AddTranslation = (entity, language, name) => ((DocumentTypeEntity)entity).Translations.Add(new(((DocumentTypeEntity)entity).Id, language, name, "fixture")),
            Activate = e => ((DocumentTypeEntity)e).Activate(1),
            Deactivate = e => ((DocumentTypeEntity)e).Deactivate(1),
            Delete = e => ((DocumentTypeEntity)e).Delete(1),
            UpdateTranslations = (e, name, _) => ((DocumentTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-PT").Update(name, "updated fixture"),
            TranslationToRemove = e => ((DocumentTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-BR"),
            RemoveTranslation = e => ((DocumentTypeEntity)e).Translations.Remove(((DocumentTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-BR")),
            UpdateAsync = async (r, e) => await ((DocumentTypeDataRepository)r).UpdateAsync((DocumentTypeEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.DocumentTypeTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.DocumentTypeTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "DocumentTypeTranslations", "DocumentTypeId", "DocumentTypes", id, code)
        };

        private static CatalogCase FileType() => new()
        {
            Name = "FileType",
            TranslationUpdateSql = "UPDATE [dbo].[FileTypeTranslations]",
            TranslationInsertSql = "INSERT INTO [dbo].[FileTypeTranslations]",
            TranslationDeleteSql = "DELETE FROM [dbo].[FileTypeTranslations]",
            RootUpdateSql = "UPDATE [dbo].[FileTypes]",
            CreateAsync = async (db, code, name) => { var e = new FileTypeEntity("application/x-graph-risk", ".grisk", code, 1); e.Translations.Add(new(0, "en-US", name, "fixture")); e.Translations.Add(new(0, "pt-BR", $"{name} pt-BR", "fixture")); e.Translations.Add(new(0, "pt-PT", $"{name} pt-PT", "fixture")); await new FileTypeDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((FileTypeEntity)e).Id,
            TranslationId = e => ((FileTypeEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Id,
            TranslationName = e => ((FileTypeEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Name,
            Repository = db => new FileTypeDataRepository((GeritDbContext)db),
            ReadForUpdateAsync = async (r, id) => await ((FileTypeDataRepository)r).GetByIdForUpdateAsync(id, default),
            ReadEntityIncludingDeletedAsync = async (db, id) => await db.FileTypes.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id),
            ReadTranslationsAsync = async (db, id) => await db.FileTypeTranslations.AsNoTracking().Where(x => x.FileTypeId == id).ToDictionaryAsync(x => x.LanguageCode!, x => x.Name),
            AddTranslation = (entity, language, name) => ((FileTypeEntity)entity).Translations.Add(new(((FileTypeEntity)entity).Id, language, name, "fixture")),
            Activate = e => ((FileTypeEntity)e).Activate(1),
            Deactivate = e => ((FileTypeEntity)e).Deactivate(1),
            Delete = e => ((FileTypeEntity)e).Delete(1),
            UpdateTranslations = (e, name, _) => ((FileTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-PT").Update(name, "updated fixture"),
            UpdateAsync = async (r, e) => await ((FileTypeDataRepository)r).UpdateAsync((FileTypeEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.FileTypeTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.FileTypeTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "FileTypeTranslations", "FileTypeId", "FileTypes", id, code)
        };

        private static CatalogCase PartyType() => new()
        {
            Name = "PartyType",
            ReusableFixtureCode = PartyTypeFixtureCode,
            TranslationUpdateSql = "UPDATE [dbo].[PartyTypeTranslations]",
            TranslationInsertSql = "INSERT INTO [dbo].[PartyTypeTranslations]",
            TranslationDeleteSql = "DELETE FROM [dbo].[PartyTypeTranslations]",
            RootUpdateSql = "UPDATE [dbo].[PartyTypes]",
            CreateAsync = async (db, code, name) =>
            {
                if (db.Database.IsSqlServer())
                {
                    var reusable = await db.PartyTypes.IgnoreQueryFilters()
                        .Include(x => x.Translations)
                        .SingleAsync(x => x.Code == PartyTypeFixtureCode);
                    if (reusable.Translations.Count == 0)
                    {
                        reusable.Translations.Add(new(reusable.Id, "en-US", name, PartyTypeFixtureOwner));
                        reusable.Translations.Add(new(reusable.Id, "pt-BR", $"{name} pt-BR", PartyTypeFixtureOwner));
                        reusable.Translations.Add(new(reusable.Id, "pt-PT", $"{name} pt-PT", PartyTypeFixtureOwner));
                    }
                    else
                    {
                        reusable.Translations.Single(x => x.LanguageCode == "en-US").Update(name, PartyTypeFixtureOwner);
                        reusable.Translations.Single(x => x.LanguageCode == "pt-BR").Update($"{name} pt-BR", PartyTypeFixtureOwner);
                        reusable.Translations.Single(x => x.LanguageCode == "pt-PT").Update($"{name} pt-PT", PartyTypeFixtureOwner);
                    }
                    await db.SaveChangesAsync();
                    return reusable;
                }

                var entity = new PartyTypeEntity(code, 1);
                entity.Translations.Add(new(0, "en-US", name, "fixture"));
                entity.Translations.Add(new(0, "pt-BR", $"{name} pt-BR", "fixture"));
                entity.Translations.Add(new(0, "pt-PT", $"{name} pt-PT", "fixture"));
                await new PartyTypeDataRepository(db).AddAsync(entity, default);
                return entity;
            },
            Id = e => ((PartyTypeEntity)e).Id,
            TranslationId = e => ((PartyTypeEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Id,
            TranslationName = e => ((PartyTypeEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Name,
            Repository = db => db,
            ReadForUpdateAsync = async (r, id) =>
            {
                var context = (GeritDbContext)r;
                return await context.PartyTypes.IgnoreQueryFilters().AsTracking()
                    .Include(entity => entity.Translations)
                    .SingleOrDefaultAsync(entity => entity.Id == checked((byte)id));
            },
            ReadEntityIncludingDeletedAsync = async (db, id) => await db.PartyTypes.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id),
            ReadTranslationsAsync = async (db, id) => await db.PartyTypeTranslations.AsNoTracking().Where(x => x.PartyTypeId == id).ToDictionaryAsync(x => x.LanguageCode!, x => x.Name),
            AddTranslation = (entity, language, name) => ((PartyTypeEntity)entity).Translations.Add(new(((PartyTypeEntity)entity).Id, language, name, PartyTypeFixtureOwner)),
            Activate = e => ((PartyTypeEntity)e).Activate(1),
            Deactivate = e => ((PartyTypeEntity)e).Deactivate(1),
            Delete = e => ((PartyTypeEntity)e).Delete(1),
            UpdateTranslations = (e, name, _) => ((PartyTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-PT").Update(name, "__GERIT_GRAPH_RISK_PARTYTYPE_OWNER_V1__"),
            TranslationToRemove = e => ((PartyTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-BR"),
            RemoveTranslation = e => ((PartyTypeEntity)e).Translations.Remove(((PartyTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-BR")),
            UpdateAsync = async (r, e) => await new PartyTypeDataRepository((GeritDbContext)r).UpdateAsync((PartyTypeEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.PartyTypeTranslations.SingleAsync(x => x.Id == id); e.Update(name, "__GERIT_GRAPH_RISK_PARTYTYPE_OWNER_V1__"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.PartyTypeTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = (cs, id, code) => ResetPartyTypeFixtureAsync(cs, id, code)
        };

        private static CatalogCase StatusDomain() => new()
        {
            Name = "StatusDomain",
            TranslationUpdateSql = "UPDATE [dbo].[StatusDomainTranslations]",
            TranslationInsertSql = "INSERT INTO [dbo].[StatusDomainTranslations]",
            TranslationDeleteSql = "DELETE FROM [dbo].[StatusDomainTranslations]",
            RootUpdateSql = "UPDATE [dbo].[StatusDomains]",
            CreateAsync = async (db, code, name) => { var e = new StatusDomainEntity(code, 1); e.Translations.Add(new(0, "en-US", name, "fixture")); e.Translations.Add(new(0, "pt-BR", $"{name} pt-BR", "fixture")); e.Translations.Add(new(0, "pt-PT", $"{name} pt-PT", "fixture")); await new StatusDomainDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((StatusDomainEntity)e).Id,
            TranslationId = e => ((StatusDomainEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Id,
            TranslationName = e => ((StatusDomainEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Name,
            Repository = db => new StatusDomainDataRepository((GeritDbContext)db),
            ReadForUpdateAsync = async (r, id) => await ((StatusDomainDataRepository)r).GetByIdForUpdateAsync(id, default),
            ReadEntityIncludingDeletedAsync = async (db, id) => await db.StatusDomains.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id),
            ReadTranslationsAsync = async (db, id) => await db.StatusDomainTranslations.AsNoTracking().Where(x => x.StatusDomainId == id).ToDictionaryAsync(x => x.LanguageCode!, x => x.Name),
            AddTranslation = (entity, language, name) => ((StatusDomainEntity)entity).Translations.Add(new(((StatusDomainEntity)entity).Id, language, name, "fixture")),
            Activate = e => ((StatusDomainEntity)e).Activate(1),
            Deactivate = e => ((StatusDomainEntity)e).Deactivate(1),
            Delete = e => ((StatusDomainEntity)e).Delete(1),
            UpdateTranslations = (e, name, _) => ((StatusDomainEntity)e).Translations.Single(x => x.LanguageCode == "pt-PT").Update(name, "updated fixture"),
            TranslationToRemove = e => ((StatusDomainEntity)e).Translations.Single(x => x.LanguageCode == "pt-BR"),
            RemoveTranslation = e => ((StatusDomainEntity)e).Translations.Remove(((StatusDomainEntity)e).Translations.Single(x => x.LanguageCode == "pt-BR")),
            UpdateAsync = async (r, e) => await ((StatusDomainDataRepository)r).UpdateAsync((StatusDomainEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.StatusDomainTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.StatusDomainTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "StatusDomainTranslations", "StatusDomainId", "StatusDomains", id, code)
        };

        private static CatalogCase Plan() => new()
        {
            Name = "Plan",
            TranslationUpdateSql = "UPDATE [dbo].[SubscriptionPlanTranslations]",
            TranslationInsertSql = "INSERT INTO [dbo].[SubscriptionPlanTranslations]",
            TranslationDeleteSql = "DELETE FROM [dbo].[SubscriptionPlanTranslations]",
            RootUpdateSql = "UPDATE [dbo].[SubscriptionPlans]",
            CreateAsync = async (db, code, name) => { var e = new SubscriptionPlanEntity(code, null, null, null, null, "EUR", 1, 1, 1); e.AddTranslation(new(0, "en-US", name, "fixture")); e.AddTranslation(new(0, "pt-BR", $"{name} pt-BR", "fixture")); e.AddTranslation(new(0, "pt-PT", $"{name} pt-PT", "fixture")); await new PlanDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((SubscriptionPlanEntity)e).Id,
            TranslationId = e => ((SubscriptionPlanEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Id,
            TranslationName = e => ((SubscriptionPlanEntity)e).Translations.Single(x => x.LanguageCode == "en-US").Name,
            Repository = db => new PlanDataRepository((GeritDbContext)db),
            ReadForUpdateAsync = async (r, id) => await ((PlanDataRepository)r).GetByIdForUpdateAsync(id, default),
            ReadEntityIncludingDeletedAsync = async (db, id) => await db.SubscriptionPlans.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id),
            ReadTranslationsAsync = async (db, id) => await db.SubscriptionPlanTranslations.AsNoTracking().Where(x => x.SubscriptionPlanId == id).ToDictionaryAsync(x => x.LanguageCode!, x => x.Name),
            AddTranslation = (entity, language, name) => ((SubscriptionPlanEntity)entity).AddTranslation(new(((SubscriptionPlanEntity)entity).Id, language, name, "fixture")),
            Activate = e => ((SubscriptionPlanEntity)e).Activate(1),
            Deactivate = e => ((SubscriptionPlanEntity)e).Deactivate(1),
            Delete = e => ((SubscriptionPlanEntity)e).Delete(1),
            UpdateTranslations = (e, name, _) => ((SubscriptionPlanEntity)e).Translations.Single(x => x.LanguageCode == "pt-PT").Update(name, "updated fixture"),
            UpdateAsync = async (r, e) => await ((PlanDataRepository)r).UpdateAsync((SubscriptionPlanEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.SubscriptionPlanTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.SubscriptionPlanTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "SubscriptionPlanTranslations", "SubscriptionPlanId", "SubscriptionPlans", id, code)
        };
    }

    private static async Task DeleteAsync(string connectionString, string translationTable, string foreignKey, string rootTable, int id, string code)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SET XACT_ABORT ON;
            BEGIN TRY
                BEGIN TRANSACTION;
                IF NOT EXISTS (SELECT 1 FROM dbo.[{rootTable}] WHERE Id = @id AND Code = @code)
                    THROW 51000, 'Fixture ownership check failed before translation cleanup.', 1;
                DELETE FROM dbo.[{translationTable}]
                WHERE [{foreignKey}] = @id
                  AND EXISTS (SELECT 1 FROM dbo.[{rootTable}] WHERE Id = @id AND Code = @code);
                DELETE FROM dbo.[{rootTable}] WHERE Id = @id AND Code = @code;
                IF @@ROWCOUNT <> 1
                    THROW 51001, 'Fixture root cleanup did not delete exactly one owned row.', 1;
                COMMIT TRANSACTION;
            END TRY
            BEGIN CATCH
                IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
                THROW;
            END CATCH;
            """;
        command.Parameters.AddWithValue("@id", id);
        command.Parameters.AddWithValue("@code", code);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<string> GetValidatedSqlConnectionStringAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("GERIT_RLS_TEST_CONNECTIONSTRING")
            ?? throw new InvalidOperationException("GERIT_RLS_TEST_CONNECTIONSTRING is required.");
        var connection = new SqlConnectionStringBuilder(connectionString);
        Assert.Contains("82.29.172.68", connection.DataSource, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("tgerit", connection.InitialCatalog);
        await using var preflight = new SqlConnection(connectionString);
        await preflight.OpenAsync();
        await using var command = preflight.CreateCommand();
        command.CommandText = "SELECT DB_NAME()";
        Assert.Equal("tgerit", await command.ExecuteScalarAsync());
        return connectionString;
    }

    private static async Task RunWithCatalogFixtureAsync(CatalogCase catalog, string connectionString, Func<Task> action)
    {
        if (catalog.Name != "PartyType")
        {
            await action();
            return;
        }

        var fixtureLock = await AcquirePartyTypeFixtureLockAsync(catalog, connectionString)
            ?? throw new InvalidOperationException("The PartyType SQL fixture lock was not acquired.");
        try
        {
            await PreparePartyTypeFixtureAsync(connectionString);
            var snapshot = await ReadPartyTypeFixtureSnapshotAsync(connectionString);
            await AssertPartyTypeHiddenFromApplicationReadsAsync(connectionString, snapshot.Id);
            await action();
        }
        finally
        {
            try
            {
                await RestorePartyTypeFixtureIfOwnedAsync(connectionString);
            }
            finally
            {
                // Restoration is completed and asserted before releasing the session-owned lock.
                await fixtureLock.DisposeAsync();
            }
        }
    }

    private static async Task RestorePartyTypeFixtureIfOwnedAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM dbo.PartyTypes root
            WHERE root.Code = @code
              AND root.CreatedBy = @createdBy
              AND (SELECT COUNT(*) FROM dbo.PartyTypeTranslations translation
                   WHERE translation.PartyTypeId = root.Id
                     AND translation.Description = @owner
                     AND translation.LanguageCode IN (N'en-US', N'pt-BR', N'pt-PT')) BETWEEN 0 AND 3
              AND NOT EXISTS (SELECT 1 FROM dbo.PartyTypeTranslations translation
                              WHERE translation.PartyTypeId = root.Id
                                AND (translation.Description IS NULL OR translation.LanguageCode IS NULL
                                  OR NOT ((translation.Description = @owner
                                           AND translation.LanguageCode IN (N'en-US', N'pt-BR', N'pt-PT', N'es-ES'))
                                       OR (translation.LanguageCode = N'es-ES'
                                           AND translation.Description = N'fixture'
                                           AND translation.Name LIKE N'Graph Risk Spanish %'))));
            """;
        command.Parameters.AddWithValue("@code", PartyTypeFixtureCode);
        command.Parameters.Add("@createdBy", SqlDbType.Int).Value = PartyTypeFixtureCreatedBy;
        command.Parameters.AddWithValue("@owner", PartyTypeFixtureOwner);
        var ownedCount = Convert.ToInt32(await command.ExecuteScalarAsync());

        command.Parameters.Clear();
        command.CommandText = """
            SELECT COUNT(*),
                   (SELECT COUNT(*) FROM dbo.PartyTypeTranslations translation
                    JOIN dbo.PartyTypes parent ON parent.Id = translation.PartyTypeId WHERE parent.Code = @code),
                   (SELECT COUNT(*) FROM dbo.PartyTypeTranslations translation
                    JOIN dbo.PartyTypes parent ON parent.Id = translation.PartyTypeId
                    WHERE parent.Code = @code AND translation.Description = @owner),
                   (SELECT COUNT(*) FROM dbo.PartyTypes WHERE Code = @code AND CreatedBy = @createdBy)
            FROM dbo.PartyTypes WHERE Code = @code;
            """;
        command.Parameters.AddWithValue("@code", PartyTypeFixtureCode);
        command.Parameters.AddWithValue("@owner", PartyTypeFixtureOwner);
        command.Parameters.Add("@createdBy", SqlDbType.Int).Value = PartyTypeFixtureCreatedBy;
        await using var ownershipReader = await command.ExecuteReaderAsync();
        Assert.True(await ownershipReader.ReadAsync());
        var fixtureMetrics = $"rows={ownershipReader.GetInt32(0)},translations={ownershipReader.GetInt32(1)},ownerMarkers={ownershipReader.GetInt32(2)},ownedParents={ownershipReader.GetInt32(3)}";
        await ownershipReader.CloseAsync();

        command.Parameters.Clear();
        command.CommandText = "SELECT COUNT(*) FROM dbo.PartyTypes WHERE Code = @code;";
        command.Parameters.AddWithValue("@code", PartyTypeFixtureCode);
        var rowCount = Convert.ToInt32(await command.ExecuteScalarAsync());
        if (rowCount == 0)
            return;
        if (rowCount != 1 || ownedCount != 1)
            throw new InvalidOperationException($"PartyType fixture ownership could not be proven (rows={rowCount}, owned={ownedCount}, {fixtureMetrics}); cleanup made no changes.");

        await ResetPartyTypeFixtureAsync(connectionString, id: null, PartyTypeFixtureCode);
        var restored = await ReadPartyTypeFixtureSnapshotAsync(connectionString);
        Assert.False(restored.IsActive);
        Assert.True(restored.IsDeleted);
        Assert.Null(restored.ModifiedBy);
        Assert.Null(restored.ModifiedAt);
        AssertPartyTypeFixtureTranslationsRestored(restored.Translations);
        await AssertPartyTypeHiddenFromApplicationReadsAsync(connectionString, restored.Id);
    }

    private static async Task<PartyTypeFixtureSnapshot> ReadPartyTypeFixtureSnapshotAsync(string connectionString)
    {
        var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(connectionString).Options;
        await using var context = new GeritDbContext(options);
        var entity = await context.PartyTypes.IgnoreQueryFilters().AsNoTracking()
            .Include(partyType => partyType.Translations)
            .SingleAsync(partyType => partyType.Code == PartyTypeFixtureCode);
        return new PartyTypeFixtureSnapshot(
            entity.Id,
            entity.CreatedAt,
            entity.CreatedBy,
            entity.IsActive,
            entity.IsDeleted,
            entity.ModifiedBy,
            entity.ModifiedAt,
            entity.Translations.ToDictionary(translation => translation.LanguageCode!, translation => translation.Name));
    }

    private static async Task AssertPartyTypeHiddenFromApplicationReadsAsync(string connectionString, byte id)
    {
        var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(connectionString).Options;
        await using var context = new GeritDbContext(options);
        var repository = new PartyTypeDataRepository(context);
        Assert.Null(await repository.GetByIdAsync(id, default));
        Assert.DoesNotContain(await repository.GetAllAsync(default), partyType => partyType.Id == id);
    }

    private static void AssertPartyTypeFixtureTranslationsRestored(IReadOnlyDictionary<string, string?> translations)
    {
        Assert.Empty(translations);
    }

    private sealed record PartyTypeFixtureSnapshot(
        byte Id,
        DateTime CreatedAt,
        int CreatedBy,
        bool IsActive,
        bool IsDeleted,
        int? ModifiedBy,
        DateTime? ModifiedAt,
        IReadOnlyDictionary<string, string?> Translations);

    private sealed class PartyTypeFixtureControlledFailureException : Exception;

    private static async Task<IAsyncDisposable?> AcquirePartyTypeFixtureLockAsync(CatalogCase catalog, string connectionString)
    {
        if (catalog.Name != "PartyType")
            return null;

        var connection = new SqlConnection(connectionString);
        try
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT DB_NAME()";
            Assert.Equal("tgerit", await command.ExecuteScalarAsync());
            command.CommandText = """
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock
                    @Resource = @resource,
                    @LockMode = N'Exclusive',
                    @LockOwner = N'Session',
                    @LockTimeout = 60000;
                SELECT @result;
                """;
            command.Parameters.AddWithValue("@resource", PartyTypeFixtureLock);
            var result = Convert.ToInt32(await command.ExecuteScalarAsync());
            Assert.True(result >= 0, $"Could not acquire the PartyType test fixture lock (result {result}).");
            return new SqlSessionApplicationLock(connection, PartyTypeFixtureLock);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private static async Task PreparePartyTypeFixtureAsync(string connectionString)
    {
        // PartyType usa uma identity global de byte; a fixture permanece soft-deleted durante todo o teste.
        // Recupera também a linha es-ES criada por versões anteriores deste teste antes de validar o estado-base.
        await RestorePartyTypeFixtureIfOwnedAsync(connectionString);
        var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(connectionString).Options;
        await using (var context = new GeritDbContext(options))
        {
            var matches = await context.PartyTypes.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Code == PartyTypeFixtureCode)
                .Select(x => new { x.Id, x.CreatedBy })
                .ToArrayAsync();
            Assert.InRange(matches.Length, 0, 1);
            if (matches.Length == 1)
            {
                Assert.Equal(PartyTypeFixtureCreatedBy, matches[0].CreatedBy);
                var existingTranslations = await context.PartyTypeTranslations.AsNoTracking()
                    .Where(translation => translation.PartyTypeId == matches[0].Id)
                    .Select(translation => new { translation.LanguageCode, translation.Description })
                    .ToArrayAsync();
                Assert.Empty(existingTranslations);
            }
            else
            {
                await using var preflight = new SqlConnection(connectionString);
                await preflight.OpenAsync();
                await using var command = preflight.CreateCommand();
                command.CommandText = """
                    SELECT DB_NAME(), CONVERT(bigint, IDENT_CURRENT(N'dbo.PartyTypes')),
                           CONVERT(bigint, IDENT_INCR(N'dbo.PartyTypes')),
                           CONVERT(bit, CASE WHEN EXISTS (
                               SELECT 1 FROM dbo.PartyTypeTranslations
                               WHERE (LanguageCode = N'en-US' AND Name = N'__GERIT_GRAPH_RISK_PARTYTYPE_EN__')
                                  OR (LanguageCode = N'pt-BR' AND Name = N'__GERIT_GRAPH_RISK_PARTYTYPE_PTBR__')
                                  OR (LanguageCode = N'pt-PT' AND Name = N'__GERIT_GRAPH_RISK_PARTYTYPE_PTPT__'))
                               THEN 1 ELSE 0 END);
                    """;
                await using var reader = await command.ExecuteReaderAsync();
                Assert.True(await reader.ReadAsync());
                Assert.Equal("tgerit", reader.GetString(0));
                var identity = reader.GetInt64(1);
                var increment = reader.GetInt64(2);
                Assert.False(reader.GetBoolean(3), "The reserved PartyType translation marker is already owned by another record.");
                Assert.InRange(identity + increment, 1, byte.MaxValue);
                await reader.CloseAsync();

                var fixture = new PartyTypeEntity(PartyTypeFixtureCode, PartyTypeFixtureCreatedBy);
                fixture.Delete(PartyTypeFixtureCreatedBy);
                Assert.True(await new PartyTypeDataRepository(context).AddAsync(fixture, CancellationToken.None));
                Assert.InRange(fixture.Id, (byte)1, byte.MaxValue);
            }
        }

        await ResetPartyTypeFixtureAsync(connectionString, id: null, PartyTypeFixtureCode);
        var fixtureSnapshot = await ReadPartyTypeFixtureSnapshotAsync(connectionString);
        Assert.False(fixtureSnapshot.IsActive);
        Assert.True(fixtureSnapshot.IsDeleted);
        AssertPartyTypeFixtureTranslationsRestored(fixtureSnapshot.Translations);
        await AssertPartyTypeHiddenFromApplicationReadsAsync(connectionString, fixtureSnapshot.Id);
    }

    private static async Task ResetPartyTypeFixtureAsync(string connectionString, int? id, string code)
    {
        Assert.Equal(PartyTypeFixtureCode, code);
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SET XACT_ABORT ON;
            BEGIN TRY
                BEGIN TRANSACTION;
                IF (SELECT COUNT(*) FROM dbo.PartyTypes WHERE Code = @code AND CreatedBy = @createdBy AND (@id IS NULL OR Id = @id)) <> 1
                    THROW 51002, 'Reusable PartyType fixture ownership check failed.', 1;
                DECLARE @partyTypeId tinyint = (SELECT Id FROM dbo.PartyTypes WHERE Code = @code AND (@id IS NULL OR Id = @id));
                IF (SELECT COUNT(*) FROM dbo.PartyTypeTranslations WHERE PartyTypeId = @partyTypeId) NOT BETWEEN 0 AND 4
                   OR (SELECT COUNT(*) FROM dbo.PartyTypeTranslations
                       WHERE PartyTypeId = @partyTypeId AND Description = N'__GERIT_GRAPH_RISK_PARTYTYPE_OWNER_V1__'
                         AND LanguageCode IN (N'en-US', N'pt-BR', N'pt-PT')) NOT BETWEEN 0 AND 3
                    THROW 51005, 'Reusable PartyType fixture ownership markers are incomplete.', 1;
                IF EXISTS (SELECT 1 FROM dbo.PartyTypeTranslations
                           WHERE PartyTypeId = @partyTypeId
                             AND (Description IS NULL OR LanguageCode IS NULL
                               OR NOT ((Description = N'__GERIT_GRAPH_RISK_PARTYTYPE_OWNER_V1__'
                                        AND LanguageCode IN (N'en-US', N'pt-BR', N'pt-PT', N'es-ES'))
                                     OR (LanguageCode = N'es-ES'
                                         AND Description = N'fixture'
                                         AND Name LIKE N'Graph Risk Spanish %'))))
                    THROW 51006, 'Reusable PartyType fixture contains a translation not owned by the test.', 1;
                IF EXISTS (
                    SELECT 1
                    FROM dbo.PartyTypeTranslations other
                    WHERE other.PartyTypeId <> @partyTypeId
                      AND ((other.LanguageCode = N'en-US' AND other.Name = N'__GERIT_GRAPH_RISK_PARTYTYPE_EN__')
                        OR (other.LanguageCode = N'pt-BR' AND other.Name = N'__GERIT_GRAPH_RISK_PARTYTYPE_PTBR__')
                        OR (other.LanguageCode = N'pt-PT' AND other.Name = N'__GERIT_GRAPH_RISK_PARTYTYPE_PTPT__')))
                    THROW 51003, 'Reusable PartyType fixture translation marker is owned by another row.', 1;
                DELETE FROM dbo.PartyTypeTranslations
                WHERE PartyTypeId = @partyTypeId
                  AND EXISTS (SELECT 1 FROM dbo.PartyTypes WHERE Id = @partyTypeId AND Code = @code);
                UPDATE dbo.PartyTypes
                SET IsActive = 0, IsDeleted = 1, ModifiedBy = NULL, ModifiedAt = NULL
                WHERE Id = @partyTypeId AND Code = @code AND CreatedBy = @createdBy;
                IF @@ROWCOUNT <> 1
                    THROW 51004, 'Reusable PartyType fixture reset did not update exactly one owned row.', 1;
                COMMIT TRANSACTION;
            END TRY
            BEGIN CATCH
                IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
                THROW;
            END CATCH;
            """;
        command.Parameters.Add("@id", SqlDbType.Int).Value = (object?)id ?? DBNull.Value;
        command.Parameters.AddWithValue("@code", code);
        command.Parameters.Add("@createdBy", SqlDbType.Int).Value = PartyTypeFixtureCreatedBy;
        await command.ExecuteNonQueryAsync();
        var snapshot = await ReadPartyTypeFixtureSnapshotAsync(connectionString);
        Assert.False(snapshot.IsActive);
        Assert.True(snapshot.IsDeleted);
        Assert.Null(snapshot.ModifiedBy);
        Assert.Null(snapshot.ModifiedAt);
        AssertPartyTypeFixtureTranslationsRestored(snapshot.Translations);
        await AssertPartyTypeHiddenFromApplicationReadsAsync(connectionString, snapshot.Id);
    }

    private sealed class SqlSessionApplicationLock(SqlConnection connection, string resource) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    DECLARE @result int;
                    EXEC @result = sys.sp_releaseapplock @Resource = @resource, @LockOwner = N'Session';
                    SELECT @result;
                    """;
                command.Parameters.AddWithValue("@resource", resource);
                var result = Convert.ToInt32(await command.ExecuteScalarAsync());
                if (result < 0)
                    throw new InvalidOperationException($"Could not release the PartyType test fixture lock (result {result}).");
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }

    private sealed class GraphSaveCapture : SaveChangesInterceptor
    {
        public bool RootWasModified { get; private set; }
        public bool AnyTranslationWasModified { get; private set; }
        public bool AnyTranslationWasDeleted { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            RootWasModified = eventData.Context!.ChangeTracker.Entries().Any(entry => entry.State == EntityState.Modified && !entry.Metadata.ClrType.Name.EndsWith("TranslationsEntity", StringComparison.Ordinal));
            AnyTranslationWasModified = eventData.Context.ChangeTracker.Entries().Any(entry => entry.State == EntityState.Modified && entry.Metadata.ClrType.Name.EndsWith("TranslationsEntity", StringComparison.Ordinal));
            AnyTranslationWasDeleted = eventData.Context.ChangeTracker.Entries().Any(entry => entry.State == EntityState.Deleted && entry.Metadata.ClrType.Name.EndsWith("TranslationsEntity", StringComparison.Ordinal));
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class GraphCommandCapture : DbCommandInterceptor
    {
        public ConcurrentQueue<string> Commands { get; } = new();
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Commands.Enqueue(command.CommandText); return base.ReaderExecutingAsync(command, eventData, result, cancellationToken); }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { Commands.Enqueue(command.CommandText); return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken); }
        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
        { Commands.Enqueue(command.CommandText); return base.ScalarExecutingAsync(command, eventData, result, cancellationToken); }
    }
}
