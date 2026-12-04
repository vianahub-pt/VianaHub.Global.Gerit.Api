using Microsoft.Data.SqlClient;
using VianaHub.Global.Gerit.Tests.Infrastructure;

namespace VianaHub.Global.Gerit.Tests.UserRoles;

public sealed class UserRoleSqlIntegrationTests
{
    [SqlServerIntegrationFact]
    public async Task SchemaEnforcesNaturalKeyCompositeParentsAndRls()
    {
        await using var connection = new SqlConnection(
            Environment.GetEnvironmentVariable("GERIT_RLS_TEST_CONNECTIONSTRING"));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            DECLARE @id int = OBJECT_ID(N'dbo.UserRoles');
            SELECT
              (SELECT COUNT(*) FROM sys.columns WHERE object_id=@id AND system_type_id=TYPE_ID(N'int') AND is_nullable=0),
              (SELECT COUNT(*) FROM sys.columns WHERE object_id=@id AND name=N'Id' AND is_identity=1),
              (SELECT COUNT(*) FROM sys.key_constraints WHERE parent_object_id=@id AND name=N'PK_UserRoles'),
              (SELECT COUNT(*) FROM sys.key_constraints WHERE parent_object_id=@id AND name=N'UQ_UserRoles'),
              (SELECT COUNT(*) FROM sys.key_constraints k JOIN sys.index_columns i ON i.object_id=k.parent_object_id AND i.index_id=k.unique_index_id
                WHERE k.parent_object_id=@id AND k.name=N'UQ_UserRoles'),
              (SELECT COUNT(*) FROM sys.key_constraints k JOIN sys.index_columns i ON i.object_id=k.parent_object_id AND i.index_id=k.unique_index_id
                JOIN sys.columns c ON c.object_id=i.object_id AND c.column_id=i.column_id
                WHERE k.parent_object_id=@id AND k.name=N'UQ_UserRoles' AND c.name IN (N'TenantId',N'UserId')),
              (SELECT COUNT(*) FROM sys.foreign_key_columns c JOIN sys.foreign_keys f ON f.object_id=c.constraint_object_id
                WHERE f.parent_object_id=@id AND f.name IN (N'FK_UserRoles_User',N'FK_UserRoles_Role',N'FK_UserRoles_Tenant')
                  AND f.is_disabled=0 AND f.is_not_trusted=0 AND f.delete_referential_action=0),
              (SELECT COUNT(*) FROM sys.security_predicates s JOIN sys.security_policies p ON p.object_id=s.object_id
                WHERE s.target_object_id=@id AND p.is_enabled=1
                  AND s.predicate_definition LIKE N'%fn_TenantAccessPredicate%TenantId%');
            """;
        await using var result = await command.ExecuteReaderAsync();
        Assert.True(await result.ReadAsync());
        Assert.Equal(new[] { 4, 1, 1, 1, 2, 2, 5, 4 }, Enumerable.Range(0, 8).Select(result.GetInt32));
    }

    [SqlServerIntegrationFact]
    public async Task UniqueConstraintRejectsSecondRoleForSameTenantUser()
    {
        var tenants = new SqlTestTenantFixture();
        var (tenantId, _) = await tenants.CreateAsync();
        try
        {
            await using var connection = new SqlConnection(Environment.GetEnvironmentVariable("GERIT_RLS_TEST_CONNECTIONSTRING"));
            await connection.OpenAsync();
            await using var context = connection.CreateCommand();
            context.Parameters.AddWithValue("@tenant", tenantId);
            context.Parameters.AddWithValue("@email", $"single-role-{Guid.NewGuid():N}@example.invalid");
            context.CommandText = "EXEC sys.sp_set_session_context @key=N'TenantId', @value=@tenant; INSERT dbo.Users (TenantId, Name, Email, NormalizedEmail, PasswordHash, CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant, N'TEST_SINGLE_ROLE', @email, UPPER(@email), N'fixture-only', 1)";
            var userId = Assert.IsType<int>(await context.ExecuteScalarAsync());
            context.CommandText = "INSERT dbo.Roles (TenantId, Name, Description, CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant, N'TEST_SINGLE_ROLE_A', N'Test only', 1)";
            var firstRole = Assert.IsType<int>(await context.ExecuteScalarAsync());
            context.CommandText = "INSERT dbo.Roles (TenantId, Name, Description, CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant, N'TEST_SINGLE_ROLE_B', N'Test only', 1)";
            var secondRole = Assert.IsType<int>(await context.ExecuteScalarAsync());
            context.Parameters.AddWithValue("@user", userId);
            context.Parameters.AddWithValue("@role", firstRole);
            context.CommandText = "INSERT dbo.UserRoles (TenantId, UserId, RoleId) VALUES (@tenant, @user, @role)";
            Assert.Equal(1, await context.ExecuteNonQueryAsync());
            context.Parameters["@role"].Value = secondRole;
            var conflict = await Assert.ThrowsAsync<SqlException>(() => context.ExecuteNonQueryAsync());
            Assert.Equal(2627, conflict.Number);
            Assert.Contains("UQ_UserRoles", conflict.Message, StringComparison.Ordinal);
            context.Parameters["@role"].Value = firstRole;
            context.CommandText = "SELECT COUNT(*) FROM dbo.UserRoles WHERE TenantId=@tenant AND UserId=@user";
            Assert.Equal(1, Assert.IsType<int>(await context.ExecuteScalarAsync()));
        }
        finally
        {
            await tenants.DeleteAsync(tenantId);
        }
    }
}
