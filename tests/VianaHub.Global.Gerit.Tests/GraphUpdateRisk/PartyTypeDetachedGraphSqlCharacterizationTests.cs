using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Infra.Data.Context;
using VianaHub.Global.Gerit.Infra.Data.Repository.Business;
using VianaHub.Global.Gerit.Tests.Infrastructure;

namespace VianaHub.Global.Gerit.Tests.GraphUpdateRisk;

[CollectionDefinition("Graph update risk SQL", DisableParallelization = true)]
public sealed class GraphUpdateRiskSqlCollection;

[Collection("Graph update risk SQL")]
public sealed class PartyTypeDetachedGraphSqlCharacterizationTests
{
    [Fact]
    public async Task Deactivate_PreservesConcurrentTranslationChange_InMemory()
    {
        var databaseName = $"GraphRisk-{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<GeritDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        var suffix = Guid.NewGuid().ToString("N");
        var originalName = $"Graph Risk Original {suffix}";
        var concurrentName = $"Graph Risk Concurrent {suffix}";
        byte partyTypeId;
        int translationId;

        await using (var seedContext = new GeritDbContext(options))
        {
            var entity = new PartyTypeEntity($"GRAPH-RISK-{suffix}", createdBy: 1);
            entity.Translations.Add(new PartyTypeTranslationsEntity(0, "en-US", originalName, "temporary fixture"));
            Assert.True(await new PartyTypeDataRepository(seedContext).AddAsync(entity, CancellationToken.None));
            partyTypeId = entity.Id;
            translationId = entity.Translations.Single().Id;
        }

        var trackerCapture = new SaveStateCapture();
        var updateOptions = new DbContextOptionsBuilder<GeritDbContext>()
            .UseInMemoryDatabase(databaseName)
            .AddInterceptors(trackerCapture)
            .Options;
        await using (var updateContext = new GeritDbContext(updateOptions))
        {
            var repository = new PartyTypeDataRepository(updateContext);
            var detached = await repository.GetByIdForUpdateAsync(partyTypeId, CancellationToken.None);
            Assert.NotNull(detached);
            Assert.Equal(originalName, Assert.Single(detached.Translations).Name);
            Assert.Equal(EntityState.Unchanged, updateContext.Entry(detached).State);

            await using (var concurrentContext = new GeritDbContext(options))
            {
                var concurrent = await concurrentContext.PartyTypeTranslations.SingleAsync(x => x.Id == translationId);
                concurrent.Update(concurrentName, "concurrent fixture update");
                await concurrentContext.SaveChangesAsync();
            }

            detached!.Deactivate(modifiedBy: 1);
            Assert.True(await repository.UpdateAsync(detached, CancellationToken.None));
            Assert.False(trackerCapture.TranslationWasModifiedBeforeSave);
        }

        await using var verifyContext = new GeritDbContext(options);
        var persistedName = await verifyContext.PartyTypeTranslations
            .AsNoTracking()
            .Where(x => x.Id == translationId && x.PartyTypeId == partyTypeId)
            .Select(x => x.Name)
            .SingleAsync();
        Assert.Equal(concurrentName, persistedName);
    }

