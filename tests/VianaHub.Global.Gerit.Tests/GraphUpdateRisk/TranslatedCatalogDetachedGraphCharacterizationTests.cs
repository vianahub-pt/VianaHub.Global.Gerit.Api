using System.Collections.Concurrent;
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

    [Theory]
    [MemberData(nameof(Catalogs))]
    public async Task InMemoryDetachedLifecycleUpdateOverwritesConcurrentTranslation(CatalogCase catalog)
    {
        var databaseName = $"GraphRisk-{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<GeritDbContext>().UseInMemoryDatabase(databaseName).Options;
        await CharacterizeAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
            .UseInMemoryDatabase(databaseName).AddInterceptors(interceptors).Options, null);
    }

    [SqlServerIntegrationTheory]
    [MemberData(nameof(Catalogs))]
    public async Task SqlServerDetachedLifecycleUpdateOverwritesConcurrentTranslation(CatalogCase catalog)
    {
        var connectionString = Environment.GetEnvironmentVariable("GERIT_RLS_TEST_CONNECTIONSTRING")
            ?? throw new InvalidOperationException("GERIT_RLS_TEST_CONNECTIONSTRING is required.");
        var connection = new SqlConnectionStringBuilder(connectionString);
        Assert.Contains("82.29.172.68", connection.DataSource, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("tgerit", connection.InitialCatalog);
        await using (var preflight = new SqlConnection(connectionString))
        {
            await preflight.OpenAsync();
            await using var command = preflight.CreateCommand();
            command.CommandText = "SELECT DB_NAME()";
            Assert.Equal("tgerit", await command.ExecuteScalarAsync());
        }

        var options = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(connectionString).Options;
        await CharacterizeAsync(catalog, options, interceptors => new DbContextOptionsBuilder<GeritDbContext>()
            .UseSqlServer(connectionString).AddInterceptors(interceptors).Options, connectionString);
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
        var rootWasUpdated = false;
        var childWasUpdated = false;
        try
        {
            await using (var seed = new GeritDbContext(options))
            {
                var entity = await catalog.CreateAsync(seed, code, originalName);
                id = catalog.Id(entity);
                translationId = catalog.TranslationId(entity);
            }

            var saveCapture = new GraphSaveCapture();
            var commandCapture = new GraphCommandCapture();
            options = updateOptionsFactory([saveCapture, commandCapture]);
            await using var updateContext = new GeritDbContext(options);
            var repository = catalog.Repository(updateContext);
            var detached = await catalog.ReadAsync(repository, id);
            Assert.NotNull(detached);
            Assert.Equal(originalName, catalog.TranslationName(detached!));
            Assert.Empty(updateContext.ChangeTracker.Entries());

            await using (var concurrentContext = new GeritDbContext(seedOptions))
            {
                await catalog.UpdateTranslationAsync(concurrentContext, translationId, concurrentName);
            }

            catalog.Deactivate(detached!);
            Assert.True(await catalog.UpdateAsync(repository, detached!));
            rootWasUpdated = saveCapture.RootWasModified;
            childWasUpdated = saveCapture.AnyTranslationWasModified;
            Assert.True(rootWasUpdated, "Lifecycle update should persist the root state.");
            Assert.True(childWasUpdated, "Detached graph update should have marked the included translation modified.");
            if (sqlConnectionString is not null)
                Assert.Contains(commandCapture.Commands, command => command.Contains(catalog.TranslationUpdateSql, StringComparison.OrdinalIgnoreCase));

            await using var verification = new GeritDbContext(seedOptions);
            Assert.Equal(originalName, await catalog.ReadTranslationNameAsync(verification, translationId));
            Assert.NotEqual(concurrentName, await catalog.ReadTranslationNameAsync(verification, translationId));
        }
        finally
        {
            if (sqlConnectionString is not null && id != 0)
                await catalog.DeleteOwnedFixtureAsync(sqlConnectionString, id, code);
        }
    }

    public sealed class CatalogCase
    {
        public required string Name { get; init; }
        public required string TranslationUpdateSql { get; init; }
        public required Func<GeritDbContext, string, string, Task<object>> CreateAsync { get; init; }
        public required Func<object, int> Id { get; init; }
        public required Func<object, int> TranslationId { get; init; }
        public required Func<object, string?> TranslationName { get; init; }
        public required Func<object, object> Repository { get; init; }
        public required Func<object, int, Task<object?>> ReadAsync { get; init; }
        public required Action<object> Deactivate { get; init; }
        public required Func<object, object, Task<bool>> UpdateAsync { get; init; }
        public required Func<GeritDbContext, int, string, Task> UpdateTranslationAsync { get; init; }
        public required Func<GeritDbContext, int, Task<string?>> ReadTranslationNameAsync { get; init; }
        public required Func<string, int, string, Task> DeleteOwnedFixtureAsync { get; init; }
    }

    private static class CatalogCases
    {
        public static IReadOnlyList<CatalogCase> All { get; } = [
            AcquisitionSourceType(), AddressType(), DocumentType(), FileType(), StatusDomain(), Plan()];

        private static CatalogCase AcquisitionSourceType() => new()
        {
            Name = "AcquisitionSourceType",
            TranslationUpdateSql = "UPDATE [dbo].[AcquisitionSourceTypeTranslations]",
            CreateAsync = async (db, code, name) => { var e = new AcquisitionSourceTypeEntity(code, 1); e.AddTranslation(new(0, "en-US", name, "fixture")); await new AcquisitionSourceTypeDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((AcquisitionSourceTypeEntity)e).Id,
            TranslationId = e => ((AcquisitionSourceTypeEntity)e).Translations.Single().Id,
            TranslationName = e => ((AcquisitionSourceTypeEntity)e).Translations.Single().Name,
            Repository = db => new AcquisitionSourceTypeDataRepository((GeritDbContext)db),
            ReadAsync = async (r, id) => await ((AcquisitionSourceTypeDataRepository)r).GetByIdAsync(id, default),
            Deactivate = e => ((AcquisitionSourceTypeEntity)e).Deactivate(1),
            UpdateAsync = async (r, e) => await ((AcquisitionSourceTypeDataRepository)r).UpdateAsync((AcquisitionSourceTypeEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.AcquisitionSourceTypeTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.AcquisitionSourceTypeTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "AcquisitionSourceTypeTranslations", "AcquisitionSourceTypeId", "AcquisitionSourceTypes", id, code)
        };

        private static CatalogCase AddressType() => new()
        {
            Name = "AddressType",
            TranslationUpdateSql = "UPDATE [dbo].[AddressTypeTranslations]",
            CreateAsync = async (db, code, name) => { var e = new AddressTypeEntity(code, 1); e.AddTranslation(new(0, "en-US", name, "fixture")); await new AddressTypeDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((AddressTypeEntity)e).Id,
            TranslationId = e => ((AddressTypeEntity)e).Translations.Single().Id,
            TranslationName = e => ((AddressTypeEntity)e).Translations.Single().Name,
            Repository = db => new AddressTypeDataRepository((GeritDbContext)db),
            ReadAsync = async (r, id) => await ((AddressTypeDataRepository)r).GetByIdAsync(id, default),
            Deactivate = e => ((AddressTypeEntity)e).Deactivate(1),
            UpdateAsync = async (r, e) => await ((AddressTypeDataRepository)r).UpdateAsync((AddressTypeEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.AddressTypeTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.AddressTypeTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "AddressTypeTranslations", "AddressTypeId", "AddressTypes", id, code)
        };

        private static CatalogCase DocumentType() => new()
        {
            Name = "DocumentType",
            TranslationUpdateSql = "UPDATE [dbo].[DocumentTypeTranslations]",
            CreateAsync = async (db, code, name) => { var e = new DocumentTypeEntity(code, 1); e.Translations.Add(new(0, "en-US", name, "fixture")); await new DocumentTypeDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((DocumentTypeEntity)e).Id,
            TranslationId = e => ((DocumentTypeEntity)e).Translations.Single().Id,
            TranslationName = e => ((DocumentTypeEntity)e).Translations.Single().Name,
            Repository = db => new DocumentTypeDataRepository((GeritDbContext)db),
            ReadAsync = async (r, id) => await ((DocumentTypeDataRepository)r).GetByIdAsync(id, default),
            Deactivate = e => ((DocumentTypeEntity)e).Deactivate(1),
            UpdateAsync = async (r, e) => await ((DocumentTypeDataRepository)r).UpdateAsync((DocumentTypeEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.DocumentTypeTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.DocumentTypeTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "DocumentTypeTranslations", "DocumentTypeId", "DocumentTypes", id, code)
        };

        private static CatalogCase FileType() => new()
        {
            Name = "FileType",
            TranslationUpdateSql = "UPDATE [dbo].[FileTypeTranslations]",
            CreateAsync = async (db, code, name) => { var e = new FileTypeEntity("application/x-graph-risk", ".grisk", code, 1); e.Translations.Add(new(0, "en-US", name, "fixture")); await new FileTypeDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((FileTypeEntity)e).Id,
            TranslationId = e => ((FileTypeEntity)e).Translations.Single().Id,
            TranslationName = e => ((FileTypeEntity)e).Translations.Single().Name,
            Repository = db => new FileTypeDataRepository((GeritDbContext)db),
            ReadAsync = async (r, id) => await ((FileTypeDataRepository)r).GetByIdAsync(id, default),
            Deactivate = e => ((FileTypeEntity)e).Deactivate(1),
            UpdateAsync = async (r, e) => await ((FileTypeDataRepository)r).UpdateAsync((FileTypeEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.FileTypeTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.FileTypeTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "FileTypeTranslations", "FileTypeId", "FileTypes", id, code)
        };

        private static CatalogCase StatusDomain() => new()
        {
            Name = "StatusDomain",
            TranslationUpdateSql = "UPDATE [dbo].[StatusDomainTranslations]",
            CreateAsync = async (db, code, name) => { var e = new StatusDomainEntity(code, 1); e.Translations.Add(new(0, "en-US", name, "fixture")); await new StatusDomainDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((StatusDomainEntity)e).Id,
            TranslationId = e => ((StatusDomainEntity)e).Translations.Single().Id,
            TranslationName = e => ((StatusDomainEntity)e).Translations.Single().Name,
            Repository = db => new StatusDomainDataRepository((GeritDbContext)db),
            ReadAsync = async (r, id) => await ((StatusDomainDataRepository)r).GetByIdAsync(id, default),
            Deactivate = e => ((StatusDomainEntity)e).Deactivate(1),
            UpdateAsync = async (r, e) => await ((StatusDomainDataRepository)r).UpdateAsync((StatusDomainEntity)e, default),
            UpdateTranslationAsync = async (db, id, name) => { var e = await db.StatusDomainTranslations.SingleAsync(x => x.Id == id); e.Update(name, "concurrent fixture update"); await db.SaveChangesAsync(); },
            ReadTranslationNameAsync = async (db, id) => await db.StatusDomainTranslations.AsNoTracking().Where(x => x.Id == id).Select(x => x.Name).SingleAsync(),
            DeleteOwnedFixtureAsync = async (cs, id, code) => await DeleteAsync(cs, "StatusDomainTranslations", "StatusDomainId", "StatusDomains", id, code)
        };

        private static CatalogCase Plan() => new()
        {
            Name = "Plan",
            TranslationUpdateSql = "UPDATE [dbo].[SubscriptionPlanTranslations]",
            CreateAsync = async (db, code, name) => { var e = new SubscriptionPlanEntity(code, null, null, null, null, "EUR", 1, 1, 1); e.AddTranslation(new(0, "en-US", name, "fixture")); await new PlanDataRepository(db).AddAsync(e, default); return e; },
            Id = e => ((SubscriptionPlanEntity)e).Id,
            TranslationId = e => ((SubscriptionPlanEntity)e).Translations.Single().Id,
            TranslationName = e => ((SubscriptionPlanEntity)e).Translations.Single().Name,
            Repository = db => new PlanDataRepository((GeritDbContext)db),
            ReadAsync = async (r, id) => await ((PlanDataRepository)r).GetByIdAsync(id, default),
            Deactivate = e => ((SubscriptionPlanEntity)e).Deactivate(1),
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
        command.CommandText = $"DELETE FROM dbo.[{translationTable}] WHERE [{foreignKey}] = @id; DELETE FROM dbo.[{rootTable}] WHERE Id = @id AND Code = @code; SELECT COUNT(*) FROM dbo.[{rootTable}] WHERE Id = @id AND Code = @code;";
        command.Parameters.AddWithValue("@id", id);
        command.Parameters.AddWithValue("@code", code);
        Assert.Equal(0, Convert.ToInt32(await command.ExecuteScalarAsync()));
    }

    private sealed class GraphSaveCapture : SaveChangesInterceptor
    {
        public bool RootWasModified { get; private set; }
        public bool AnyTranslationWasModified { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            RootWasModified = eventData.Context!.ChangeTracker.Entries().Any(entry => entry.State == EntityState.Modified && !entry.Metadata.ClrType.Name.EndsWith("TranslationsEntity", StringComparison.Ordinal));
            AnyTranslationWasModified = eventData.Context.ChangeTracker.Entries().Any(entry => entry.State == EntityState.Modified && entry.Metadata.ClrType.Name.EndsWith("TranslationsEntity", StringComparison.Ordinal));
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
