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
