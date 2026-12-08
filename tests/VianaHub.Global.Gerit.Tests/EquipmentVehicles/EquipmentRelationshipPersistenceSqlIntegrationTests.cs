using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using VianaHub.Global.Gerit.Domain.Entities.Billing;
using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Infra.Data.Context;
using VianaHub.Global.Gerit.Infra.Data.Repository.Business;
using VianaHub.Global.Gerit.Infra.Data.Security;
using VianaHub.Global.Gerit.Tests.Infrastructure;

namespace VianaHub.Global.Gerit.Tests.EquipmentVehicles;

public sealed class EquipmentRelationshipPersistenceSqlIntegrationTests
{
    [SqlServerIntegrationFact]
    public async Task EQ_SQL_01_RelationshipUpdatesPersistWithoutWritingCatalogsAndRespectTenantRls()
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
                await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
                var transactionRolledBack = false;
                try
                {
                    await AssertNextEquipmentIdentityIsNotFourAsync(connection, transaction);
                    var seeded = await SeedAsync(connection, transaction, tenantId);
                    var repository = new EquipmentDataRepository(
                        CreateContext(connection, transaction));
                    int redEquipmentId;

                    await using (var readContext = CreateContext(connection, transaction))
                    {
                        var detached = await new EquipmentDataRepository(readContext)
                            .GetByIdAsync(seeded.RedEquipmentId, CancellationToken.None);
                        Assert.NotNull(detached);
                        detached.Update(
                            seeded.AlternativeEquipmentTypeId,
                            seeded.AlternativeStatusDefinitionId,
                            seeded.StatusDomainId,
                            "RED updated",
                            "RED-SERIAL",
                            null,
                            modifiedBy: 29);

                        redEquipmentId = detached.Id;
                        await using var redWriteContext = CreateContext(connection, transaction);
                        redWriteContext.Set<EquipmentEntity>().Update(detached);
                        Assert.Contains(
                            redWriteContext.ChangeTracker.Entries<EquipmentTypeEntity>(),
                            entry => entry.State == EntityState.Modified);
                        Assert.Contains(
                            redWriteContext.ChangeTracker.Entries<StatusDefinitionEntity>(),
                            entry => entry.State == EntityState.Modified);
                        await redWriteContext.SaveChangesAsync();
                    }

                    await using (var redVerificationContext = CreateContext(connection, transaction))
                    {
                        var persisted = await new EquipmentDataRepository(redVerificationContext)
                            .GetByIdAsync(redEquipmentId, CancellationToken.None);
                        Assert.NotNull(persisted);
                        Assert.Equal(seeded.OriginalEquipmentTypeId, persisted.EquipmentTypeId);
                        Assert.Equal(seeded.OriginalStatusDefinitionId, persisted.StatusDefinitionId);
                    }

                    var greenEquipmentId = await SeedEquipmentAsync(
                        connection,
                        transaction,
                        tenantId,
                        seeded.OriginalEquipmentTypeId,
                        seeded.OriginalStatusDefinitionId,
                        seeded.StatusDomainId,
                        "GREEN original");

                    string equipmentTypeNameBefore;
                    string statusDefinitionCodeBefore;
                    await using (var catalogReadContext = CreateContext(connection, transaction))
                    {
                        equipmentTypeNameBefore = await catalogReadContext.EquipmentTypes
                            .Where(x => x.Id == seeded.AlternativeEquipmentTypeId)
                            .Select(x => x.Name!)
                            .SingleAsync();
                        statusDefinitionCodeBefore = await catalogReadContext.StatusDefinitions
                            .Where(x => x.Id == seeded.AlternativeStatusDefinitionId)
                            .Select(x => x.Code!)
                            .SingleAsync();
                    }

                    await using (var greenWriteContext = CreateContext(connection, transaction))
                    {
                        var greenRepository = new EquipmentDataRepository(greenWriteContext);
                        var tracked = await greenRepository.GetByIdForUpdateAsync(
                            greenEquipmentId,
                            CancellationToken.None);
                        Assert.NotNull(tracked);
                        tracked.Update(
                            seeded.AlternativeEquipmentTypeId,
                            seeded.AlternativeStatusDefinitionId,
                            seeded.StatusDomainId,
                            "GREEN updated",
                            "GREEN-SERIAL",
                            "https://example.test/green.png",
                            modifiedBy: 71);

                        var changedEntries = greenWriteContext.ChangeTracker.Entries()
                            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                            .Select(entry => entry.Entity.GetType().Name)
                            .ToArray();
                        Assert.Equal(new[] { nameof(EquipmentEntity) }, changedEntries);
                        Assert.True(await greenRepository.UpdateAsync(tracked, CancellationToken.None));
                    }

                    await using (var greenReadContext = CreateContext(connection, transaction))
                    {
                        var persisted = await new EquipmentDataRepository(greenReadContext)
                            .GetByIdAsync(greenEquipmentId, CancellationToken.None);
                        Assert.NotNull(persisted);
                        Assert.Equal(seeded.AlternativeEquipmentTypeId, persisted.EquipmentTypeId);
                        Assert.Equal(seeded.AlternativeStatusDefinitionId, persisted.StatusDefinitionId);
                        Assert.Equal(seeded.StatusDomainId, persisted.StatusDomainId);
                        Assert.Equal("GREEN updated", persisted.Name);
                        Assert.Equal("GREEN-SERIAL", persisted.SerialNumber);
                        Assert.Equal("https://example.test/green.png", persisted.UrlImage);
                        Assert.True(persisted.IsActive);
                        Assert.Equal(17, persisted.CreatedBy);
                        Assert.Equal(71, persisted.ModifiedBy);
                        Assert.NotNull(persisted.ModifiedAt);
                        Assert.Equal(equipmentTypeNameBefore, await greenReadContext.EquipmentTypes
                            .Where(x => x.Id == seeded.AlternativeEquipmentTypeId)
                            .Select(x => x.Name!)
                            .SingleAsync());
                        Assert.Equal(statusDefinitionCodeBefore, await greenReadContext.StatusDefinitions
                            .Where(x => x.Id == seeded.AlternativeStatusDefinitionId)
                            .Select(x => x.Code!)
                            .SingleAsync());
                    }

                    await SetTenantContextAsync(connection, otherTenantId.Value, transaction);
                    await using (var otherTenantContext = CreateContext(connection, transaction))
                    {
                        Assert.Null(await new EquipmentDataRepository(otherTenantContext)
                            .GetByIdAsync(greenEquipmentId, CancellationToken.None));
                    }

                    await SetTenantContextAsync(connection, tenantId, transaction);
                    await AssertCompositeEquipmentForeignKeysAsync(connection, transaction);
                    await AssertInvalidRelationshipDoesNotPersistAsync(
                        connection,
                        transaction,
                        greenEquipmentId,
                        seeded);
                    await AssertLifecyclePersistenceAsync(
                        connection,
                        transaction,
                        greenEquipmentId,
                        seeded);

                    await transaction.RollbackAsync();
                    transactionRolledBack = true;
                }
                finally
                {
                    if (!transactionRolledBack)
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

    private static async Task AssertTestDatabaseAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT DB_NAME()";
        var databaseName = (string?)await command.ExecuteScalarAsync();
        Assert.Equal("tgerit", databaseName);
    }