    [SqlServerIntegrationFact]
    public async Task Deactivate_PreservesConcurrentTranslationChange_SqlServer()
    {
        var connectionString = Environment.GetEnvironmentVariable("GERIT_RLS_TEST_CONNECTIONSTRING")!;
        var builder = new SqlConnectionStringBuilder(connectionString);
        Assert.Contains("82.29.172.68", builder.DataSource, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("tgerit", builder.InitialCatalog);
        long identityBeforeCreate;

        await using (var preflight = new SqlConnection(connectionString))
        {
            await preflight.OpenAsync();
            await using var command = preflight.CreateCommand();
            command.CommandText = "SELECT DB_NAME()";
            Assert.Equal("tgerit", await command.ExecuteScalarAsync());
            command.CommandText = "SELECT CONVERT(bigint, IDENT_CURRENT(N'dbo.PartyTypes'))";
            identityBeforeCreate = Convert.ToInt64(await command.ExecuteScalarAsync());
        }

        var suffix = Guid.NewGuid().ToString("N");
        var code = $"GRAPH-RISK-{suffix}";
        var originalName = $"Graph Risk Original {suffix}";
        var concurrentName = $"Graph Risk Concurrent {suffix}";
        var capture = new SqlCommandCapture();
        var trackerCapture = new SaveStateCapture();
        var options = new DbContextOptionsBuilder<GeritDbContext>()
            .UseSqlServer(connectionString)
            .AddInterceptors(capture, trackerCapture)
            .Options;

        byte partyTypeId = 0;
        try
        {
            int translationId;
            await using (var seedContext = new GeritDbContext(options))
            {
                var entity = new PartyTypeEntity(code, createdBy: 1);
                entity.Translations.Add(new PartyTypeTranslationsEntity(0, "en-US", originalName, "temporary fixture"));
                Assert.True(await new PartyTypeDataRepository(seedContext).AddAsync(entity, CancellationToken.None));
                partyTypeId = entity.Id;
                translationId = entity.Translations.Single().Id;
            }

            await using var updateContext = new GeritDbContext(options);
            var repository = new PartyTypeDataRepository(updateContext);
            var detached = await repository.GetByIdForUpdateAsync(partyTypeId, CancellationToken.None);
            Assert.NotNull(detached);
            Assert.Equal(originalName, Assert.Single(detached.Translations).Name);
            Assert.Equal(EntityState.Unchanged, updateContext.Entry(detached).State);

            await using (var concurrentWriter = new SqlConnection(connectionString))
            {
                await concurrentWriter.OpenAsync();
                await using var command = concurrentWriter.CreateCommand();
                command.CommandText = "UPDATE dbo.PartyTypeTranslations SET Name = @name WHERE Id = @id AND PartyTypeId = @partyTypeId";
                command.Parameters.AddWithValue("@name", concurrentName);
                command.Parameters.AddWithValue("@id", translationId);
                command.Parameters.AddWithValue("@partyTypeId", partyTypeId);
                Assert.Equal(1, await command.ExecuteNonQueryAsync());
            }

            detached!.Deactivate(modifiedBy: 1);
            Assert.True(await repository.UpdateAsync(detached, CancellationToken.None));
            Assert.False(trackerCapture.TranslationWasModifiedBeforeSave);
            Assert.DoesNotContain(capture.Commands, sql => sql.Contains("UPDATE [dbo].[PartyTypeTranslations]", StringComparison.OrdinalIgnoreCase));

            await using var verifyContext = new GeritDbContext(options);
            var persistedName = await verifyContext.PartyTypeTranslations
                .AsNoTracking()
                .Where(x => x.Id == translationId && x.PartyTypeId == partyTypeId)
                .Select(x => x.Name)
                .SingleAsync();
            Assert.Equal(concurrentName, persistedName);
        }
        finally
        {
            await using var cleanup = new SqlConnection(connectionString);
            await cleanup.OpenAsync();
            await using var command = cleanup.CreateCommand();
            command.CommandText = "DELETE FROM dbo.PartyTypeTranslations WHERE PartyTypeId IN (SELECT Id FROM dbo.PartyTypes WHERE Code = @code); DELETE FROM dbo.PartyTypes WHERE Code = @code;";
            command.Parameters.AddWithValue("@code", code);
            await command.ExecuteNonQueryAsync();
            command.CommandText = "SELECT COUNT(*) FROM dbo.PartyTypes WHERE Code = @code";
            Assert.Equal(0, Convert.ToInt32(await command.ExecuteScalarAsync()));
            command.CommandText = "SELECT CONVERT(bigint, IDENT_CURRENT(N'dbo.PartyTypes'))";
            var currentIdentity = Convert.ToInt64(await command.ExecuteScalarAsync());
            if (partyTypeId != 0 && currentIdentity == partyTypeId)
            {
                command.CommandText = $"DBCC CHECKIDENT ('dbo.PartyTypes', RESEED, {identityBeforeCreate})";
                await command.ExecuteNonQueryAsync();
            }
        }
    }

    private sealed class SqlCommandCapture : DbCommandInterceptor
    {
        public ConcurrentQueue<string> Commands { get; } = new();

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Enqueue(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Enqueue(command.CommandText);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed class SaveStateCapture : SaveChangesInterceptor
    {
        public bool TranslationWasModifiedBeforeSave { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            TranslationWasModifiedBeforeSave = eventData.Context!
                .ChangeTracker
                .Entries<PartyTypeTranslationsEntity>()
                .Any(entry => entry.State == EntityState.Modified);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
