using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using VianaHub.Global.Gerit.Domain.Base;
using VianaHub.Global.Gerit.Domain.Entities.Billing;
using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Domain.Entities.Identity;
using VianaHub.Global.Gerit.Infra.Data.Context;
using VianaHub.Global.Gerit.Infra.Data.Repository.Billing;
using VianaHub.Global.Gerit.Infra.Data.Repository.Business;
using VianaHub.Global.Gerit.Infra.Data.Repository.Identity;
using VianaHub.Global.Gerit.Infra.Data.Security;
using VianaHub.Global.Gerit.Tests.Infrastructure;
using Xunit.Abstractions;

namespace VianaHub.Global.Gerit.Tests.RelationshipPersistence;

public sealed class RelationshipPersistenceBatchSqlIntegrationTests
{
    private readonly ITestOutputHelper _output;
    private readonly List<string> _graphUpdateFailures = [];

    public RelationshipPersistenceBatchSqlIntegrationTests(ITestOutputHelper output) => _output = output;

    [SqlServerIntegrationFact]
    public async Task REL_SQL_01_AllCapabilitiesPersistRelationshipChangesWithoutUpdatingRelatedRows()
    {
        var connectionString = Environment.GetEnvironmentVariable("GERIT_RLS_TEST_CONNECTIONSTRING")!;
        await AssertTestDatabaseAsync(connectionString);

        var tenantFixture = new SqlTestTenantFixture(connectionString);
        var (tenantId, _) = await tenantFixture.CreateAsync();
        int? otherTenantId = null;
        try
        {
            otherTenantId = (await tenantFixture.CreateAsync()).Id;
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            try
            {
                await SetTenantContextAsync(connection, tenantId, transaction: null);
                await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                var rolledBack = false;
                try
                {
                    await AssertNextEquipmentIdentitiesAreNotFourAsync(connection, transaction);
                    var seed = await SeedAsync(connection, transaction, tenantId);
                    await using (var seedAddressCheck = connection.CreateCommand())
                    {
                        seedAddressCheck.Transaction = transaction;
                        seedAddressCheck.CommandText = "SELECT COUNT(*), MIN(Id) FROM dbo.VisitAddresses WHERE VisitId = @visitId AND TenantId = @tenantId";
                        seedAddressCheck.Parameters.AddWithValue("@visitId", seed.VisitA.Id);
                        seedAddressCheck.Parameters.AddWithValue("@tenantId", tenantId);
                        await using var reader = await seedAddressCheck.ExecuteReaderAsync();
                        Assert.True(await reader.ReadAsync());
                        _output.WriteLine($"VisitAddress tracked id={seed.VisitAddress.Id}; rows={reader.GetInt32(0)}; min id={(reader.IsDBNull(1) ? "null" : reader.GetInt32(1).ToString())}.");
                    }

                    await AssertRelationshipGraphOverwriteAsync(connection, transaction, seed.ClientContact.Id,
                        (db, id, ct) => new ClientContactPersonRepository(db).GetByIdForUpdateAsync(seed.ClientA.Id, id, ct),
                        (db, entity, ct) => new ClientContactPersonRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Deactivate(29), entity => entity.Client.Name!,
                        "Clients", "Name", seed.ClientA.Id, "Client concurrent graph risk");
                    await AssertVisitAddressFixtureExistsAsync(connection, transaction, seed.VisitAddress.Id);
                    await AssertRelationshipGraphOverwriteAsync(connection, transaction, seed.ClientFiscal.Id,
                        (db, id, ct) => new ClientFiscalDataDataRepository(db).GetByIdForUpdateAsync(seed.ClientA.Id, id, ct),
                        (db, entity, ct) => new ClientFiscalDataDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Deactivate(29), entity => entity.Client.Name!,
                        "Clients", "Name", seed.ClientA.Id, "Client fiscal concurrent graph risk");
                    await AssertVisitAddressFixtureExistsAsync(connection, transaction, seed.VisitAddress.Id);
                    await AssertRelationshipGraphOverwriteAsync(connection, transaction, seed.EmployeeContact.Id,
                        (db, id, ct) => new EmployeeContactPersonDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, id, ct),
                        (db, entity, ct) => new EmployeeContactPersonDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Deactivate(29), entity => entity.Employee!.Name!,
                        "Employees", "Name", seed.EmployeeA.Id, "Employee contact concurrent graph risk");
                    await AssertVisitAddressFixtureExistsAsync(connection, transaction, seed.VisitAddress.Id);
                    await AssertRelationshipGraphOverwriteAsync(connection, transaction, seed.EmployeeFiscal.Id,
                        (db, id, ct) => new EmployeeFiscalDataDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, id, ct),
                        (db, entity, ct) => new EmployeeFiscalDataDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Deactivate(29), entity => entity.Employee!.Name!,
                        "Employees", "Name", seed.EmployeeA.Id, "Employee fiscal concurrent graph risk");
                    await AssertVisitAddressFixtureExistsAsync(connection, transaction, seed.VisitAddress.Id);
                    await AssertRelationshipGraphOverwriteAsync(connection, transaction, seed.VisitAttachment.Id,
                        (db, id, ct) => new VisitAttachmentDataRepository(db).GetByIdForUpdateAsync(seed.VisitA.Id, id, ct),
                        (db, entity, ct) => new VisitAttachmentDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Deactivate(29), entity => entity.FileType!.MimeType!,
                        "FileTypes", "MimeType", seed.FileType.Id, "Visit attachment concurrent graph risk");
                    await AssertVisitAddressFixtureExistsAsync(connection, transaction, seed.VisitAddress.Id);
                    await AssertRelationshipGraphOverwriteAsync(connection, transaction, seed.VisitContact.Id,
                        (db, id, ct) => new VisitContactPersonDataRepository(db).GetByIdForUpdateAsync(seed.VisitA.Id, id, ct),
                        (db, entity, ct) => new VisitContactPersonDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Deactivate(29), entity => entity.Visit!.Description!,
                        "Visits", "Description", seed.VisitA.Id, "Visit contact concurrent graph risk");
                    await AssertVisitAddressFixtureExistsAsync(connection, transaction, seed.VisitAddress.Id);
                    await AssertRelationshipGraphOverwriteAsync(connection, transaction, seed.TenantContact.Id,
                        (db, id, ct) => new TenantContactPersonDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, entity, ct) => new TenantContactPersonDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Deactivate(29), entity => entity.Tenant!.Name!,
                        "Tenants", "Name", tenantId, "Tenant contact concurrent graph risk");
                    await AssertVisitAddressFixtureExistsAsync(connection, transaction, seed.VisitAddress.Id);
                    await AssertRelationshipGraphOverwriteAsync(connection, transaction, seed.TenantFiscal.Id,
                        (db, id, ct) => new TenantFiscalDataDataRepository(db).GetByIdForUpdateAsync(tenantId, id, ct),
                        (db, entity, ct) => new TenantFiscalDataDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Deactivate(29), entity => entity.Tenant!.Name!,
                        "Tenants", "Name", tenantId, "Tenant fiscal concurrent graph risk");
                    await AssertVisitAddressFixtureExistsAsync(connection, transaction, seed.VisitAddress.Id);
                    await AssertRelationshipGraphOverwriteAsync(connection, transaction, seed.StatusA.Id,
                        (db, id, ct) => new StatusDefinitionDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, entity, ct) => new StatusDefinitionDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Deactivate(29), entity => entity.StatusDomain.Code!,
                        "StatusDomains", "Code", seed.DomainA.Id, "Status definition concurrent graph risk");
                    await AssertStatusDefinitionTranslationUpdateAsync(connection, transaction, seed.StatusA.Id);
                    await AssertVisitAddressFixtureExistsAsync(connection, transaction, seed.VisitAddress.Id);
                    await AssertRelationshipGraphOverwriteAsync(connection, transaction, seed.UserPreferences.Id,
                        (db, id, ct) => new UserPreferencesDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, entity, ct) => new UserPreferencesDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Deactivate(29), entity => entity.User!.Name!,
                        "Users", "Name", seed.User.Id, "User preferences concurrent graph risk");
                    await AssertVisitAddressFixtureExistsAsync(connection, transaction, seed.VisitAddress.Id);
                    await AssertRelationshipGraphOverwriteAsync(connection, transaction, seed.SubscriptionPlanFileRule.Id,
                        (db, id, ct) => new SubscriptionPlanFileRuleDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, entity, ct) => new SubscriptionPlanFileRuleDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Deactivate(29), entity => entity.FileType!.MimeType!,
                        "FileTypes", "MimeType", seed.FileType.Id, "Plan file rule concurrent graph risk");
                    await AssertSubscriptionPlanFileRuleFileTypeChangeAsync(connection, transaction, seed);
                    await AssertVisitAddressFixtureExistsAsync(connection, transaction, seed.VisitAddress.Id);

                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.VehicleA.Id,
                        (db, id, ct) => new VehicleDataRepository(db).GetByIdAsync(id, ct),
                        entity => entity.Update(seed.StatusB.Id, seed.DomainB.Id, "RED vehicle", "Brand A", "Model A", 2026, null, null, 29),
                        entity => [entity.StatusDefinitionId, entity.StatusDomainId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.EmployeeA.Id,
                        (db, id, ct) => new EmployeeDataRepository(db).GetByIdAsync(id, ct),
                        entity => entity.Update(seed.StatusB.Id, seed.DomainB.Id, "RED employee", null, null, false, null, null, 29),
                        entity => [entity.StatusDefinitionId, entity.StatusDomainId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.ClientA.Id,
                        (db, id, ct) => new ClientRepository(db).GetByIdAsync(id, ct),
                        entity => entity.Update(entity.PartyTypeId, entity.AcquisitionSourceTypeId, null, null, "RED client", null, null, false, null, null, null, null, null, null, null, null, seed.StatusB.Id, seed.DomainB.Id, 29),
                        entity => [entity.StatusDefinitionId, entity.StatusDomainId],
                        writeContext =>
                        {
                            foreach (var entry in writeContext.ChangeTracker.Entries()
                                .Where(entry => entry.Entity is PartyTypeEntity or PartyTypeTranslationsEntity))
                                entry.State = EntityState.Unchanged;
                        });
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.VisitA.Id,
                        (db, id, ct) => new VisitDataRepository(db).GetByIdAsync(id, ct),
                        entity => entity.UpdateDetails(seed.ClientB.Id, seed.StatusB.Id, seed.DomainB.Id, "EUR", "RED visit", "test", DateTime.UtcNow, null, 10m, null, 29),
                        entity => [entity.ClientId, entity.StatusDefinitionId, entity.StatusDomainId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.VisitAddress.Id,
                        (db, id, ct) => new VisitAddressDataRepository(db).GetByIdAsync(seed.VisitA.Id, id, ct),
                        entity => entity.UpdateAddressInfo(seed.AddressTypeBId, "PT", "RED", null, null, null, "Lisboa", null, "1000-001", null, null, null, 29),
                        entity => [entity.AddressTypeId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.VisitTeamA.Id,
                        (db, id, ct) => new VisitTeamDataRepository(db).GetByIdAsync(id, ct),
                        entity => entity.Update(seed.VisitB.Id, entity.TeamId, DateTime.UtcNow, null, 29),
                        entity => [entity.VisitId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.VisitTeamEmployee.Id,
                        (db, id, ct) => new VisitTeamEmployeeDataRepository(db).GetByIdAsync(id, ct),
                        entity => entity.Update(seed.FunctionB.Id, false, DateTime.UtcNow, null, 29),
                        entity => [entity.VisitTeamFunctionId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.VisitTeamEquipment.Id,
                        (db, id, ct) => new VisitTeamEquipmentDataRepository(db).GetByIdAsync(id, ct),
                        entity => entity.Update(seed.VisitTeamB.Id, seed.EquipmentB.Id, 29),
                        entity => [entity.VisitTeamId, entity.EquipmentId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.VisitTeamVehicle.Id,
                        (db, id, ct) => new VisitTeamVehicleDataRepository(db).GetByIdAsync(id, ct),
                        entity => entity.Update(seed.VisitTeamB.Id, seed.VehicleB.Id, 29),
                        entity => [entity.VisitTeamId, entity.VehicleId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.ClientAddress.Id,
                        (db, id, ct) => new ClientAddressRepository(db).GetByIdAsync(seed.ClientA.Id, id, ct),
                        entity => entity.Update(seed.AddressTypeBId, "PT", "RED", null, null, null, "Porto", null, "4000-001", null, null, null, false, 29),
                        entity => [entity.AddressTypeId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.EmployeeAddress.Id,
                        (db, id, ct) => new EmployeeAddressDataRepository(db).GetByIdAsync(seed.EmployeeA.Id, id, ct),
                        entity => entity.UpdateAddressInfo(seed.AddressTypeBId, "PT", "RED", null, null, null, "Braga", null, "4700-001", null, null, null, 29),
                        entity => [entity.AddressTypeId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.EmployeeTeam.Id,
                        (db, id, ct) => new EmployeeTeamDataRepository(db).GetByIdAsync(seed.EmployeeA.Id, id, ct),
                        entity => entity.Update(seed.TeamB.Id, seed.EmployeeB.Id, false, DateTime.UtcNow, null, 29),
                        entity => [entity.TeamId, entity.EmployeeId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.TenantAddress.Id,
                        (db, id, ct) => new TenantAddressesDataRepository(db).GetByIdAsync(seed.TenantAddress.TenantId, id, ct),
                        entity => entity.Update(seed.AddressTypeBId, "PT", "RED", null, "Lisboa", null, "1000-001", null, null, null, null, null, 29),
                        entity => [entity.AddressTypeId]);
                    await AssertLegacyDetachedRedAsync(connection, transaction, seed.Subscription.Id,
                        (db, id, ct) => new SubscriptionDataRepository(db).GetByIdAsync(id, ct),
                        entity => entity.Update(seed.PlanB.Id, seed.StatusB.Id, seed.DomainB.Id, 11m, "month", "EUR", DateTime.UtcNow, DateTime.UtcNow.AddMonths(1), null, null, 29),
                        entity => [entity.SubscriptionPlanId, entity.StatusDefinitionId, entity.StatusDomainId]);

                    await VerifyAsync<VehicleEntity>(connection, transaction, seed.VehicleA.Id,
                        (db, id, ct) => new VehicleDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new VehicleDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new VehicleDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(seed.StatusB.Id, seed.DomainB.Id, "Updated plate", "Brand A", "Model A", 2026, null, null, 29),
                        entity => [entity.StatusDefinitionId, entity.StatusDomainId], [seed.StatusB.Id, seed.DomainB.Id]);

                    await VerifyAsync<EmployeeEntity>(connection, transaction, seed.EmployeeA.Id,
                        (db, id, ct) => new EmployeeDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new EmployeeDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new EmployeeDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(seed.StatusB.Id, seed.DomainB.Id, "Employee updated", null, null, false, null, null, 29),
                        entity => [entity.StatusDefinitionId, entity.StatusDomainId], [seed.StatusB.Id, seed.DomainB.Id]);

                    await VerifyAsync<ClientEntity>(connection, transaction, seed.ClientA.Id,
                        (db, id, ct) => new ClientRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new ClientRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new ClientRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(seed.PartyBId, entity.AcquisitionSourceTypeId, null, null, "Client updated", null, null, false, null, null, null, null, null, null, null, null, entity.StatusDefinitionId, entity.StatusDomainId, 29),
                        entity => [entity.PartyTypeId, entity.AcquisitionSourceTypeId, entity.StatusDefinitionId, entity.StatusDomainId],
                        [seed.PartyBId, seed.SourceAId, seed.StatusA.Id, seed.DomainA.Id]);

                    await VerifyAsync<ClientEntity>(connection, transaction, seed.ClientA.Id,
                        (db, id, ct) => new ClientRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new ClientRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new ClientRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(entity.PartyTypeId, seed.SourceBId, null, null, "Client updated", null, null, false, null, null, null, null, null, null, null, null, entity.StatusDefinitionId, entity.StatusDomainId, 29),
                        entity => [entity.AcquisitionSourceTypeId], [seed.SourceBId]);

                    await VerifyAsync<ClientEntity>(connection, transaction, seed.ClientA.Id,
                        (db, id, ct) => new ClientRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new ClientRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new ClientRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(entity.PartyTypeId, entity.AcquisitionSourceTypeId, null, null, "Client updated", null, null, false, null, null, null, null, null, null, null, null, seed.StatusB.Id, seed.DomainB.Id, 29),
                        entity => [entity.StatusDefinitionId, entity.StatusDomainId], [seed.StatusB.Id, seed.DomainB.Id]);

                    await VerifyAsync<VisitEntity>(connection, transaction, seed.VisitA.Id,
                        (db, id, ct) => new VisitDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new VisitDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new VisitDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.UpdateDetails(seed.ClientB.Id, entity.StatusDefinitionId, entity.StatusDomainId, "EUR", "Visit updated", "SQL test", DateTime.UtcNow, null, 10m, null, 29),
                        entity => [entity.ClientId], [seed.ClientB.Id]);

                    await VerifyAsync<VisitEntity>(connection, transaction, seed.VisitA.Id,
                        (db, id, ct) => new VisitDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new VisitDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new VisitDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.UpdateDetails(entity.ClientId, seed.StatusB.Id, seed.DomainB.Id, "EUR", "Visit updated", "SQL test", DateTime.UtcNow, null, 10m, null, 29),
                        entity => [entity.StatusDefinitionId, entity.StatusDomainId], [seed.StatusB.Id, seed.DomainB.Id]);

                    await VerifyAsync<VisitAddressesEntity>(connection, transaction, seed.VisitAddress.Id,
                        (db, id, ct) => new VisitAddressDataRepository(db).GetByIdForUpdateAsync(seed.VisitA.Id, id, ct),
                        (db, id, ct) => new VisitAddressDataRepository(db).GetByIdAsync(seed.VisitA.Id, id, ct),
                        (db, entity, ct) => new VisitAddressDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.UpdateAddressInfo(seed.AddressTypeBId, "PT", "Rua teste", null, null, null, "Lisboa", null, "1000-001", null, null, null, 29),
                        entity => [entity.AddressTypeId], [seed.AddressTypeBId]);

                    await VerifyAsync<VisitTeamEntity>(connection, transaction, seed.VisitTeamA.Id,
                        (db, id, ct) => new VisitTeamDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new VisitTeamDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new VisitTeamDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(seed.VisitB.Id, entity.TeamId, DateTime.UtcNow, null, 29),
                        entity => [entity.VisitId], [seed.VisitB.Id]);

                    await VerifyAsync<VisitTeamEntity>(connection, transaction, seed.VisitTeamA.Id,
                        (db, id, ct) => new VisitTeamDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new VisitTeamDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new VisitTeamDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(entity.VisitId, seed.TeamB.Id, DateTime.UtcNow, null, 29),
                        entity => [entity.TeamId], [seed.TeamB.Id]);

                    await VerifyAsync<VisitTeamEmployeeEntity>(connection, transaction, seed.VisitTeamEmployee.Id,
                        (db, id, ct) => new VisitTeamEmployeeDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new VisitTeamEmployeeDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new VisitTeamEmployeeDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(seed.FunctionB.Id, false, DateTime.UtcNow, null, 29),
                        entity => [entity.VisitTeamFunctionId], [seed.FunctionB.Id]);

                    await VerifyAsync<VisitTeamEquipmentEntity>(connection, transaction, seed.VisitTeamEquipment.Id,
                        (db, id, ct) => new VisitTeamEquipmentDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new VisitTeamEquipmentDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new VisitTeamEquipmentDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(seed.VisitTeamB.Id, entity.EquipmentId, 29),
                        entity => [entity.VisitTeamId], [seed.VisitTeamB.Id]);

                    await VerifyAsync<VisitTeamEquipmentEntity>(connection, transaction, seed.VisitTeamEquipment.Id,
                        (db, id, ct) => new VisitTeamEquipmentDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new VisitTeamEquipmentDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new VisitTeamEquipmentDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(entity.VisitTeamId, seed.EquipmentB.Id, 29),
                        entity => [entity.EquipmentId], [seed.EquipmentB.Id]);

                    await VerifyAsync<VisitTeamVehicleEntity>(connection, transaction, seed.VisitTeamVehicle.Id,
                        (db, id, ct) => new VisitTeamVehicleDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new VisitTeamVehicleDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new VisitTeamVehicleDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(seed.VisitTeamB.Id, entity.VehicleId, 29),
                        entity => [entity.VisitTeamId], [seed.VisitTeamB.Id]);

                    await VerifyAsync<VisitTeamVehicleEntity>(connection, transaction, seed.VisitTeamVehicle.Id,
                        (db, id, ct) => new VisitTeamVehicleDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new VisitTeamVehicleDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new VisitTeamVehicleDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(entity.VisitTeamId, seed.VehicleB.Id, 29),
                        entity => [entity.VehicleId], [seed.VehicleB.Id]);

                    await VerifyAsync<ClientAddressesEntity>(connection, transaction, seed.ClientAddress.Id,
                        (db, id, ct) => new ClientAddressRepository(db).GetByIdForUpdateAsync(seed.ClientA.Id, id, ct),
                        (db, id, ct) => new ClientAddressRepository(db).GetByIdAsync(seed.ClientA.Id, id, ct),
                        (db, entity, ct) => new ClientAddressRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(seed.AddressTypeBId, "PT", "Rua teste", null, null, null, "Porto", null, "4000-001", null, null, null, false, 29),
                        entity => [entity.AddressTypeId], [seed.AddressTypeBId]);

                    await VerifyAsync<EmployeeAddressesEntity>(connection, transaction, seed.EmployeeAddress.Id,
                        (db, id, ct) => new EmployeeAddressDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, id, ct),
                        (db, id, ct) => new EmployeeAddressDataRepository(db).GetByIdAsync(seed.EmployeeA.Id, id, ct),
                        (db, entity, ct) => new EmployeeAddressDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.UpdateAddressInfo(seed.AddressTypeBId, "PT", "Rua teste", null, null, null, "Braga", null, "4700-001", null, null, null, 29),
                        entity => [entity.AddressTypeId], [seed.AddressTypeBId]);

                    await VerifyAsync<EmployeeTeamEntity>(connection, transaction, seed.EmployeeTeam.Id,
                        (db, id, ct) => new EmployeeTeamDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, id, ct),
                        (db, id, ct) => new EmployeeTeamDataRepository(db).GetByIdAsync(seed.EmployeeA.Id, id, ct),
                        (db, entity, ct) => new EmployeeTeamDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(seed.TeamB.Id, entity.EmployeeId, false, DateTime.UtcNow, null, 29),
                        entity => [entity.TeamId], [seed.TeamB.Id]);

                    await VerifyAsync<EmployeeTeamEntity>(connection, transaction, seed.EmployeeTeam.Id,
                        (db, id, ct) => new EmployeeTeamDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, id, ct),
                        (db, id, ct) => new EmployeeTeamDataRepository(db).GetByIdAsync(seed.EmployeeB.Id, id, ct),
                        (db, entity, ct) => new EmployeeTeamDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(entity.TeamId, seed.EmployeeB.Id, false, DateTime.UtcNow, null, 29),
                        entity => [entity.EmployeeId], [seed.EmployeeB.Id]);

                    await VerifyAsync<TenantAddressesEntity>(connection, transaction, seed.TenantAddress.Id,
                        (db, id, ct) => new TenantAddressesDataRepository(db).GetByIdForUpdateAsync(seed.TenantAddress.TenantId, id, ct),
                        (db, id, ct) => new TenantAddressesDataRepository(db).GetByIdAsync(seed.TenantAddress.TenantId, id, ct),
                        (db, entity, ct) => new TenantAddressesDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(seed.AddressTypeBId, "PT", "Rua teste", null, "Lisboa", null, "1000-001", null, null, null, null, null, 29),
                        entity => [entity.AddressTypeId], [seed.AddressTypeBId]);

                    await VerifyAsync<SubscriptionEntity>(connection, transaction, seed.Subscription.Id,
                        (db, id, ct) => new SubscriptionDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new SubscriptionDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new SubscriptionDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(seed.PlanB.Id, entity.StatusDefinitionId, entity.StatusDomainId, 11m, "month", "EUR", DateTime.UtcNow, DateTime.UtcNow.AddMonths(1), null, null, 29),
                        entity => [entity.SubscriptionPlanId], [seed.PlanB.Id]);

                    await VerifyAsync<SubscriptionEntity>(connection, transaction, seed.Subscription.Id,
                        (db, id, ct) => new SubscriptionDataRepository(db).GetByIdForUpdateAsync(id, ct),
                        (db, id, ct) => new SubscriptionDataRepository(db).GetByIdAsync(id, ct),
                        (db, entity, ct) => new SubscriptionDataRepository(db).UpdateAsync(entity, ct),
                        entity => entity.Update(entity.SubscriptionPlanId, seed.StatusB.Id, seed.DomainB.Id, 11m, "month", "EUR", DateTime.UtcNow, DateTime.UtcNow.AddMonths(1), null, null, 29),
                        entity => [entity.StatusDefinitionId, entity.StatusDomainId], [seed.StatusB.Id, seed.DomainB.Id]);

                    await AssertSubscriptionLifecycleAsync(connection, transaction, seed.Subscription.Id);
                    await AssertRelationshipLifecyclesAsync(connection, transaction, seed);
                    await AssertTenantIsolationAsync(connection, transaction, seed, otherTenantId.Value);

                    Assert.Empty(_graphUpdateFailures);

                    await transaction.RollbackAsync();
                    rolledBack = true;
                }
                finally
                {
                    if (!rolledBack)
                        await transaction.RollbackAsync();
                }
            }
            finally
            {
                try
                {
                    await SqlRlsSessionContext.ResetAsync(connection, CancellationToken.None);
                }
                catch
                {
                    SqlConnection.ClearPool(connection);
                    throw;
                }
            }
        }
        finally
        {
            if (otherTenantId.HasValue)
                await tenantFixture.DeleteAsync(otherTenantId.Value);
            await tenantFixture.DeleteAsync(tenantId);
        }
    }

    private static async Task VerifyAsync<TEntity>(
        SqlConnection connection,
        SqlTransaction transaction,
        int id,
        Func<GeritDbContext, int, CancellationToken, Task<TEntity?>> trackedRead,
        Func<GeritDbContext, int, CancellationToken, Task<TEntity?>> read,
        Func<GeritDbContext, TEntity, CancellationToken, Task<bool>> save,
        Action<TEntity> change,
        Func<TEntity, int[]> readKeys,
        int[] expectedKeys)
        where TEntity : Entity
    {
        var savepoint = $"R{Guid.NewGuid():N}"[..32];
        transaction.Save(savepoint);
        try
        {
            await using (var db = CreateContext(connection, transaction))
            {
                var entity = await trackedRead(db, id, CancellationToken.None);
                Assert.NotNull(entity);
                Assert.Equal(EntityState.Unchanged, db.Entry(entity).State);
                change(entity);
                Assert.Equal(EntityState.Modified, db.Entry(entity).State);
                var changed = db.ChangeTracker.Entries()
                    .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                    .ToArray();
                Assert.Single(changed);
                Assert.Same(entity, changed[0].Entity);
                Assert.True(await save(db, entity, CancellationToken.None));
                Assert.Equal(EntityState.Unchanged, db.Entry(entity).State);
            }

            await using var verification = CreateContext(connection, transaction);
            var persisted = await read(verification, id, CancellationToken.None);
            Assert.NotNull(persisted);
            Assert.Equal(expectedKeys, readKeys(persisted));
            Assert.Equal(17, persisted.CreatedBy);
            Assert.Equal(29, persisted.ModifiedBy);
            Assert.True(persisted.ModifiedAt.HasValue);
            Assert.True((bool)typeof(TEntity).GetProperty("IsActive")!.GetValue(persisted)!);
            Assert.False((bool)typeof(TEntity).GetProperty("IsDeleted")!.GetValue(persisted)!);
        }
        finally
        {
            transaction.Rollback(savepoint);
        }
    }

    private static async Task AssertLegacyDetachedRedAsync<TEntity>(
        SqlConnection connection,
        SqlTransaction transaction,
        int id,
        Func<GeritDbContext, int, CancellationToken, Task<TEntity?>> read,
        Action<TEntity> change,
        Func<TEntity, int[]> readKeys,
        Action<GeritDbContext>? preserveExistingCatalogs = null)
        where TEntity : Entity
    {
        var savepoint = $"D{Guid.NewGuid():N}"[..32];
        transaction.Save(savepoint);
        try
        {
            TEntity detached;
            int[] originalKeys;
            await using (var readContext = CreateContext(connection, transaction))
            {
                detached = Assert.IsType<TEntity>(await read(readContext, id, CancellationToken.None));
                Assert.Equal(EntityState.Detached, readContext.Entry(detached).State);
                originalKeys = readKeys(detached);
                change(detached);
                Assert.NotEqual(originalKeys, readKeys(detached));
            }

            await using (var writeContext = CreateContext(connection, transaction))
            {
                writeContext.Set<TEntity>().Update(detached);
                Assert.Contains(writeContext.ChangeTracker.Entries(), entry =>
                    !ReferenceEquals(entry.Entity, detached) && entry.State == EntityState.Modified);
                preserveExistingCatalogs?.Invoke(writeContext);
                await writeContext.SaveChangesAsync();
            }

            await using var verifyContext = CreateContext(connection, transaction);
            var persisted = await read(verifyContext, id, CancellationToken.None);
            Assert.NotNull(persisted);
            Assert.Equal(originalKeys, readKeys(persisted));
        }
        finally
        {
            transaction.Rollback(savepoint);
        }
    }

    private async Task AssertRelationshipGraphOverwriteAsync<TEntity>(
        SqlConnection connection,
        SqlTransaction transaction,
        int id,
        Func<GeritDbContext, int, CancellationToken, Task<TEntity?>> read,
        Func<GeritDbContext, TEntity, CancellationToken, Task<bool>> save,
        Action<TEntity> lifecycle,
        Func<TEntity, string> readRelatedValue,
        string relatedTable,
        string relatedColumn,
        int relatedId,
        string concurrentValue)
        where TEntity : Entity
    {
        var savepoint = $"G{Guid.NewGuid():N}"[..32];
        transaction.Save(savepoint);
        try
        {
            var capture = new GraphUpdateSqlCapture();
            await using var updateContext = CreateContext(connection, transaction, capture);
            var tracked = Assert.IsType<TEntity>(await read(updateContext, id, CancellationToken.None));
            Assert.Equal(EntityState.Unchanged, updateContext.Entry(tracked).State);
            Assert.All(updateContext.ChangeTracker.Entries().Where(entry => !ReferenceEquals(entry.Entity, tracked)),
                entry => Assert.Equal(EntityState.Unchanged, entry.State));
            var originalValue = readRelatedValue(tracked);
            var originalAudit = await ReadRelatedAuditAsync(connection, transaction, relatedTable, relatedId);

            var concurrentCreatedAt = new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc);
            await using (var concurrent = connection.CreateCommand())
            {
                concurrent.Transaction = transaction;
                concurrent.CommandText = $"UPDATE dbo.[{relatedTable}] SET [{relatedColumn}] = @value, [CreatedBy] = @createdBy, [CreatedAt] = @createdAt WHERE Id = @id";
                concurrent.Parameters.AddWithValue("@value", concurrentValue);
                concurrent.Parameters.AddWithValue("@createdBy", 29);
                concurrent.Parameters.AddWithValue("@createdAt", concurrentCreatedAt);
                concurrent.Parameters.AddWithValue("@id", relatedId);
                Assert.Equal(1, await concurrent.ExecuteNonQueryAsync());
            }
            Assert.Equal(concurrentValue, await ReadRelatedValueAsync(connection, transaction, relatedTable, relatedColumn, relatedId));
            Assert.Equal(new AuditSnapshot(29, concurrentCreatedAt), await ReadRelatedAuditAsync(connection, transaction, relatedTable, relatedId));

            lifecycle(tracked);
            Assert.All(updateContext.ChangeTracker.Entries().Where(entry => !ReferenceEquals(entry.Entity, tracked)),
                entry => Assert.Equal(EntityState.Unchanged, entry.State));
            Assert.True(await save(updateContext, tracked, CancellationToken.None));

            var afterUpdate = await ReadRelatedValueAsync(connection, transaction, relatedTable, relatedColumn, relatedId);
            var auditAfterUpdate = await ReadRelatedAuditAsync(connection, transaction, relatedTable, relatedId);
            var relatedUpdates = capture.Commands
                .Where(sql => sql.Contains($"UPDATE [dbo].[{relatedTable}]", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            var preserved = string.Equals(concurrentValue, afterUpdate, StringComparison.Ordinal) &&
                auditAfterUpdate == new AuditSnapshot(29, concurrentCreatedAt) &&
                relatedUpdates.Length == 0;
            if (!preserved)
            {
                var failure = $"{typeof(TEntity).Name}: relatedValue='{afterUpdate}' (expected concurrent '{concurrentValue}'), auditPreserved={auditAfterUpdate == new AuditSnapshot(29, concurrentCreatedAt)}, relatedUpdateSql={relatedUpdates.Length > 0}";
                _graphUpdateFailures.Add(failure);
                _output.WriteLine($"RED {failure}");
                if (relatedUpdates.Length > 0)
                {
                    var updateSql = string.Join(Environment.NewLine, relatedUpdates);
                    Assert.Contains("[CreatedBy]", updateSql, StringComparison.OrdinalIgnoreCase);
                    Assert.Contains("[CreatedAt]", updateSql, StringComparison.OrdinalIgnoreCase);
                }
            }
            else
            {
                Assert.NotEqual(originalValue, concurrentValue);
                Assert.NotEqual(originalAudit, new AuditSnapshot(29, concurrentCreatedAt));
                _output.WriteLine($"GREEN {typeof(TEntity).Name}: concurrent related value and audit preserved; no related UPDATE SQL.");
            }
        }
        finally
        {
            transaction.Rollback(savepoint);
        }
    }

    private static async Task<string> ReadRelatedValueAsync(SqlConnection connection, SqlTransaction transaction, string table, string column, int id)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT [{column}] FROM dbo.[{table}] WHERE Id = @id";
        command.Parameters.AddWithValue("@id", id);
        return Assert.IsType<string>(await command.ExecuteScalarAsync());
    }

    private static async Task<AuditSnapshot> ReadRelatedAuditAsync(SqlConnection connection, SqlTransaction transaction, string table, int id)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT CreatedBy, CreatedAt FROM dbo.[{table}] WHERE Id = @id";
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return new AuditSnapshot(reader.GetInt32(0), reader.GetDateTime(1));
    }

    private readonly record struct AuditSnapshot(int CreatedBy, DateTime CreatedAt);

    private static async Task AssertVisitAddressFixtureExistsAsync(SqlConnection connection, SqlTransaction transaction, int id)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM dbo.VisitAddresses WHERE Id = @id";
        command.Parameters.AddWithValue("@id", id);
        Assert.Equal(1, Convert.ToInt32(await command.ExecuteScalarAsync()));
    }

    private static async Task AssertSubscriptionLifecycleAsync(SqlConnection connection, SqlTransaction transaction, int id)
    {
        await using (var db = CreateContext(connection, transaction))
        {
            var repository = new SubscriptionDataRepository(db);
            var entity = await repository.GetByIdForUpdateAsync(id, CancellationToken.None);
            Assert.NotNull(entity);
            entity.Cancel("SQL test cancellation", cancelAtPeriodEnd: true, modifiedBy: 41);
            Assert.True(await repository.UpdateAsync(entity, CancellationToken.None));
        }
        await using (var db = CreateContext(connection, transaction))
        {
            var repository = new SubscriptionDataRepository(db);
            var entity = await repository.GetByIdForUpdateAsync(id, CancellationToken.None);
            Assert.NotNull(entity);
            Assert.True(entity.CancelAtPeriodEnd);
            Assert.Equal("SQL test cancellation", entity.CancellationReason);
            var oldEnd = entity.CurrentPeriodEnd;
            entity.Renew(oldEnd.AddMonths(1), modifiedBy: 42);
            Assert.True(await repository.UpdateAsync(entity, CancellationToken.None));
        }
        await using var verification = CreateContext(connection, transaction);
        var persisted = await new SubscriptionDataRepository(verification).GetByIdAsync(id, CancellationToken.None);
        Assert.NotNull(persisted);
        Assert.True(persisted.IsActive);
        Assert.False(persisted.CancelAtPeriodEnd);
        Assert.Null(persisted.CanceledAt);
        Assert.Null(persisted.CancellationReason);
        Assert.Equal(42, persisted.ModifiedBy);
    }

    private static async Task AssertSubscriptionPlanFileRuleFileTypeChangeAsync(SqlConnection connection, SqlTransaction transaction, SeededData seed)
    {
        var capture = new GraphUpdateSqlCapture();
        int createdBy;
        DateTime createdAt;
        await using (var db = CreateContext(connection, transaction, capture))
        {
            var repository = new SubscriptionPlanFileRuleDataRepository(db);
            var rule = Assert.IsType<SubscriptionPlanFileRulesEntity>(
                await repository.GetByIdForUpdateAsync(seed.SubscriptionPlanFileRule.Id, CancellationToken.None));
            Assert.Equal(seed.FileType.Id, rule.FileTypeId);
            var originalFileType = Assert.IsType<FileTypeEntity>(rule.FileType);
            Assert.Equal(EntityState.Unchanged, db.Entry(rule).State);
            Assert.Equal(EntityState.Unchanged, db.Entry(originalFileType).State);
            createdBy = rule.CreatedBy;
            createdAt = rule.CreatedAt;

            rule.Update(seed.FileTypeB.Id, rule.MaxFileSizeMB, modifiedBy: 43);
            Assert.Equal(EntityState.Modified, db.Entry(rule).State);
            Assert.Equal(EntityState.Unchanged, db.Entry(originalFileType).State);
            Assert.True(await repository.UpdateAsync(rule, CancellationToken.None));
        }

        await using var verify = CreateContext(connection, transaction);
        var persisted = await verify.Set<SubscriptionPlanFileRulesEntity>()
            .AsNoTracking()
            .SingleAsync(entity => entity.Id == seed.SubscriptionPlanFileRule.Id);
        Assert.Equal(seed.FileTypeB.Id, persisted.FileTypeId);
        Assert.Equal(createdBy, persisted.CreatedBy);
        Assert.Equal(createdAt, persisted.CreatedAt);
        Assert.Equal(43, persisted.ModifiedBy);
        Assert.Contains(capture.Commands, sql => sql.Contains("UPDATE [dbo].[SubscriptionPlanFileRules]", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(capture.Commands, sql => sql.Contains("UPDATE [dbo].[FileTypes]", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task AssertStatusDefinitionTranslationUpdateAsync(SqlConnection connection, SqlTransaction transaction, int statusDefinitionId)
    {
        const string updatedName = "Graph risk legitimate status translation update";
        const string updatedDescription = "fixture updated translation";
        var capture = new GraphUpdateSqlCapture();
        int tenantId;
        int createdBy;
        DateTime createdAt;
        string? statusDomainCode;
        string? tenantName;

        await using (var db = CreateContext(connection, transaction, capture))
        {
            var repository = new StatusDefinitionDataRepository(db);
            var status = Assert.IsType<StatusDefinitionEntity>(
                await repository.GetByIdForUpdateAsync(statusDefinitionId, CancellationToken.None));
            Assert.NotEmpty(status.Translations);
            tenantId = status.TenantId;
            createdBy = status.CreatedBy;
            createdAt = status.CreatedAt;
            statusDomainCode = status.StatusDomain.Code;
            tenantName = status.Tenant.Name;

            var rootEntry = db.Entry(status);
            var domainEntry = db.Entry(status.StatusDomain);
            var tenantEntry = db.Entry(status.Tenant);
            var translationEntry = db.Entry(Assert.Single(status.Translations));
            Assert.Equal(EntityState.Unchanged, rootEntry.State);
            Assert.Equal(EntityState.Unchanged, domainEntry.State);
            Assert.Equal(EntityState.Unchanged, tenantEntry.State);
            Assert.Equal(EntityState.Unchanged, translationEntry.State);

            status.Translations.Single().Update(updatedName, updatedDescription);
            db.ChangeTracker.DetectChanges();
            Assert.Equal(EntityState.Unchanged, rootEntry.State);
            Assert.Equal(EntityState.Unchanged, domainEntry.State);
            Assert.Equal(EntityState.Unchanged, tenantEntry.State);
            Assert.Equal(EntityState.Modified, translationEntry.State);
            Assert.Single(db.ChangeTracker.Entries().Where(entry => entry.State == EntityState.Modified));
            Assert.True(await repository.UpdateAsync(status, CancellationToken.None));
        }

        Assert.Contains(capture.Commands, sql => sql.Contains("UPDATE [dbo].[StatusDefinitionTranslations]", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(capture.Commands, sql => sql.Contains("UPDATE [dbo].[StatusDefinitions]", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(capture.Commands, sql => sql.Contains("UPDATE [dbo].[StatusDomains]", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(capture.Commands, sql => sql.Contains("UPDATE [dbo].[StatusDomainTranslations]", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(capture.Commands, sql => sql.Contains("UPDATE [dbo].[Tenants]", StringComparison.OrdinalIgnoreCase));

        await using var verify = CreateContext(connection, transaction);
        var persisted = Assert.IsType<StatusDefinitionEntity>(
            await new StatusDefinitionDataRepository(verify).GetByIdAsync(statusDefinitionId, CancellationToken.None));
        Assert.Equal(tenantId, persisted.TenantId);
        Assert.Equal(createdBy, persisted.CreatedBy);
        Assert.Equal(createdAt, persisted.CreatedAt);
        Assert.Null(persisted.ModifiedBy);
        Assert.Null(persisted.ModifiedAt);
        Assert.Equal(statusDomainCode, persisted.StatusDomain.Code);
        Assert.Equal(tenantName, persisted.Tenant.Name);
        var persistedTranslation = Assert.Single(persisted.Translations);
        Assert.Equal(updatedName, persistedTranslation.Name);
        Assert.Equal(updatedDescription, persistedTranslation.Description);
    }

    private static async Task AssertTenantIsolationAsync(SqlConnection connection, SqlTransaction transaction, SeededData seed, int otherTenantId)
    {
        await SetTenantContextAsync(connection, otherTenantId, transaction);
        await using var db = CreateContext(connection, transaction);
        Assert.Null(await new VehicleDataRepository(db).GetByIdAsync(seed.VehicleA.Id, CancellationToken.None));
        Assert.Null(await new VehicleDataRepository(db).GetByIdForUpdateAsync(seed.VehicleA.Id, CancellationToken.None));
        Assert.Null(await new EmployeeDataRepository(db).GetByIdAsync(seed.EmployeeA.Id, CancellationToken.None));
        Assert.Null(await new EmployeeDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, CancellationToken.None));
        Assert.Null(await new ClientRepository(db).GetByIdAsync(seed.ClientA.Id, CancellationToken.None));
        Assert.Null(await new ClientRepository(db).GetByIdForUpdateAsync(seed.ClientA.Id, CancellationToken.None));
        Assert.Null(await new VisitDataRepository(db).GetByIdAsync(seed.VisitA.Id, CancellationToken.None));
        Assert.Null(await new VisitDataRepository(db).GetByIdForUpdateAsync(seed.VisitA.Id, CancellationToken.None));
        Assert.Null(await new VisitAddressDataRepository(db).GetByIdAsync(seed.VisitA.Id, seed.VisitAddress.Id, CancellationToken.None));
        Assert.Null(await new VisitAddressDataRepository(db).GetByIdForUpdateAsync(seed.VisitA.Id, seed.VisitAddress.Id, CancellationToken.None));
        Assert.Null(await new VisitTeamDataRepository(db).GetByIdAsync(seed.VisitTeamA.Id, CancellationToken.None));
        Assert.Null(await new VisitTeamDataRepository(db).GetByIdForUpdateAsync(seed.VisitTeamA.Id, CancellationToken.None));
        Assert.Null(await new VisitTeamEmployeeDataRepository(db).GetByIdAsync(seed.VisitTeamEmployee.Id, CancellationToken.None));
        Assert.Null(await new VisitTeamEmployeeDataRepository(db).GetByIdForUpdateAsync(seed.VisitTeamEmployee.Id, CancellationToken.None));
        Assert.Null(await new VisitTeamEquipmentDataRepository(db).GetByIdAsync(seed.VisitTeamEquipment.Id, CancellationToken.None));
        Assert.Null(await new VisitTeamEquipmentDataRepository(db).GetByIdForUpdateAsync(seed.VisitTeamEquipment.Id, CancellationToken.None));
        Assert.Null(await new VisitTeamVehicleDataRepository(db).GetByIdAsync(seed.VisitTeamVehicle.Id, CancellationToken.None));
        Assert.Null(await new VisitTeamVehicleDataRepository(db).GetByIdForUpdateAsync(seed.VisitTeamVehicle.Id, CancellationToken.None));
        Assert.Null(await new ClientAddressRepository(db).GetByIdAsync(seed.ClientA.Id, seed.ClientAddress.Id, CancellationToken.None));
        Assert.Null(await new ClientAddressRepository(db).GetByIdForUpdateAsync(seed.ClientA.Id, seed.ClientAddress.Id, CancellationToken.None));
        Assert.Null(await new EmployeeAddressDataRepository(db).GetByIdAsync(seed.EmployeeA.Id, seed.EmployeeAddress.Id, CancellationToken.None));
        Assert.Null(await new EmployeeAddressDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, seed.EmployeeAddress.Id, CancellationToken.None));
        Assert.Null(await new EmployeeTeamDataRepository(db).GetByIdAsync(seed.EmployeeA.Id, seed.EmployeeTeam.Id, CancellationToken.None));
        Assert.Null(await new EmployeeTeamDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, seed.EmployeeTeam.Id, CancellationToken.None));
        Assert.Null(await new TenantAddressesDataRepository(db).GetByIdAsync(seed.TenantAddress.TenantId, seed.TenantAddress.Id, CancellationToken.None));
        Assert.Null(await new TenantAddressesDataRepository(db).GetByIdForUpdateAsync(seed.TenantAddress.TenantId, seed.TenantAddress.Id, CancellationToken.None));
        Assert.Null(await new SubscriptionDataRepository(db).GetByIdAsync(seed.Subscription.Id, CancellationToken.None));
        Assert.Null(await new SubscriptionDataRepository(db).GetByIdForUpdateAsync(seed.Subscription.Id, CancellationToken.None));
        Assert.Null(await new ClientContactPersonRepository(db).GetByIdAsync(seed.ClientA.Id, seed.ClientContact.Id, CancellationToken.None));
        Assert.Null(await new ClientContactPersonRepository(db).GetByIdForUpdateAsync(seed.ClientA.Id, seed.ClientContact.Id, CancellationToken.None));
        Assert.Null(await new ClientFiscalDataDataRepository(db).GetByIdAsync(seed.ClientA.Id, seed.ClientFiscal.Id, CancellationToken.None));
        Assert.Null(await new ClientFiscalDataDataRepository(db).GetByIdForUpdateAsync(seed.ClientA.Id, seed.ClientFiscal.Id, CancellationToken.None));
        Assert.Null(await new EmployeeContactPersonDataRepository(db).GetByIdAsync(seed.EmployeeA.Id, seed.EmployeeContact.Id, CancellationToken.None));
        Assert.Null(await new EmployeeContactPersonDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, seed.EmployeeContact.Id, CancellationToken.None));
        Assert.Null(await new EmployeeFiscalDataDataRepository(db).GetByIdAsync(seed.EmployeeA.Id, seed.EmployeeFiscal.Id, CancellationToken.None));
        Assert.Null(await new EmployeeFiscalDataDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, seed.EmployeeFiscal.Id, CancellationToken.None));
        Assert.Null(await new VisitAttachmentDataRepository(db).GetByIdAsync(seed.VisitA.Id, seed.VisitAttachment.Id, CancellationToken.None));
        Assert.Null(await new VisitAttachmentDataRepository(db).GetByIdForUpdateAsync(seed.VisitA.Id, seed.VisitAttachment.Id, CancellationToken.None));
        Assert.Null(await new VisitContactPersonDataRepository(db).GetByIdAsync(seed.VisitA.Id, seed.VisitContact.Id, CancellationToken.None));
        Assert.Null(await new VisitContactPersonDataRepository(db).GetByIdForUpdateAsync(seed.VisitA.Id, seed.VisitContact.Id, CancellationToken.None));
        Assert.Null(await new TenantContactPersonDataRepository(db).GetByIdAsync(seed.TenantContact.Id, CancellationToken.None));
        Assert.Null(await new TenantContactPersonDataRepository(db).GetByIdForUpdateAsync(seed.TenantContact.Id, CancellationToken.None));
        Assert.Null(await new TenantFiscalDataDataRepository(db).GetByIdAsync(seed.TenantFiscal.TenantId, seed.TenantFiscal.Id, CancellationToken.None));
        Assert.Null(await new TenantFiscalDataDataRepository(db).GetByIdForUpdateAsync(seed.TenantFiscal.TenantId, seed.TenantFiscal.Id, CancellationToken.None));
        Assert.Null(await new StatusDefinitionDataRepository(db).GetByIdAsync(seed.StatusA.Id, CancellationToken.None));
        Assert.Null(await new StatusDefinitionDataRepository(db).GetByIdForUpdateAsync(seed.StatusA.Id, CancellationToken.None));
        Assert.Null(await new UserPreferencesDataRepository(db).GetByIdAsync(seed.UserPreferences.Id, CancellationToken.None));
        Assert.Null(await new UserPreferencesDataRepository(db).GetByIdForUpdateAsync(seed.UserPreferences.Id, CancellationToken.None));
    }

    private static async Task AssertRelationshipLifecyclesAsync(SqlConnection connection, SqlTransaction transaction, SeededData seed)
    {
        await AssertLifecycleAsync<ClientContactPersonsEntity>(connection, transaction, seed.ClientContact.Id,
            (db, id, ct) => new ClientContactPersonRepository(db).GetByIdForUpdateAsync(seed.ClientA.Id, id, ct),
            (db, entity, ct) => new ClientContactPersonRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<ClientFiscalDataEntity>(connection, transaction, seed.ClientFiscal.Id,
            (db, id, ct) => new ClientFiscalDataDataRepository(db).GetByIdForUpdateAsync(seed.ClientA.Id, id, ct),
            (db, entity, ct) => new ClientFiscalDataDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<EmployeeContactPersonsEntity>(connection, transaction, seed.EmployeeContact.Id,
            (db, id, ct) => new EmployeeContactPersonDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, id, ct),
            (db, entity, ct) => new EmployeeContactPersonDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<EmployeeFiscalDataEntity>(connection, transaction, seed.EmployeeFiscal.Id,
            (db, id, ct) => new EmployeeFiscalDataDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, id, ct),
            (db, entity, ct) => new EmployeeFiscalDataDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<VisitAttachmentsEntity>(connection, transaction, seed.VisitAttachment.Id,
            (db, id, ct) => new VisitAttachmentDataRepository(db).GetByIdForUpdateAsync(seed.VisitA.Id, id, ct),
            (db, entity, ct) => new VisitAttachmentDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<VisitContactPersonsEntity>(connection, transaction, seed.VisitContact.Id,
            (db, id, ct) => new VisitContactPersonDataRepository(db).GetByIdForUpdateAsync(seed.VisitA.Id, id, ct),
            (db, entity, ct) => new VisitContactPersonDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<TenantContactPersonsEntity>(connection, transaction, seed.TenantContact.Id,
            (db, id, ct) => new TenantContactPersonDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new TenantContactPersonDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<TenantFiscalDataEntity>(connection, transaction, seed.TenantFiscal.Id,
            (db, id, ct) => new TenantFiscalDataDataRepository(db).GetByIdForUpdateAsync(seed.TenantFiscal.TenantId, id, ct),
            (db, entity, ct) => new TenantFiscalDataDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<StatusDefinitionEntity>(connection, transaction, seed.StatusA.Id,
            (db, id, ct) => new StatusDefinitionDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new StatusDefinitionDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<UserPreferencesEntity>(connection, transaction, seed.UserPreferences.Id,
            (db, id, ct) => new UserPreferencesDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new UserPreferencesDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<SubscriptionPlanFileRulesEntity>(connection, transaction, seed.SubscriptionPlanFileRule.Id,
            (db, id, ct) => new SubscriptionPlanFileRuleDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new SubscriptionPlanFileRuleDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));

        await AssertLifecycleAsync<VehicleEntity>(connection, transaction, seed.VehicleA.Id,
            (db, id, ct) => new VehicleDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new VehicleDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<EmployeeEntity>(connection, transaction, seed.EmployeeA.Id,
            (db, id, ct) => new EmployeeDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new EmployeeDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<ClientEntity>(connection, transaction, seed.ClientA.Id,
            (db, id, ct) => new ClientRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new ClientRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<VisitEntity>(connection, transaction, seed.VisitA.Id,
            (db, id, ct) => new VisitDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new VisitDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<VisitAddressesEntity>(connection, transaction, seed.VisitAddress.Id,
            (db, id, ct) => new VisitAddressDataRepository(db).GetByIdForUpdateAsync(seed.VisitA.Id, id, ct),
            (db, entity, ct) => new VisitAddressDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<VisitTeamEntity>(connection, transaction, seed.VisitTeamA.Id,
            (db, id, ct) => new VisitTeamDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new VisitTeamDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<VisitTeamEmployeeEntity>(connection, transaction, seed.VisitTeamEmployee.Id,
            (db, id, ct) => new VisitTeamEmployeeDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new VisitTeamEmployeeDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<VisitTeamEquipmentEntity>(connection, transaction, seed.VisitTeamEquipment.Id,
            (db, id, ct) => new VisitTeamEquipmentDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new VisitTeamEquipmentDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<VisitTeamVehicleEntity>(connection, transaction, seed.VisitTeamVehicle.Id,
            (db, id, ct) => new VisitTeamVehicleDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new VisitTeamVehicleDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<ClientAddressesEntity>(connection, transaction, seed.ClientAddress.Id,
            (db, id, ct) => new ClientAddressRepository(db).GetByIdForUpdateAsync(seed.ClientA.Id, id, ct),
            (db, entity, ct) => new ClientAddressRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<EmployeeAddressesEntity>(connection, transaction, seed.EmployeeAddress.Id,
            (db, id, ct) => new EmployeeAddressDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, id, ct),
            (db, entity, ct) => new EmployeeAddressDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<EmployeeTeamEntity>(connection, transaction, seed.EmployeeTeam.Id,
            (db, id, ct) => new EmployeeTeamDataRepository(db).GetByIdForUpdateAsync(seed.EmployeeA.Id, id, ct),
            (db, entity, ct) => new EmployeeTeamDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
        await AssertLifecycleAsync<TenantAddressesEntity>(connection, transaction, seed.TenantAddress.Id,
            (db, id, ct) => new TenantAddressesDataRepository(db).GetByIdForUpdateAsync(seed.TenantAddress.TenantId, id, ct),
            (db, entity, ct) => new TenantAddressesDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(), entity => entity.Activate(), entity => entity.Delete());
        await AssertLifecycleAsync<SubscriptionEntity>(connection, transaction, seed.Subscription.Id,
            (db, id, ct) => new SubscriptionDataRepository(db).GetByIdForUpdateAsync(id, ct),
            (db, entity, ct) => new SubscriptionDataRepository(db).UpdateAsync(entity, ct),
            entity => entity.Deactivate(41), entity => entity.Activate(42), entity => entity.Delete(43));
    }

    private static async Task AssertLifecycleAsync<TEntity>(
        SqlConnection connection,
        SqlTransaction transaction,
        int id,
        Func<GeritDbContext, int, CancellationToken, Task<TEntity?>> readForUpdate,
        Func<GeritDbContext, TEntity, CancellationToken, Task<bool>> update,
        Action<TEntity> deactivate,
        Action<TEntity> activate,
        Action<TEntity> delete)
        where TEntity : Entity
    {
        await PersistLifecycleStateAsync(active: false, deleted: false, readForUpdate, update, deactivate);
        await PersistLifecycleStateAsync(active: true, deleted: false, readForUpdate, update, activate);
        await PersistLifecycleStateAsync(active: false, deleted: true, readForUpdate, update, delete);

        async Task PersistLifecycleStateAsync(bool active, bool deleted, Func<GeritDbContext, int, CancellationToken, Task<TEntity?>> load,
            Func<GeritDbContext, TEntity, CancellationToken, Task<bool>> save, Action<TEntity> transition)
        {
            await using (var write = CreateContext(connection, transaction))
            {
                var entity = Assert.IsType<TEntity>(await load(write, id, CancellationToken.None));
                transition(entity);
                Assert.True(await save(write, entity, CancellationToken.None));
            }

            await using var verify = CreateContext(connection, transaction);
            var persisted = await verify.Set<TEntity>().IgnoreQueryFilters().SingleAsync(entity => entity.Id == id);
            Assert.Equal(active, (bool)typeof(TEntity).GetProperty("IsActive")!.GetValue(persisted)!);
            Assert.Equal(deleted, (bool)typeof(TEntity).GetProperty("IsDeleted")!.GetValue(persisted)!);
        }
    }

    private static async Task<SeededData> SeedAsync(SqlConnection connection, SqlTransaction transaction, int tenantId)
    {
        await using var db = CreateContext(connection, transaction);
        var suffix = Guid.NewGuid().ToString("N");
        var sourceA = new AcquisitionSourceTypeEntity($"REL_SQL_A_{suffix}", 17);
        var sourceB = new AcquisitionSourceTypeEntity($"REL_SQL_B_{suffix}", 17);
        var addressA = new AddressTypeEntity($"REL_SQL_A_{suffix}", 17);
        var addressB = new AddressTypeEntity($"REL_SQL_B_{suffix}", 17);
        db.AddRange(sourceA, sourceB, addressA, addressB);
        await db.SaveChangesAsync();
        // Clients has a domain constraint requiring the canonical PartyType IDs (1/2).
        // Existing catalog rows are referenced but never mutated by this fixture.
        var partyIds = new byte[] { 1, 2 };
        var sourceIds = new[] { sourceA.Id, sourceB.Id };
        var addressIds = new[] { addressA.Id, addressB.Id };

        var domainA = new StatusDomainEntity($"REL_SQL_A_{suffix}", 17);
        var domainB = new StatusDomainEntity($"REL_SQL_B_{suffix}", 17);
        db.StatusDomains.AddRange(domainA, domainB);
        await db.SaveChangesAsync();
        var statusA = new StatusDefinitionEntity(tenantId, domainA.Id, $"REL_SQL_A_{suffix}", 1, false, 17);
        var statusB = new StatusDefinitionEntity(tenantId, domainB.Id, $"REL_SQL_B_{suffix}", 2, false, 17);
        db.StatusDefinitions.AddRange(statusA, statusB);
        await db.SaveChangesAsync();

        var teamA = new TeamEntity(tenantId, $"REL SQL Team A {suffix}", "test", 17);
        var teamB = new TeamEntity(tenantId, $"REL SQL Team B {suffix}", "test", 17);
        var employeeA = new EmployeeEntity(tenantId, statusA.Id, domainA.Id, $"REL SQL Employee A {suffix}", null, null, false, null, null, 17);
        var employeeB = new EmployeeEntity(tenantId, statusA.Id, domainA.Id, $"REL SQL Employee B {suffix}", null, null, false, null, null, 17);
        var vehicleA = new VehicleEntity(tenantId, statusA.Id, domainA.Id, $"A{suffix[..10]}", "Brand A", "Model A", 2025, null, null, 17);
        var vehicleB = new VehicleEntity(tenantId, statusA.Id, domainA.Id, $"B{suffix[..10]}", "Brand B", "Model B", 2025, null, null, 17);
        var equipmentTypeA = new EquipmentTypeEntity(tenantId, $"REL SQL Type A {suffix}", "test", 17);
        var equipmentTypeB = new EquipmentTypeEntity(tenantId, $"REL SQL Type B {suffix}", "test", 17);
        db.AddRange(teamA, teamB, employeeA, employeeB, vehicleA, vehicleB, equipmentTypeA, equipmentTypeB);
        await db.SaveChangesAsync();

        var clientA = new ClientEntity(tenantId, partyIds[0], sourceIds[0], null, null, $"REL SQL Client A {suffix}", null, null, false, null, null, null, null, null, null, null, null, statusA.Id, domainA.Id, 17);
        var clientB = new ClientEntity(tenantId, partyIds[0], sourceIds[0], null, null, $"REL SQL Client B {suffix}", null, null, false, null, null, null, null, null, null, null, null, statusA.Id, domainA.Id, 17);
        db.Clients.AddRange(clientA, clientB);
        await db.SaveChangesAsync();
        var visitA = new VisitEntity(tenantId, clientA.Id, statusA.Id, domainA.Id, "EUR", $"REL SQL Visit A {suffix}", "test", DateTime.UtcNow, 10m, 17);
        var visitB = new VisitEntity(tenantId, clientB.Id, statusA.Id, domainA.Id, "EUR", $"REL SQL Visit B {suffix}", "test", DateTime.UtcNow, 10m, 17);
        db.Visits.AddRange(visitA, visitB);
        await db.SaveChangesAsync();
        var visitTeamA = new VisitTeamEntity(tenantId, visitA.Id, teamA.Id, DateTime.UtcNow, 17);
        var visitTeamB = new VisitTeamEntity(tenantId, visitB.Id, teamB.Id, DateTime.UtcNow, 17);
        db.AddRange(visitTeamA, visitTeamB);
        await db.SaveChangesAsync();
        var functionA = new VisitTeamFunctionsEntity(tenantId, $"REL SQL Function A {suffix}", "test", 17);
        var functionB = new VisitTeamFunctionsEntity(tenantId, $"REL SQL Function B {suffix}", "test", 17);
        var equipmentA = new EquipmentEntity(tenantId, equipmentTypeA.Id, statusA.Id, domainA.Id, $"REL SQL Equipment A {suffix}", null, null, 17);
        var equipmentB = new EquipmentEntity(tenantId, equipmentTypeB.Id, statusA.Id, domainA.Id, $"REL SQL Equipment B {suffix}", null, null, 17);
        var planA = new SubscriptionPlanEntity($"REL_SQL_A_{suffix}", null, null, 10, null, "EUR", 5, 5, 17);
        var planB = new SubscriptionPlanEntity($"REL_SQL_B_{suffix}", null, null, 20, null, "EUR", 5, 5, 17);
        db.AddRange(functionA, functionB, equipmentA, equipmentB, planA, planB);
        await db.SaveChangesAsync();

        var visitAddress = new VisitAddressesEntity(tenantId, visitA.Id, addressIds[0], "PT", "Street", null, null, null, "Lisboa", null, "1000-001", null, null, null, false, 17);
        var clientAddress = new ClientAddressesEntity(tenantId, clientA.Id, addressIds[0], "PT", "Street", null, null, null, "Lisboa", null, "1000-001", null, null, null, false, 17);
        var employeeAddress = new EmployeeAddressesEntity(tenantId, employeeA.Id, addressIds[0], "PT", "Street", null, null, null, "Lisboa", null, "1000-001", null, null, null, false, 17);
        var tenantAddress = new TenantAddressesEntity(tenantId, addressIds[0], "PT", "Street", null, "Lisboa", null, "1000-001", null, null, null, null, null, false, 17);
        var employeeTeam = new EmployeeTeamEntity(tenantId, teamA.Id, employeeA.Id, false, DateTime.UtcNow, 17);
        var visitTeamEmployee = new VisitTeamEmployeeEntity(tenantId, visitTeamA.Id, employeeA.Id, functionA.Id, false, DateTime.UtcNow, 17);
        var visitTeamEquipment = new VisitTeamEquipmentEntity(tenantId, visitTeamA.Id, equipmentA.Id, 17);
        var visitTeamVehicle = new VisitTeamVehicleEntity(tenantId, visitTeamA.Id, vehicleA.Id, 17);
        var subscription = new SubscriptionEntity(tenantId, planA.Id, statusA.Id, domainA.Id, 10m, "month", "EUR", DateTime.UtcNow, DateTime.UtcNow.AddMonths(1), null, null, null, 17);
        db.AddRange(visitAddress, clientAddress, employeeAddress, tenantAddress, employeeTeam, visitTeamEmployee, visitTeamEquipment, visitTeamVehicle, subscription);
        await db.SaveChangesAsync();

        var clientContact = new ClientContactPersonsEntity(tenantId, clientA.Id, "Graph risk client contact", null, null, false, $"client-{suffix}@example.invalid", false, 17);
        var clientFiscal = new ClientFiscalDataEntity(tenantId, clientA.Id, $"PT{suffix[..8]}", null, "PT", false, null, null, 17);
        var employeeContact = new EmployeeContactPersonsEntity(tenantId, employeeA.Id, "Graph risk employee contact", $"employee-{suffix}@example.invalid", null, null, null, null, false, false, 17);
        var employeeFiscal = new EmployeeFiscalDataEntity(tenantId, employeeA.Id, $"EMP{suffix[..8]}", null, "PT", false, null, null, 17);
        var tenantContact = new TenantContactPersonsEntity(tenantId, "Graph risk tenant contact", $"tenant-{suffix}@example.invalid", null, null, null, null, false, false, 17);
        var tenantFiscal = new TenantFiscalDataEntity(tenantId, $"TEN{suffix[..8]}", null, null, null, "PT", false, 17);
        var visitContact = new VisitContactPersonsEntity(tenantId, visitA.Id, "Graph risk visit contact", $"visit-{suffix}@example.invalid", null, null, null, null, false, false, 17);
        var fileType = new FileTypeEntity($"application/x-graph-risk-{suffix}", $".grisk{suffix[..8]}", $"REL_SQL_FILE_{suffix}", 17);
        var fileTypeB = new FileTypeEntity($"application/x-graph-risk-alt-{suffix}", $".griskalt{suffix[..8]}", $"REL_SQL_FILE_B_{suffix}", 17);
        db.AddRange(fileType, fileTypeB, clientContact, clientFiscal, employeeContact, employeeFiscal, tenantContact, tenantFiscal, visitContact);
        await db.SaveChangesAsync();
        var visitAttachment = new VisitAttachmentsEntity(tenantId, fileType.Id, visitA.Id, $"graph-risk/{suffix}", "fixture.bin", 1, 0, false, 17);
        var testUser = new UserEntity(tenantId, $"Graph Risk User {suffix}", $"user-{suffix}@example.invalid", "test-hash", null, 17);
        db.Users.Add(testUser);
        await db.SaveChangesAsync();
        var userPreferences = new UserPreferencesEntity(tenantId, testUser.Id, "light", "EUR", "en-US", "UTC", "yyyy-MM-dd", "24h", TimeSpan.FromHours(9), TimeSpan.FromHours(17), 17);
        var planFileRule = new SubscriptionPlanFileRulesEntity(planA.Id, fileType.Id, 1, 17);
        db.AddRange(visitAttachment, userPreferences, planFileRule);
        await db.SaveChangesAsync();
        db.Add(new StatusDomainTranslationsEntity(domainA.Id, "en-US", $"Graph risk status domain {suffix}", "fixture"));
        db.Add(new StatusDefinitionTranslationsEntity(tenantId, domainA.Id, statusA.Id, "en-US", $"Graph risk status {suffix}", "fixture"));
        db.Add(new SubscriptionPlanTranslationsEntity(planA.Id, "en-US", $"Graph risk plan {suffix}", "fixture"));
        await db.SaveChangesAsync();

        return new SeededData(partyIds[0], partyIds[1], sourceIds[0], sourceIds[1], addressIds[0], addressIds[1], domainA, domainB, statusA, statusB, teamB, employeeA, employeeB,
            vehicleA, vehicleB, clientA, clientB, visitA, visitB, visitTeamA, visitTeamB, functionB, equipmentB, planB,
            visitAddress, clientAddress, employeeAddress, tenantAddress, employeeTeam, visitTeamEmployee, visitTeamEquipment, visitTeamVehicle, subscription,
            clientContact, clientFiscal, employeeContact, employeeFiscal, tenantContact, tenantFiscal, visitContact, visitAttachment, fileType, fileTypeB,
            testUser, userPreferences, planFileRule);
    }

    private static GeritDbContext CreateContext(SqlConnection connection, SqlTransaction transaction, params IInterceptor[] interceptors)
    {
        var builder = new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(connection);
        if (interceptors.Length > 0) builder.AddInterceptors(interceptors);
        var options = builder.Options;
        var context = new GeritDbContext(options);
        context.Database.UseTransaction(transaction);
        return context;
    }

    private sealed class GraphUpdateSqlCapture : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Commands.Add(command.CommandText); return base.ReaderExecutingAsync(command, eventData, result, cancellationToken); }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { Commands.Add(command.CommandText); return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken); }
    }

    private static async Task AssertTestDatabaseAsync(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var isolatedInstance = Environment.GetEnvironmentVariable("GERIT_SQL_ISOLATED_INSTANCE");
        var localDb = !string.IsNullOrWhiteSpace(isolatedInstance) &&
            string.Equals(builder.DataSource, isolatedInstance, StringComparison.OrdinalIgnoreCase) &&
            System.Text.RegularExpressions.Regex.IsMatch(builder.DataSource,
                @"^\(localdb\)\\GeritAuth[0-9]+_[0-9]{8}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        Assert.True(localDb || builder.DataSource.Contains("82.29.172.68", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("tgerit", builder.InitialCatalog);
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT DB_NAME(), CONVERT(int, SERVERPROPERTY('IsLocalDB'))";
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal("tgerit", reader.GetString(0));
        if (localDb) Assert.Equal(1, reader.GetInt32(1));
    }

    private static async Task AssertNextEquipmentIdentitiesAreNotFourAsync(SqlConnection connection, SqlTransaction transaction)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT CONVERT(bigint, IDENT_CURRENT(N'dbo.Equipments')) + CONVERT(bigint, IDENT_INCR(N'dbo.Equipments'))";
        var nextIdentity = Convert.ToInt64(await command.ExecuteScalarAsync());
        Assert.DoesNotContain(4L, new[] { nextIdentity, nextIdentity + 1 });
    }

    private static async Task SetTenantContextAsync(SqlConnection connection, int tenantId, SqlTransaction? transaction)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "EXEC sys.sp_set_session_context @key=N'TenantId', @value=@tenant; EXEC sys.sp_set_session_context @key=N'IsSuperAdmin', @value=0;";
        command.Parameters.AddWithValue("@tenant", tenantId);
        await command.ExecuteNonQueryAsync();
    }

    private sealed record SeededData(byte PartyAId, byte PartyBId, int SourceAId, int SourceBId, int AddressTypeAId, int AddressTypeBId,
        StatusDomainEntity DomainA, StatusDomainEntity DomainB, StatusDefinitionEntity StatusA, StatusDefinitionEntity StatusB,
        TeamEntity TeamB, EmployeeEntity EmployeeA, EmployeeEntity EmployeeB, VehicleEntity VehicleA, VehicleEntity VehicleB,
        ClientEntity ClientA, ClientEntity ClientB, VisitEntity VisitA, VisitEntity VisitB, VisitTeamEntity VisitTeamA,
        VisitTeamEntity VisitTeamB, VisitTeamFunctionsEntity FunctionB, EquipmentEntity EquipmentB, SubscriptionPlanEntity PlanB,
        VisitAddressesEntity VisitAddress, ClientAddressesEntity ClientAddress, EmployeeAddressesEntity EmployeeAddress,
        TenantAddressesEntity TenantAddress, EmployeeTeamEntity EmployeeTeam, VisitTeamEmployeeEntity VisitTeamEmployee,
        VisitTeamEquipmentEntity VisitTeamEquipment, VisitTeamVehicleEntity VisitTeamVehicle, SubscriptionEntity Subscription,
        ClientContactPersonsEntity ClientContact, ClientFiscalDataEntity ClientFiscal, EmployeeContactPersonsEntity EmployeeContact,
        EmployeeFiscalDataEntity EmployeeFiscal, TenantContactPersonsEntity TenantContact, TenantFiscalDataEntity TenantFiscal,
        VisitContactPersonsEntity VisitContact, VisitAttachmentsEntity VisitAttachment, FileTypeEntity FileType, FileTypeEntity FileTypeB, UserEntity User,
        UserPreferencesEntity UserPreferences, SubscriptionPlanFileRulesEntity SubscriptionPlanFileRule);
}
