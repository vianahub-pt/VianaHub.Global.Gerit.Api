using Microsoft.Data.SqlClient;

namespace VianaHub.Global.Gerit.Tests.UserRoles;

internal sealed record UserRoleSqlTestAuthorization(int ActorUserId, IReadOnlyDictionary<string, int> RoleIds)
{
    public static async Task<UserRoleSqlTestAuthorization> SeedAdminAsync(SqlConnection connection, int tenantId)
    {
        await using var command = connection.CreateCommand();
        command.Parameters.AddWithValue("@tenant", tenantId);
        command.Parameters.AddWithValue("@email", $"user-role-admin-{Guid.NewGuid():N}@example.invalid");
        command.CommandText = """
            EXEC sys.sp_set_session_context @key=N'TenantId', @value=@tenant;
            INSERT dbo.Users (TenantId, Name, Email, NormalizedEmail, PasswordHash, CreatedBy)
            OUTPUT INSERTED.Id VALUES (@tenant, N'TEST_USER_ROLE_ADMIN', @email, UPPER(@email), N'fixture-only', 1);
            """;
        var actorId = Assert.IsType<int>(await command.ExecuteScalarAsync());

        var roleIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var roleName in new[] { "Admin", "BackOffice", "Manager", "Operator" })
        {
            command.Parameters.AddWithValue("@roleName", roleName);
            command.CommandText = "INSERT dbo.Roles (TenantId, Name, Description, CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant,@roleName,N'Test role',1)";
            roleIds.Add(roleName, Assert.IsType<int>(await command.ExecuteScalarAsync()));
            command.Parameters.RemoveAt("@roleName");
        }

        command.Parameters.AddWithValue("@actor", actorId);
        command.Parameters.AddWithValue("@adminRole", roleIds["Admin"]);
        command.CommandText = "INSERT dbo.UserRoles (TenantId,UserId,RoleId) VALUES (@tenant,@actor,@adminRole)";
        await command.ExecuteNonQueryAsync();

        command.CommandText = """
            INSERT dbo.RolePermissions (TenantId, RoleId, ResourceId, ActionId)
            SELECT @tenant, @adminRole, resource.Id, action.Id
            FROM (SELECT TOP (1) Id FROM dbo.Resources WHERE Name=N'UserRoles' AND IsActive=1 AND IsDeleted=0 ORDER BY Id) resource
            CROSS JOIN (SELECT Id FROM dbo.Actions WHERE Name IN (N'Create',N'Update',N'Delete',N'BulkUpload') AND IsActive=1 AND IsDeleted=0) action;
            """;
        var insertedPermissions = await command.ExecuteNonQueryAsync();
        if (insertedPermissions != 4)
            throw new InvalidOperationException("The disposable SQL fixture must contain the UserRoles resource and four active actions.");

        return new(actorId, roleIds);
    }
}