    private static async Task AssertNextEquipmentIdentityIsNotFourAsync(
        SqlConnection connection,
        SqlTransaction transaction)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT CONVERT(bigint, IDENT_CURRENT(N'dbo.Equipments')) + CONVERT(bigint, IDENT_INCR(N'dbo.Equipments'))";
        var nextIdentity = await command.ExecuteScalarAsync();
        Assert.NotNull(nextIdentity);
        Assert.NotEqual(4L, Convert.ToInt64(nextIdentity));
    }

    private static GeritDbContext CreateContext(SqlConnection connection, SqlTransaction transaction)
    {
        var options = new DbContextOptionsBuilder<GeritDbContext>()
            .UseSqlServer(connection)
            .Options;
        var context = new GeritDbContext(options);
        context.Database.UseTransaction(transaction);
        return context;
    }

    private static async Task<SeededEquipment> SeedAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int tenantId)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var statusDomain = new StatusDomainEntity($"EQ_SQL_{suffix}", createdBy: 17);
        await using var context = CreateContext(connection, transaction);
        context.StatusDomains.Add(statusDomain);
        await context.SaveChangesAsync();

        var originalType = new EquipmentTypeEntity(tenantId, $"EQ SQL A {suffix}", "test-only", 17);
        var alternativeType = new EquipmentTypeEntity(tenantId, $"EQ SQL B {suffix}", "test-only", 17);
        context.EquipmentTypes.AddRange(originalType, alternativeType);
        await context.SaveChangesAsync();

        var originalStatus = new StatusDefinitionEntity(
            tenantId,
            statusDomain.Id,
            $"EQ_SQL_A_{suffix}",
            1,
            isSystem: false,
            createdBy: 17);
        var alternativeStatus = new StatusDefinitionEntity(
            tenantId,
            statusDomain.Id,
            $"EQ_SQL_B_{suffix}",
            2,
            isSystem: false,
            createdBy: 17);
        context.StatusDefinitions.AddRange(originalStatus, alternativeStatus);
        await context.SaveChangesAsync();

        var redEquipmentId = await SeedEquipmentAsync(
            connection,
            transaction,
            tenantId,
            originalType.Id,
            originalStatus.Id,
            statusDomain.Id,
            "RED original");

        return new SeededEquipment(
            statusDomain.Id,
            originalType.Id,
            alternativeType.Id,
            originalStatus.Id,
            alternativeStatus.Id,
            redEquipmentId,
            tenantId);
    }

    private static async Task<int> SeedEquipmentAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int tenantId,
        int equipmentTypeId,
        int statusDefinitionId,
        int statusDomainId,
        string name)
    {
        await using var context = CreateContext(connection, transaction);
        var equipment = new EquipmentEntity(
            tenantId,
            equipmentTypeId,
            statusDefinitionId,
            statusDomainId,
            name,
            null,
            null,
            createdBy: 17);
        context.Equipments.Add(equipment);
        await context.SaveChangesAsync();
        return equipment.Id;
    }

    private static async Task AssertCompositeEquipmentForeignKeysAsync(
        SqlConnection connection,
        SqlTransaction transaction)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT COUNT(*)
            FROM (
                SELECT f.name, COUNT(*) AS ColumnCount, COUNT(DISTINCT c.name) AS DistinctColumnCount
                FROM sys.foreign_keys f
                JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id=f.object_id
                JOIN sys.columns c ON c.object_id=f.parent_object_id AND c.column_id=fkc.parent_column_id
                WHERE f.parent_object_id=OBJECT_ID(N'dbo.Equipments')
                  AND f.is_disabled=0 AND f.is_not_trusted=0
                  AND f.name IN (N'FK_Equipments_EquipmentType',N'FK_Equipments_StatusDefinition',N'FK_Equipments_StatusDefinitions')
                GROUP BY f.name
            ) relationships
            WHERE (name=N'FK_Equipments_EquipmentType' AND ColumnCount=2 AND DistinctColumnCount=2)
               OR (name IN (N'FK_Equipments_StatusDefinition',N'FK_Equipments_StatusDefinitions')
                   AND ColumnCount=3 AND DistinctColumnCount=3)
            """;
        Assert.Equal(2, Assert.IsType<int>(await command.ExecuteScalarAsync()));
    }

    private static async Task AssertInvalidRelationshipDoesNotPersistAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int equipmentId,
        SeededEquipment seeded)
    {
        await using (var context = CreateContext(connection, transaction))
        {
            var repository = new EquipmentDataRepository(context);
            var tracked = await repository.GetByIdForUpdateAsync(equipmentId, CancellationToken.None);
            Assert.NotNull(tracked);
            tracked.Update(
                int.MaxValue,
                seeded.OriginalStatusDefinitionId,
                seeded.StatusDomainId,
                "Invalid relationship must rollback",
                "INVALID-RELATIONSHIP",
                null,
                modifiedBy: 81);
            await Assert.ThrowsAsync<DbUpdateException>(() => repository.UpdateAsync(tracked, CancellationToken.None));
        }

        await using var verifyContext = CreateContext(connection, transaction);
        var persisted = await new EquipmentDataRepository(verifyContext)
            .GetByIdAsync(equipmentId, CancellationToken.None);
        Assert.NotNull(persisted);
        Assert.Equal(seeded.AlternativeEquipmentTypeId, persisted.EquipmentTypeId);
        Assert.Equal(seeded.AlternativeStatusDefinitionId, persisted.StatusDefinitionId);
        Assert.Equal("GREEN updated", persisted.Name);
        Assert.Equal("GREEN-SERIAL", persisted.SerialNumber);
        Assert.Equal(71, persisted.ModifiedBy);
    }

    private static async Task AssertLifecyclePersistenceAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        int equipmentId,
        SeededEquipment seeded)
    {
        await using (var context = CreateContext(connection, transaction))
        {
            var repository = new EquipmentDataRepository(context);
            var equipment = await repository.GetByIdForUpdateAsync(equipmentId, CancellationToken.None);
            Assert.NotNull(equipment);
            equipment.Activate(modifiedBy: 91);
            Assert.True(await repository.UpdateAsync(equipment, CancellationToken.None));
        }

        await using (var context = CreateContext(connection, transaction))
        {
            var repository = new EquipmentDataRepository(context);
            var equipment = await repository.GetByIdForUpdateAsync(equipmentId, CancellationToken.None);
            Assert.NotNull(equipment);
            Assert.True(equipment.IsActive);
            equipment.Deactivate(modifiedBy: 92);
            Assert.True(await repository.UpdateAsync(equipment, CancellationToken.None));
        }

        await using (var context = CreateContext(connection, transaction))
        {
            var repository = new EquipmentDataRepository(context);
            var equipment = await repository.GetByIdForUpdateAsync(equipmentId, CancellationToken.None);
            Assert.NotNull(equipment);
            Assert.False(equipment.IsActive);
            equipment.Delete(modifiedBy: 93);
            Assert.True(await repository.UpdateAsync(equipment, CancellationToken.None));
        }

        await using var verifyContext = CreateContext(connection, transaction);
        Assert.Null(await new EquipmentDataRepository(verifyContext)
            .GetByIdForUpdateAsync(equipmentId, CancellationToken.None));
        var deleted = await verifyContext.Equipments
            .IgnoreQueryFilters()
            .SingleAsync(x => x.Id == equipmentId && x.TenantId == seeded.TenantId);
        Assert.True(deleted.IsDeleted);
        Assert.False(deleted.IsActive);
        Assert.Equal(93, deleted.ModifiedBy);
    }

    private static async Task SetTenantContextAsync(
        SqlConnection connection,
        int tenantId,
        SqlTransaction? transaction)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            EXEC sys.sp_set_session_context @key=N'TenantId', @value=@tenant;
            EXEC sys.sp_set_session_context @key=N'IsSuperAdmin', @value=0;
            """;
        command.Parameters.AddWithValue("@tenant", tenantId);
        await command.ExecuteNonQueryAsync();
    }

    private sealed record SeededEquipment(
        int StatusDomainId,
        int OriginalEquipmentTypeId,
        int AlternativeEquipmentTypeId,
        int OriginalStatusDefinitionId,
        int AlternativeStatusDefinitionId,
        int RedEquipmentId,
        int TenantId);
}
