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
    public static IEnumerable<object[]> Catalogs => CatalogCases.All.Select(catalog => new object[] { catalog });
    public static IEnumerable<object[]> SqlCatalogs => CatalogCases.All
        .Where(catalog => catalog.Name != "PartyType")
        .Select(catalog => new object[] { catalog });
    public static IEnumerable<object[]> CatalogsWithRemovableTranslations => CatalogCases.All
        .Where(catalog => catalog.RemoveTranslation is not null)
        .Select(catalog => new object[] { catalog });
    public static IEnumerable<object[]> SqlCatalogsWithRemovableTranslations => CatalogCases.All
        .Where(catalog => catalog.Name != "PartyType" && catalog.RemoveTranslation is not null)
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
    [MemberData(nameof(SqlCatalogs))]
    public async Task SqlServerLifecycleUpdatePreservesConcurrentTranslation(CatalogCase catalog)
    {
        var connectionString = await GetValidatedSqlConnectionStringAsync();
        await RunWithCatalogFixtureAsync(catalog, connectionString, async scopedConnectionString =>
        {
            var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(scopedConnectionString).Options;
            await CharacterizeAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
                .UseSqlServer(scopedConnectionString).AddInterceptors(interceptors).Options, scopedConnectionString);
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
    [MemberData(nameof(SqlCatalogs))]
    public async Task SqlServerTrackedTranslationUpdate_PersistsIntendedLocaleAndPreservesOthers(CatalogCase catalog)
    {
        var connectionString = await GetValidatedSqlConnectionStringAsync();
        await RunWithCatalogFixtureAsync(catalog, connectionString, async scopedConnectionString =>
        {
            var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(scopedConnectionString).Options;
            await AssertTranslationMutationAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
                .UseSqlServer(scopedConnectionString).AddInterceptors(interceptors).Options, scopedConnectionString);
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
    [MemberData(nameof(SqlCatalogsWithRemovableTranslations))]
    public async Task SqlServerTrackedTranslationRemoval_RemovesOnlyRequestedLocale(CatalogCase catalog)
    {
        var connectionString = await GetValidatedSqlConnectionStringAsync();
        await RunWithCatalogFixtureAsync(catalog, connectionString, async scopedConnectionString =>
        {
            var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(scopedConnectionString).Options;
            await AssertTranslationRemovalAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
                .UseSqlServer(scopedConnectionString).AddInterceptors(interceptors).Options, scopedConnectionString);
        });
    }

    [SqlServerIntegrationFact]
    public async Task SqlServerPartyType_LifecycleUsesRealRepositoryAndPreservesConcurrentTranslation()
    {
        var connectionString = await GetValidatedSqlConnectionStringAsync();
        var catalog = CatalogCases.All.Single(item => item.Name == "PartyType");
        await RunWithCatalogFixtureAsync(catalog, connectionString, async scopedConnectionString =>
        {
            var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(scopedConnectionString).Options;
            await CharacterizeAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
                .UseSqlServer(scopedConnectionString).AddInterceptors(interceptors).Options, scopedConnectionString);
        });
    }

    [SqlServerIntegrationFact]
    public async Task SqlServerPartyType_TrackedTranslationUpdatePersistsOnlyIntendedChanges()
    {
        var connectionString = await GetValidatedSqlConnectionStringAsync();
        var catalog = CatalogCases.All.Single(item => item.Name == "PartyType");
        await RunWithCatalogFixtureAsync(catalog, connectionString, async scopedConnectionString =>
        {
            var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(scopedConnectionString).Options;
            await AssertTranslationMutationAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
                .UseSqlServer(scopedConnectionString).AddInterceptors(interceptors).Options, scopedConnectionString);
        });
    }

    [SqlServerIntegrationFact]
    public async Task SqlServerPartyType_TrackedTranslationRemovalIsSelective()
    {
        var connectionString = await GetValidatedSqlConnectionStringAsync();
        var catalog = CatalogCases.All.Single(item => item.Name == "PartyType");
        await RunWithCatalogFixtureAsync(catalog, connectionString, async scopedConnectionString =>
        {
            var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(scopedConnectionString).Options;
            await AssertTranslationRemovalAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
                .UseSqlServer(scopedConnectionString).AddInterceptors(interceptors).Options, scopedConnectionString);
        });
    }

    [SqlServerIntegrationFact]
    public async Task SqlServerPartyTypeEphemeralDatabase_IsolatedAndDroppedAfterControlledFailure()
    {
        var connectionString = await GetValidatedSqlConnectionStringAsync();
        string? databaseName = null;

        var error = await Record.ExceptionAsync(() => RunWithCatalogFixtureAsync(
            CatalogCases.All.Single(catalog => catalog.Name == "PartyType"),
            connectionString,
            async scopedConnectionString =>
            {
                databaseName = new SqlConnectionStringBuilder(scopedConnectionString).InitialCatalog;
                Assert.NotEqual("tgerit", databaseName);
                Assert.NotEqual("geritdb", databaseName);
                Assert.StartsWith("Gerit_PartyTypeIdTest_", databaseName, StringComparison.Ordinal);
                var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(scopedConnectionString).Options;
                await using var context = new GeritDbContext(options);
                var suffix = Guid.NewGuid().ToString("N");
                var entity = new PartyTypeEntity($"GRF_{suffix}", 1);
                entity.Translations.Add(new(0, "en-US", $"Graph Risk failure {suffix}", "test"));
                entity.Translations.Add(new(0, "pt-PT", $"Graph Risk failure pt-PT {suffix}", "test"));
                var repository = new PartyTypeDataRepository(context);
                Assert.True(await repository.AddAsync(entity, default));
                var loaded = await repository.GetByIdForUpdateAsync(entity.Id, default);
                Assert.NotNull(loaded);
                loaded!.Deactivate(1);
                Assert.True(await repository.UpdateAsync(loaded, default));
                loaded.Activate(1);
                Assert.True(await repository.UpdateAsync(loaded, default));

                // A falha após escritas reais deve descartar a base efémera sem depender do ID da entidade.
                throw new PartyTypeEphemeralCleanupControlledFailureException();
            }));

        Assert.True(error is PartyTypeEphemeralCleanupControlledFailureException, error?.ToString());
        Assert.NotNull(databaseName);
        await PartyTypeIdSqlIntegrationTests.SqlFixture.AssertDatabaseDoesNotExistAsync(connectionString, databaseName!);
    }

    private sealed class PartyTypeEphemeralCleanupControlledFailureException : Exception;

    private static async Task AssertTranslationMutationAsync(
        CatalogCase catalog,
        DbContextOptions<GeritDbContext> seedOptions,
        Func<IInterceptor[], DbContextOptions<GeritDbContext>> updateOptionsFactory,
        string? sqlConnectionString)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var code = $"GR-{suffix}";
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
        var code = $"GR-REMOVE-{suffix}";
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
        var code = $"GR-{suffix}";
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

            catalog.Activate(detached!);
            Assert.True(await catalog.UpdateAsync(repository, detached!));
            Assert.True(saveCapture.RootWasModified);
            Assert.False(saveCapture.AnyTranslationWasModified);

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

        public override string ToString() => Name;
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
            TranslationUpdateSql = "UPDATE [dbo].[PartyTypeTranslations]",
            TranslationInsertSql = "INSERT INTO [dbo].[PartyTypeTranslations]",
            TranslationDeleteSql = "DELETE FROM [dbo].[PartyTypeTranslations]",
            RootUpdateSql = "UPDATE [dbo].[PartyTypes]",
            CreateAsync = async (db, code, name) =>
            {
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
            Repository = db => new PartyTypeDataRepository((GeritDbContext)db),
            ReadForUpdateAsync = async (r, id) => await ((PartyTypeDataRepository)r).GetByIdForUpdateAsync(checked((byte)id), default),
            ReadEntityIncludingDeletedAsync = async (db, id) => await db.PartyTypes.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id),
            ReadTranslationsAsync = async (db, id) => await db.PartyTypeTranslations.AsNoTracking().Where(x => x.PartyTypeId == id).ToDictionaryAsync(x => x.LanguageCode!, x => x.Name),
            AddTranslation = (entity, language, name) => ((PartyTypeEntity)entity).Translations.Add(new(((PartyTypeEntity)entity).Id, language, name, "fixture")),
            Activate = e => ((PartyTypeEntity)e).Activate(1),
            Deactivate = e => ((PartyTypeEntity)e).Deactivate(1),
            Delete = e => ((PartyTypeEntity)e).Delete(1),
            UpdateTranslations = (e, name, _) => ((PartyTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-PT").Update(name, "updated fixture"),
            TranslationToRemove = e => ((PartyTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-BR"),
            RemoveTranslation = e => ((PartyTypeEntity)e).Translations.Remove(((PartyTypeEntity)e).Translations.Single(x => x.LanguageCode == "pt-BR")),
            UpdateAsync = async (r, e) => await ((PartyTypeDataRepository)r).UpdateAsync((PartyTypeEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.PartyTypeTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.PartyTypeTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "PartyTypeTranslations", "PartyTypeId", "PartyTypes", id, code)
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
        var isolatedInstance = Environment.GetEnvironmentVariable("GERIT_SQL_ISOLATED_INSTANCE");
        var localDb = !string.IsNullOrWhiteSpace(isolatedInstance) &&
            string.Equals(connection.DataSource, isolatedInstance, StringComparison.OrdinalIgnoreCase) &&
            System.Text.RegularExpressions.Regex.IsMatch(connection.DataSource,
                @"^\(localdb\)\\GeritAuth[0-9]+_[0-9]{8}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        Assert.True(localDb || connection.DataSource.Contains("82.29.172.68", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("tgerit", connection.InitialCatalog);
        await using var preflight = new SqlConnection(connectionString);
        await preflight.OpenAsync();
        await using var command = preflight.CreateCommand();
        command.CommandText = "SELECT DB_NAME(), CONVERT(int, SERVERPROPERTY('IsLocalDB'))";
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal("tgerit", reader.GetString(0));
        if (localDb) Assert.Equal(1, reader.GetInt32(1));
        return connectionString;
    }

    private static async Task RunWithCatalogFixtureAsync(CatalogCase catalog, string connectionString, Func<string, Task> action)
    {
        if (catalog.Name != "PartyType")
        {
            await action(connectionString);
            return;
        }

        await using var fixture = new PartyTypeIdSqlIntegrationTests.SqlFixture(connectionString);
        await fixture.InitializeAsync();
        await action(fixture.ConnectionString);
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
