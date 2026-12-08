using Microsoft.EntityFrameworkCore;
using VianaHub.Global.Gerit.Domain.Base;
using VianaHub.Global.Gerit.Domain.Entities.Billing;
using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Infra.Data.Context;
using VianaHub.Global.Gerit.Infra.Data.Repository.Billing;
using VianaHub.Global.Gerit.Infra.Data.Repository.Business;

namespace VianaHub.Global.Gerit.Tests.RelationshipPersistence;

public sealed class RelationshipPersistenceBatchRegressionTests
{
    [Fact]
    public Task Vehicle_StatusDefinitionAndDomainChangePersists() => AssertRevertsAsync(
        (db, data, id, ct) => new VehicleDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.StatusB.Id, data.DomainB.Id, "Updated", "B", "M", 2026, null, null, 29),
        (db, entity, ct) => new VehicleDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.StatusDefinitionId, entity.StatusDomainId],
        data => [data.StatusB.Id, data.DomainB.Id],
        data => data.VehicleA.Id);

    [Fact]
    public Task Employee_StatusDefinitionAndDomainChangePersists() => AssertRevertsAsync(
        (db, data, id, ct) => new EmployeeDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.StatusB.Id, data.DomainB.Id, "Updated", null, null, false, null, null, 29),
        (db, entity, ct) => new EmployeeDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.StatusDefinitionId, entity.StatusDomainId],
        data => [data.StatusB.Id, data.DomainB.Id],
        data => data.EmployeeA.Id);

    [Fact]
    public Task Client_ReferenceAndStatusChangesPersist() => AssertRevertsAsync(
        (db, data, id, ct) => new ClientRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.PartyB.Id, data.SourceB.Id, null, null, "Updated", null, null, false, null, null, null, null, null, null, null, null, data.StatusB.Id, data.DomainB.Id, 29),
        (db, entity, ct) => new ClientRepository(db).UpdateAsync(entity, ct),
        entity => [entity.PartyTypeId, entity.AcquisitionSourceTypeId, entity.StatusDefinitionId, entity.StatusDomainId],
        data => [data.PartyB.Id, data.SourceB.Id, data.StatusB.Id, data.DomainB.Id],
        data => data.ClientA.Id);

    [Fact]
    public Task Client_PartyTypeChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new ClientRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.PartyB.Id, data.SourceA.Id, null, null, "Updated", null, null, false, null, null, null, null, null, null, null, null, data.StatusA.Id, data.DomainA.Id, 29),
        (db, entity, ct) => new ClientRepository(db).UpdateAsync(entity, ct),
        entity => [entity.PartyTypeId], data => [data.PartyB.Id], data => data.ClientA.Id);

    [Fact]
    public Task Client_AcquisitionSourceChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new ClientRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.PartyA.Id, data.SourceB.Id, null, null, "Updated", null, null, false, null, null, null, null, null, null, null, null, data.StatusA.Id, data.DomainA.Id, 29),
        (db, entity, ct) => new ClientRepository(db).UpdateAsync(entity, ct),
        entity => [entity.AcquisitionSourceTypeId], data => [data.SourceB.Id], data => data.ClientA.Id);

    [Fact]
    public Task Client_StatusPairChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new ClientRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.PartyA.Id, data.SourceA.Id, null, null, "Updated", null, null, false, null, null, null, null, null, null, null, null, data.StatusB.Id, data.DomainB.Id, 29),
        (db, entity, ct) => new ClientRepository(db).UpdateAsync(entity, ct),
        entity => [entity.StatusDefinitionId, entity.StatusDomainId], data => [data.StatusB.Id, data.DomainB.Id], data => data.ClientA.Id);

    [Fact]
    public Task Visit_ClientAndStatusChangesPersist() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.UpdateDetails(data.ClientB.Id, data.StatusB.Id, data.DomainB.Id, "EUR", "Updated", null, DateTime.UtcNow, null, 10m, null, 29),
        (db, entity, ct) => new VisitDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.ClientId, entity.StatusDefinitionId, entity.StatusDomainId],
        data => [data.ClientB.Id, data.StatusB.Id, data.DomainB.Id],
        data => data.VisitA.Id);

    [Fact]
    public Task Visit_ClientChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.UpdateDetails(data.ClientB.Id, data.StatusA.Id, data.DomainA.Id, "EUR", "Updated", "Description A", DateTime.UtcNow, null, 10m, null, 29),
        (db, entity, ct) => new VisitDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.ClientId], data => [data.ClientB.Id], data => data.VisitA.Id);

    [Fact]
    public Task Visit_StatusPairChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.UpdateDetails(data.ClientA.Id, data.StatusB.Id, data.DomainB.Id, "EUR", "Updated", "Description A", DateTime.UtcNow, null, 10m, null, 29),
        (db, entity, ct) => new VisitDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.StatusDefinitionId, entity.StatusDomainId], data => [data.StatusB.Id, data.DomainB.Id], data => data.VisitA.Id);

    [Fact]
    public Task VisitAddress_AddressTypeChangePersists() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitAddressDataRepository(db).GetByIdForUpdateAsync(data.VisitA.Id, id, ct),
        (entity, data) => entity.UpdateAddressInfo(data.AddressB.Id, "PT", "Updated", null, null, null, "City", null, null, null, null, null, 29),
        (db, entity, ct) => new VisitAddressDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.AddressTypeId], data => [data.AddressB.Id], data => data.VisitAddressA.Id);

    [Fact]
    public Task VisitTeam_VisitAndTeamChangesPersist() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitTeamDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.VisitB.Id, data.TeamB.Id, DateTime.UtcNow, null, 29),
        (db, entity, ct) => new VisitTeamDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.VisitId, entity.TeamId], data => [data.VisitB.Id, data.TeamB.Id], data => data.VisitTeamA.Id);

    [Fact]
    public Task VisitTeam_VisitChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitTeamDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.VisitB.Id, data.TeamA.Id, DateTime.UtcNow, null, 29),
        (db, entity, ct) => new VisitTeamDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.VisitId], data => [data.VisitB.Id], data => data.VisitTeamA.Id);

    [Fact]
    public Task VisitTeam_TeamChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitTeamDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.VisitA.Id, data.TeamB.Id, DateTime.UtcNow, null, 29),
        (db, entity, ct) => new VisitTeamDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.TeamId], data => [data.TeamB.Id], data => data.VisitTeamA.Id);

    [Fact]
    public Task VisitTeamEmployee_FunctionChangePersists() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitTeamEmployeeDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.FunctionB.Id, false, DateTime.UtcNow, null, 29),
        (db, entity, ct) => new VisitTeamEmployeeDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.VisitTeamFunctionId], data => [data.FunctionB.Id], data => data.VisitTeamEmployeeA.Id);

    [Fact]
    public Task VisitTeamEquipment_TeamAndEquipmentChangesPersist() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitTeamEquipmentDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.VisitTeamB.Id, data.EquipmentB.Id, 29),
        (db, entity, ct) => new VisitTeamEquipmentDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.VisitTeamId, entity.EquipmentId], data => [data.VisitTeamB.Id, data.EquipmentB.Id], data => data.VisitTeamEquipmentA.Id);

    [Fact]
    public Task VisitTeamEquipment_TeamChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitTeamEquipmentDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.VisitTeamB.Id, data.EquipmentA.Id, 29),
        (db, entity, ct) => new VisitTeamEquipmentDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.VisitTeamId], data => [data.VisitTeamB.Id], data => data.VisitTeamEquipmentA.Id);

    [Fact]
    public Task VisitTeamEquipment_EquipmentChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitTeamEquipmentDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.VisitTeamA.Id, data.EquipmentB.Id, 29),
        (db, entity, ct) => new VisitTeamEquipmentDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.EquipmentId], data => [data.EquipmentB.Id], data => data.VisitTeamEquipmentA.Id);

    [Fact]
    public Task VisitTeamVehicle_TeamAndVehicleChangesPersist() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitTeamVehicleDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.VisitTeamB.Id, data.VehicleB.Id, 29),
        (db, entity, ct) => new VisitTeamVehicleDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.VisitTeamId, entity.VehicleId], data => [data.VisitTeamB.Id, data.VehicleB.Id], data => data.VisitTeamVehicleA.Id);

    [Fact]
    public Task VisitTeamVehicle_TeamChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitTeamVehicleDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.VisitTeamB.Id, data.VehicleA.Id, 29),
        (db, entity, ct) => new VisitTeamVehicleDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.VisitTeamId], data => [data.VisitTeamB.Id], data => data.VisitTeamVehicleA.Id);

    [Fact]
    public Task VisitTeamVehicle_VehicleChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new VisitTeamVehicleDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.VisitTeamA.Id, data.VehicleB.Id, 29),
        (db, entity, ct) => new VisitTeamVehicleDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.VehicleId], data => [data.VehicleB.Id], data => data.VisitTeamVehicleA.Id);

    [Fact]
    public Task ClientAddress_AddressTypeChangePersists() => AssertRevertsAsync(
        (db, data, id, ct) => new ClientAddressRepository(db).GetByIdForUpdateAsync(data.ClientA.Id, id, ct),
        (entity, data) => entity.Update(data.AddressB.Id, "PT", "Updated", null, null, null, "City", null, null, null, null, null, false, 29),
        (db, entity, ct) => new ClientAddressRepository(db).UpdateAsync(entity, ct),
        entity => [entity.AddressTypeId], data => [data.AddressB.Id], data => data.ClientAddressA.Id);

    [Fact]
    public Task EmployeeAddress_AddressTypeChangePersists() => AssertRevertsAsync(
        (db, data, id, ct) => new EmployeeAddressDataRepository(db).GetByIdForUpdateAsync(data.EmployeeA.Id, id, ct),
        (entity, data) => entity.UpdateAddressInfo(data.AddressB.Id, "PT", "Updated", null, null, null, "City", null, null, null, null, null, 29),
        (db, entity, ct) => new EmployeeAddressDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.AddressTypeId], data => [data.AddressB.Id], data => data.EmployeeAddressA.Id);

    [Fact]
    public Task EmployeeTeam_TeamAndEmployeeChangesPersist() => AssertRevertsAsync(
        (db, data, id, ct) => new EmployeeTeamDataRepository(db).GetByIdForUpdateAsync(data.EmployeeA.Id, id, ct),
        (entity, data) => entity.Update(data.TeamB.Id, data.EmployeeB.Id, false, DateTime.UtcNow, null, 29),
        (db, entity, ct) => new EmployeeTeamDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.TeamId, entity.EmployeeId], data => [data.TeamB.Id, data.EmployeeB.Id], data => data.EmployeeTeamA.Id,
        data => data with { EmployeeA = data.EmployeeB });

    [Fact]
    public Task EmployeeTeam_TeamChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new EmployeeTeamDataRepository(db).GetByIdForUpdateAsync(data.EmployeeA.Id, id, ct),
        (entity, data) => entity.Update(data.TeamB.Id, data.EmployeeA.Id, false, DateTime.UtcNow, null, 29),
        (db, entity, ct) => new EmployeeTeamDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.TeamId], data => [data.TeamB.Id], data => data.EmployeeTeamA.Id);

    [Fact]
    public Task EmployeeTeam_EmployeeChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new EmployeeTeamDataRepository(db).GetByIdForUpdateAsync(data.EmployeeA.Id, id, ct),
        (entity, data) => entity.Update(data.TeamA.Id, data.EmployeeB.Id, false, DateTime.UtcNow, null, 29),
        (db, entity, ct) => new EmployeeTeamDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.EmployeeId], data => [data.EmployeeB.Id], data => data.EmployeeTeamA.Id,
        data => data with { EmployeeA = data.EmployeeB });

    [Fact]
    public Task TenantAddress_AddressTypeChangePersists() => AssertRevertsAsync(
        (db, data, id, ct) => new TenantAddressesDataRepository(db).GetByIdForUpdateAsync(data.Tenant.Id, id, ct),
        (entity, data) => entity.Update(data.AddressB.Id, "PT", "Updated", null, "City", null, null, null, null, null, null, null, 29),
        (db, entity, ct) => new TenantAddressesDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.AddressTypeId], data => [data.AddressB.Id], data => data.TenantAddressA.Id);

    [Fact]
    public Task Subscription_PlanAndStatusChangesPersist() => AssertRevertsAsync(
        (db, data, id, ct) => new SubscriptionDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.PlanB.Id, data.StatusB.Id, data.DomainB.Id, 11m, "month", "EUR", DateTime.UtcNow, DateTime.UtcNow.AddMonths(1), null, null, 29),
        (db, entity, ct) => new SubscriptionDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.SubscriptionPlanId, entity.StatusDefinitionId, entity.StatusDomainId],
        data => [data.PlanB.Id, data.StatusB.Id, data.DomainB.Id],
        data => data.SubscriptionA.Id);

    [Fact]
    public Task Subscription_PlanChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new SubscriptionDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.PlanB.Id, data.StatusA.Id, data.DomainA.Id, 11m, "month", "EUR", DateTime.UtcNow, DateTime.UtcNow.AddMonths(1), null, null, 29),
        (db, entity, ct) => new SubscriptionDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.SubscriptionPlanId], data => [data.PlanB.Id], data => data.SubscriptionA.Id);

    [Fact]
    public Task Subscription_StatusPairChangePersistsIndependently() => AssertRevertsAsync(
        (db, data, id, ct) => new SubscriptionDataRepository(db).GetByIdForUpdateAsync(id, ct),
        (entity, data) => entity.Update(data.PlanA.Id, data.StatusB.Id, data.DomainB.Id, 11m, "month", "EUR", DateTime.UtcNow, DateTime.UtcNow.AddMonths(1), null, null, 29),
        (db, entity, ct) => new SubscriptionDataRepository(db).UpdateAsync(entity, ct),
        entity => [entity.StatusDefinitionId, entity.StatusDomainId], data => [data.StatusB.Id, data.DomainB.Id], data => data.SubscriptionA.Id);

    private static async Task AssertRevertsAsync<TEntity>(
        Func<GeritDbContext, SeededData, int, CancellationToken, Task<TEntity?>> load,
        Action<TEntity, SeededData> change,
        Func<GeritDbContext, TEntity, CancellationToken, Task<bool>> save,
        Func<TEntity, int[]> readKeys,
        Func<SeededData, int[]> expectedKeys,
        Func<SeededData, int> targetId,
        Func<SeededData, SeededData>? independentReadData = null)
        where TEntity : Entity
    {
        var databaseName = $"relationship-batch-{Guid.NewGuid():N}";
        var data = await SeedAsync(databaseName);
        var expected = expectedKeys(data);
        int[] persistedKeys;

        await using (var context = CreateContext(databaseName))
        {
            var entity = await load(context, data, targetId(data), CancellationToken.None);
            Assert.NotNull(entity);
            Assert.Equal(EntityState.Unchanged, context.Entry(entity).State);
            change(entity, data);
            Assert.Equal(expected, readKeys(entity));
            Assert.Equal(EntityState.Modified, context.Entry(entity).State);
            Assert.True(await save(context, entity, CancellationToken.None));
            Assert.Equal(EntityState.Unchanged, context.Entry(entity).State);
        }

        await using (var context = CreateContext(databaseName))
        {
            var persistedData = independentReadData?.Invoke(data) ?? data;
            var persisted = await load(context, persistedData, targetId(data), CancellationToken.None);
            Assert.NotNull(persisted);
            persistedKeys = readKeys(persisted);
            Assert.Equal(17, ((Entity)persisted).CreatedBy);
            Assert.Equal(29, ((Entity)persisted).ModifiedBy);
            Assert.True((bool)typeof(TEntity).GetProperty("IsActive")!.GetValue(persisted)!);
            Assert.False((bool)typeof(TEntity).GetProperty("IsDeleted")!.GetValue(persisted)!);
            await AssertRelatedRecordsUnchangedAsync(context, typeof(TEntity));

            context.Entry(persisted).State = EntityState.Detached;
            Assert.Equal(EntityState.Detached, context.Entry(persisted).State);
            await Assert.ThrowsAsync<InvalidOperationException>(() => save(context, persisted, CancellationToken.None));
        }

        Assert.Equal(expected, persistedKeys);
    }

    private static async Task AssertRelatedRecordsUnchangedAsync(GeritDbContext db, Type targetType)
    {
        Assert.Equal(new byte[] { 1, 2 }, await db.PartyTypes.AsNoTracking().Where(x => x.Code!.StartsWith("REL_"))
            .OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync());
        Assert.Equal(new[] { "REL_A", "REL_B" }, await db.AcquisitionSourceTypes.AsNoTracking().Where(x => x.Code!.StartsWith("REL_"))
            .OrderBy(x => x.Id).Select(x => x.Code!).ToArrayAsync());
        Assert.Equal(new[] { "REL_A", "REL_B" }, await db.AddressTypes.AsNoTracking().Where(x => x.Code!.StartsWith("REL_"))
            .OrderBy(x => x.Id).Select(x => x.Code!).ToArrayAsync());
        Assert.Equal(new[] { "REL_A", "REL_B" }, await db.StatusDomains.AsNoTracking().Where(x => x.Code!.StartsWith("REL_"))
            .OrderBy(x => x.Id).Select(x => x.Code!).ToArrayAsync());
        Assert.Equal(new[] { "REL_A", "REL_B" }, await db.StatusDefinitions.AsNoTracking().Where(x => x.Code!.StartsWith("REL_"))
            .OrderBy(x => x.Id).Select(x => x.Code!).ToArrayAsync());
        if (targetType != typeof(TeamEntity))
            Assert.Equal(new[] { "Team A", "Team B" }, await db.Teams.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Name!).ToArrayAsync());
        if (targetType != typeof(VehicleEntity))
            Assert.Equal(new[] { "Brand A", "Brand B" }, await db.Vehicles.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Brand!).ToArrayAsync());
        if (targetType != typeof(EmployeeEntity))
            Assert.Equal(new[] { "Employee A", "Employee B" }, await db.Employees.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Name!).ToArrayAsync());
        if (targetType != typeof(ClientEntity))
            Assert.Equal(new[] { "Client A", "Client B" }, await db.Clients.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Name!).ToArrayAsync());
        if (targetType != typeof(VisitEntity))
            Assert.Equal(new[] { "Visit A", "Visit B" }, await db.Visits.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Title!).ToArrayAsync());
        Assert.Equal(new[] { "Function A", "Function B" }, await db.VisitTeamFunctions.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Name!).ToArrayAsync());
        Assert.Equal(new[] { "Equipment A", "Equipment B" }, await db.Equipments.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Name!).ToArrayAsync());
        Assert.Equal(new[] { "REL_A", "REL_B" }, await db.SubscriptionPlans.AsNoTracking().Where(x => x.Code!.StartsWith("REL_"))
            .OrderBy(x => x.Id).Select(x => x.Code!).ToArrayAsync());
    }

    private static GeritDbContext CreateContext(string name) => new(
        new DbContextOptionsBuilder<GeritDbContext>().UseInMemoryDatabase(name).Options);

    private static async Task<SeededData> SeedAsync(string name)
    {
        await using var db = CreateContext(name);
        var partyA = new PartyTypeEntity("REL_A", 17);
        var partyB = new PartyTypeEntity("REL_B", 17);
        typeof(PartyTypeEntity).GetProperties().Single(p => p.Name == nameof(PartyTypeEntity.Id) && p.PropertyType == typeof(byte)).SetValue(partyA, (byte)1);
        typeof(PartyTypeEntity).GetProperties().Single(p => p.Name == nameof(PartyTypeEntity.Id) && p.PropertyType == typeof(byte)).SetValue(partyB, (byte)2);
        var sourceA = new AcquisitionSourceTypeEntity("REL_A", 17);
        var sourceB = new AcquisitionSourceTypeEntity("REL_B", 17);
        var addressA = new AddressTypeEntity("REL_A", 17);
        var addressB = new AddressTypeEntity("REL_B", 17);
        db.AddRange(partyA, partyB, sourceA, sourceB, addressA, addressB);
        await db.SaveChangesAsync();

        var tenant = new TenantEntity(partyA.Id, sourceA.Id, "Tenant A", "tenant-a@example.test", null, null, null, 17);
        var tenantB = new TenantEntity(partyB.Id, sourceB.Id, "Tenant B", "tenant-b@example.test", null, null, null, 17);
        db.AddRange(tenant, tenantB);
        await db.SaveChangesAsync();

        var domainA = new StatusDomainEntity("REL_A", 17);
        var domainB = new StatusDomainEntity("REL_B", 17);
        db.AddRange(domainA, domainB);
        await db.SaveChangesAsync();
        var statusA = new StatusDefinitionEntity(tenant.Id, domainA.Id, "REL_A", 1, false, 17);
        var statusB = new StatusDefinitionEntity(tenant.Id, domainB.Id, "REL_B", 2, false, 17);
        db.AddRange(statusA, statusB);

        var teamA = new TeamEntity(tenant.Id, "Team A", "Team A description", 17);
        var teamB = new TeamEntity(tenant.Id, "Team B", "Team B description", 17);
        var employeeA = new EmployeeEntity(tenant.Id, statusA.Id, domainA.Id, "Employee A", null, null, false, null, null, 17);
        var employeeB = new EmployeeEntity(tenant.Id, statusA.Id, domainA.Id, "Employee B", null, null, false, null, null, 17);
        var vehicleA = new VehicleEntity(tenant.Id, statusA.Id, domainA.Id, "A", "Brand A", "Model A", 2025, null, null, 17);
        var vehicleB = new VehicleEntity(tenant.Id, statusA.Id, domainA.Id, "B", "Brand B", "Model B", 2025, null, null, 17);
        var typeA = new EquipmentTypeEntity(tenant.Id, "Type A", "Type A description", 17);
        var typeB = new EquipmentTypeEntity(tenant.Id, "Type B", "Type B description", 17);
        db.AddRange(teamA, teamB, employeeA, employeeB, vehicleA, vehicleB, typeA, typeB);
        await db.SaveChangesAsync();

        var clientA = new ClientEntity(tenant.Id, partyA.Id, sourceA.Id, null, null, "Client A", null, null, false, null, null, null, null, null, null, null, null, statusA.Id, domainA.Id, 17);
        var clientB = new ClientEntity(tenant.Id, partyA.Id, sourceA.Id, null, null, "Client B", null, null, false, null, null, null, null, null, null, null, null, statusA.Id, domainA.Id, 17);
        db.AddRange(clientA, clientB);
        await db.SaveChangesAsync();
        var visitA = new VisitEntity(tenant.Id, clientA.Id, statusA.Id, domainA.Id, "EUR", "Visit A", "Description A", DateTime.UtcNow, 10m, 17);
        var visitB = new VisitEntity(tenant.Id, clientB.Id, statusA.Id, domainA.Id, "EUR", "Visit B", "Description B", DateTime.UtcNow, 10m, 17);
        db.AddRange(visitA, visitB);
        await db.SaveChangesAsync();
        var visitTeamA = new VisitTeamEntity(tenant.Id, visitA.Id, teamA.Id, DateTime.UtcNow, 17);
        var visitTeamB = new VisitTeamEntity(tenant.Id, visitB.Id, teamB.Id, DateTime.UtcNow, 17);
        db.AddRange(visitTeamA, visitTeamB);
        await db.SaveChangesAsync();

        var functionA = new VisitTeamFunctionsEntity(tenant.Id, "Function A", "Function A description", 17);
        var functionB = new VisitTeamFunctionsEntity(tenant.Id, "Function B", "Function B description", 17);
        var equipmentA = new EquipmentEntity(tenant.Id, typeA.Id, statusA.Id, domainA.Id, "Equipment A", null, null, 17);
        var equipmentB = new EquipmentEntity(tenant.Id, typeB.Id, statusA.Id, domainA.Id, "Equipment B", null, null, 17);
        var planA = new SubscriptionPlanEntity("REL_A", null, null, 10, null, "EUR", 5, 5, 17);
        var planB = new SubscriptionPlanEntity("REL_B", null, null, 20, null, "EUR", 5, 5, 17);
        db.AddRange(functionA, functionB, equipmentA, equipmentB, planA, planB);
        await db.SaveChangesAsync();
        var subscription = new SubscriptionEntity(tenant.Id, planA.Id, statusA.Id, domainA.Id, 10m, "month", "EUR", DateTime.UtcNow, DateTime.UtcNow.AddMonths(1), null, null, null, 17);

        var vehicle = vehicleA;
        var employee = employeeA;
        var clientAddress = new ClientAddressesEntity(tenant.Id, clientA.Id, addressA.Id, countryCode: "PT", street: "Street", streetNumber: null, complement: null, neighborhood: null, city: "City", district: null, postalCode: "00000", latitude: null, longitude: null, note: null, isPrimary: false, createdBy: 17);
        var employeeAddress = new EmployeeAddressesEntity(tenant.Id, employeeA.Id, addressA.Id, countryCode: "PT", street: "Street", streetNumber: null, complement: null, neighborhood: null, city: "City", district: null, postalCode: "00000", latitude: null, longitude: null, note: null, isPrimary: false, createdBy: 17);
        var tenantAddress = new TenantAddressesEntity(tenant.Id, addressA.Id, countryCode: "PT", street: "Street", neighborhood: null, city: "City", district: null, postalCode: "00000", streetNumber: null, complement: null, latitude: null, longitude: null, note: null, isPrimary: false, createdBy: 17);
        var visitAddress = new VisitAddressesEntity(tenant.Id, visitA.Id, addressA.Id, countryCode: "PT", street: "Street", streetNumber: null, complement: null, neighborhood: null, city: "City", district: null, postalCode: "00000", latitude: null, longitude: null, note: null, isPrimary: false, createdBy: 17);
        var employeeTeam = new EmployeeTeamEntity(tenant.Id, teamA.Id, employeeA.Id, false, DateTime.UtcNow, 17);
        var visitTeamEmployee = new VisitTeamEmployeeEntity(tenant.Id, visitTeamA.Id, employeeA.Id, functionA.Id, false, DateTime.UtcNow, 17);
        var visitTeamEquipment = new VisitTeamEquipmentEntity(tenant.Id, visitTeamA.Id, equipmentA.Id, 17);
        var visitTeamVehicle = new VisitTeamVehicleEntity(tenant.Id, visitTeamA.Id, vehicleA.Id, 17);
        db.AddRange(subscription, clientAddress, employeeAddress, tenantAddress, visitAddress, employeeTeam, visitTeamEmployee, visitTeamEquipment, visitTeamVehicle);
        await db.SaveChangesAsync();

        return new SeededData(tenant, partyA, partyB, sourceA, sourceB, domainA, domainB, statusA, statusB, addressA, addressB,
            teamA, teamB, employee, employeeB, vehicle, vehicleB, clientA, clientB, visitA, visitB, visitTeamA,
            visitTeamB, functionA, functionB, equipmentA, equipmentB, planA, planB, clientAddress, employeeAddress,
            tenantAddress, visitAddress, employeeTeam, visitTeamEmployee, visitTeamEquipment, visitTeamVehicle, subscription);
    }

    private sealed record SeededData(
        TenantEntity Tenant, PartyTypeEntity PartyA, PartyTypeEntity PartyB, AcquisitionSourceTypeEntity SourceA, AcquisitionSourceTypeEntity SourceB,
        StatusDomainEntity DomainA, StatusDomainEntity DomainB, StatusDefinitionEntity StatusA, StatusDefinitionEntity StatusB,
        AddressTypeEntity AddressA, AddressTypeEntity AddressB, TeamEntity TeamA, TeamEntity TeamB,
        EmployeeEntity EmployeeA, EmployeeEntity EmployeeB, VehicleEntity VehicleA, VehicleEntity VehicleB,
        ClientEntity ClientA, ClientEntity ClientB, VisitEntity VisitA, VisitEntity VisitB,
        VisitTeamEntity VisitTeamA, VisitTeamEntity VisitTeamB, VisitTeamFunctionsEntity FunctionA, VisitTeamFunctionsEntity FunctionB,
        EquipmentEntity EquipmentA, EquipmentEntity EquipmentB, SubscriptionPlanEntity PlanA, SubscriptionPlanEntity PlanB,
        ClientAddressesEntity ClientAddressA, EmployeeAddressesEntity EmployeeAddressA, TenantAddressesEntity TenantAddressA,
        VisitAddressesEntity VisitAddressA, EmployeeTeamEntity EmployeeTeamA, VisitTeamEmployeeEntity VisitTeamEmployeeA,
        VisitTeamEquipmentEntity VisitTeamEquipmentA, VisitTeamVehicleEntity VisitTeamVehicleA, SubscriptionEntity SubscriptionA);
}
