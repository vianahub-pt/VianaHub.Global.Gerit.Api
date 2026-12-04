using System.Net;
using System.Net.Http.Json;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using VianaHub.Global.Gerit.Application.Dtos.Response.Identity.UserRole;
using VianaHub.Global.Gerit.Domain.Entities.Identity;
using VianaHub.Global.Gerit.Domain.Exceptions;
using VianaHub.Global.Gerit.Infra.Data.Context;
using VianaHub.Global.Gerit.Infra.Data.Repository.Identity;
using VianaHub.Global.Gerit.Tests.Infrastructure;

namespace VianaHub.Global.Gerit.Tests.UserRoles;

[Collection("Roles SQL HTTP")]
public sealed class UserRoleHttpIntegrationTests
{
    [SqlServerIntegrationFact]
    public async Task AssociationLifecycle_ReturnsCanonicalIdentifiersAndPhysicallyDeletes()
    {
        var tenants = new SqlTestTenantFixture();
        var (tenantId, _) = await tenants.CreateAsync();
        await using var db = new SqlConnection(Environment.GetEnvironmentVariable("GERIT_RLS_TEST_CONNECTIONSTRING"));
        try
        {
            await db.OpenAsync();
            var authorization = await UserRoleSqlTestAuthorization.SeedAdminAsync(db, tenantId);
            await using var command = db.CreateCommand();
            command.Parameters.AddWithValue("@tenant", tenantId);
            command.Parameters.AddWithValue("@email", $"user-role-{Guid.NewGuid():N}@example.invalid");
            command.CommandText = """
                EXEC sys.sp_set_session_context @key=N'TenantId', @value=@tenant;
                INSERT dbo.Users (TenantId, Name, Email, NormalizedEmail, PasswordHash, CreatedBy)
                OUTPUT INSERTED.Id VALUES (@tenant, N'TEST_USER_ROLE', @email, UPPER(@email), N'fixture-only', 1);
                """;
            var userId = Assert.IsType<int>(await command.ExecuteScalarAsync());
            var roleId = authorization.RoleIds["Operator"];
            var gate = new AssociationInsertGate(tenantId);
            using var factory = new GeritSqlWebApplicationFactory();
            using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                var original = services.Last(service => service.ServiceType == typeof(DbContextOptions<GeritDbContext>));
                services.AddScoped(provider =>
                {
                    var options = (DbContextOptions<GeritDbContext>)original.ImplementationFactory!(provider);
                    return new DbContextOptionsBuilder<GeritDbContext>(options).AddInterceptors(gate).Options;
                });
            }));
            using var client = app.CreateClient();
            client.DefaultRequestHeaders.Add("X-Test-Tenant", tenantId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            client.DefaultRequestHeaders.Add("X-Test-User", authorization.ActorUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            client.DefaultRequestHeaders.Add("X-Test-Role", "Admin");
            client.DefaultRequestHeaders.Add("X-Test-Permission-Resource", "UserRoles");
            client.DefaultRequestHeaders.Add("X-Test-Permissions", "Create,GetAll,GetBy,Update,Delete,BulkUpload");
            const string root = "/v1/user-roles";
            var path = $"{root}/users/{userId}/roles/{roleId}";
            using var missingUser = await client.PostAsJsonAsync(root + "/", new { userId = int.MaxValue, roleId });
            Assert.Equal(HttpStatusCode.NotFound, missingUser.StatusCode);
            using var missingRole = await client.PostAsJsonAsync(root + "/", new { userId, roleId = int.MaxValue });
            Assert.Equal(HttpStatusCode.NotFound, missingRole.StatusCode);
            var createRequest = new { userId, roleId, tenantId = int.MaxValue };
            var concurrentRoleId = authorization.RoleIds["Manager"];
            var results = await Task.WhenAll(
                client.PostAsJsonAsync(root + "/", createRequest),
                client.PostAsJsonAsync(root + "/", new { userId, roleId = concurrentRoleId }));
            using var first = results[0];
            using var second = results[1];
            Assert.Equal(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict },
                results.Select(result => result.StatusCode).Order());
            Assert.Equal(2, gate.Arrivals);
            Assert.Equal(1, gate.SqlConflicts);
            var create = results.Single(result => result.StatusCode == HttpStatusCode.Created);
            var conflict = results.Single(result => result.StatusCode == HttpStatusCode.Conflict);
            var conflictBody = await conflict.Content.ReadAsStringAsync();
            Assert.DoesNotContain("UQ_UserRoles", conflictBody, StringComparison.Ordinal);
            Assert.DoesNotContain("SqlException", conflictBody, StringComparison.Ordinal);
            var association = await create.Content.ReadFromJsonAsync<UserRoleResponse>();
            Assert.NotNull(association);
            Assert.True(association.Id > 0);
            Assert.Equal(userId, association.UserId);
            Assert.Contains(association.RoleId, new[] { roleId, concurrentRoleId });
            Assert.Equal("TEST_USER_ROLE", association.UserName);
            Assert.Contains(association.RoleName, new[] { "Operator", "Manager" });
            roleId = association.RoleId;
            path = $"{root}/users/{userId}/roles/{roleId}";
            foreach (var (locale, expected) in new[]
            {
                ("pt-PT", "Já existe esta função para este utilizador"),
                ("pt-BR", "Já existe esta função para este usuário"),
                ("en-US", "This role already exists for this user"),
                ("es-ES", "Este rol ya existe para este usuario")
            })
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, root + "/")
                {
                    Content = JsonContent.Create(new { userId, roleId })
                };
                request.Headers.Add("Accept-Language", locale);
                using var duplicate = await client.SendAsync(request);
                Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
                var error = await duplicate.Content.ReadFromJsonAsync<VianaHub.Global.Gerit.Application.Dtos.Base.ErrorResponse>();
                Assert.NotNull(error);
                Assert.Contains(expected, error.Errors.Values.SelectMany(messages => messages));

                client.DefaultRequestHeaders.Add("Accept-Language", locale);
                try
                {
                    using var invalid = await client.PostAsJsonAsync(root + "/", new { userId = 0, roleId });
                    await AssertLocalizedErrorAsync(invalid, HttpStatusCode.BadRequest);
                    using var absentUser = await client.PostAsJsonAsync(root + "/", new { userId = int.MaxValue, roleId });
                    await AssertLocalizedErrorAsync(absentUser, HttpStatusCode.NotFound);
                    using var absentRole = await client.PostAsJsonAsync(root + "/", new { userId, roleId = int.MaxValue });
                    await AssertLocalizedErrorAsync(absentRole, HttpStatusCode.NotFound);
                    using var absentAssociation = await client.GetAsync($"{root}/users/{int.MaxValue}/roles/{roleId}");
                    await AssertLocalizedErrorAsync(absentAssociation, HttpStatusCode.Gone);
                    using var invalidCsv = await UploadAsync(client, "RoleId;UserId\n1;2\n");
                    await AssertLocalizedErrorAsync(invalidCsv, HttpStatusCode.BadRequest);
                    using var unauthorizedRequest = new HttpRequestMessage(HttpMethod.Get, path);
                    unauthorizedRequest.Headers.Add("X-Test-Role", "User");
                    client.DefaultRequestHeaders.Remove("X-Test-Role");
                    using var unauthorized = await client.SendAsync(unauthorizedRequest);
                    await AssertLocalizedErrorAsync(unauthorized, HttpStatusCode.Forbidden);
                    client.DefaultRequestHeaders.Add("X-Test-Role", "Admin");
                }
                finally
                {
                    client.DefaultRequestHeaders.Remove("Accept-Language");
                }
            }
            var detail = await client.GetFromJsonAsync<UserRoleDetailResponse>(path);
            Assert.Equal(association.Id, detail?.Id);
            foreach (var listPath in new[] { root + "/", $"{root}/user/{userId}", $"{root}/role/{roleId}" })
            {
                var list = await client.GetFromJsonAsync<UserRoleResponse[]>(listPath);
                Assert.Contains(list!, item => item.Id == association.Id);
            }
            var replacementRoleId = authorization.RoleIds["BackOffice"];
            using (var invalidUserId = await client.PutAsJsonAsync($"{root}/user/0", new { roleId }))
                Assert.Equal(HttpStatusCode.BadRequest, invalidUserId.StatusCode);
            using (var invalidRoleId = await client.PutAsJsonAsync($"{root}/user/{userId}", new { roleId = 0 }))
                Assert.Equal(HttpStatusCode.BadRequest, invalidRoleId.StatusCode);
            using (var missingUpdateUser = await client.PutAsJsonAsync($"{root}/user/{int.MaxValue}", new { roleId }))
                Assert.Equal(HttpStatusCode.NotFound, missingUpdateUser.StatusCode);
            using (var missingUpdateRole = await client.PutAsJsonAsync($"{root}/user/{userId}", new { roleId = int.MaxValue }))
                Assert.Equal(HttpStatusCode.NotFound, missingUpdateRole.StatusCode);
            command.Parameters.AddWithValue("@unassignedEmail", $"unassigned-{Guid.NewGuid():N}@example.invalid");
            command.CommandText = "INSERT dbo.Users (TenantId, Name, Email, NormalizedEmail, PasswordHash, CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant, N'TEST_USER_UNASSIGNED', @unassignedEmail, UPPER(@unassignedEmail), N'fixture-only', 1)";
            var unassignedUserId = Assert.IsType<int>(await command.ExecuteScalarAsync());
            using (var noAssociation = await client.PutAsJsonAsync($"{root}/user/{unassignedUserId}", new { roleId }))
                Assert.Equal(HttpStatusCode.Gone, noAssociation.StatusCode);
            command.Parameters.RemoveAt("@unassignedEmail");
            command.CommandText = "SELECT 1";
            using (var update = await client.PutAsJsonAsync($"{root}/user/{userId}", new { roleId = replacementRoleId }))
            {
                Assert.Equal(HttpStatusCode.OK, update.StatusCode);
                var updated = await update.Content.ReadFromJsonAsync<UserRoleResponse>();
                Assert.NotNull(updated);
                Assert.Equal(association.Id, updated.Id);
                Assert.Equal(userId, updated.UserId);
                Assert.Equal(replacementRoleId, updated.RoleId);
            }
            var afterUpdate = Assert.Single((await client.GetFromJsonAsync<UserRoleResponse[]>($"{root}/user/{userId}"))!);
            Assert.Equal(association.Id, afterUpdate.Id);
            Assert.Equal(replacementRoleId, afterUpdate.RoleId);
            using (var staleDelete = await client.DeleteAsync(path))
                Assert.Equal(HttpStatusCode.Gone, staleDelete.StatusCode);
            var afterStaleDelete = Assert.Single((await client.GetFromJsonAsync<UserRoleResponse[]>($"{root}/user/{userId}"))!);
            Assert.Equal(replacementRoleId, afterStaleDelete.RoleId);
            using (var idempotent = await client.PutAsJsonAsync($"{root}/user/{userId}", new { roleId = replacementRoleId }))
                Assert.Equal(HttpStatusCode.OK, idempotent.StatusCode);
            using (var restore = await client.PutAsJsonAsync($"{root}/user/{userId}", new { roleId }))
                Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
            var (otherTenant, _) = await tenants.CreateAsync();
            try
            {
                var otherAuthorization = await UserRoleSqlTestAuthorization.SeedAdminAsync(db, otherTenant);
                using var otherClient = app.CreateClient();
                otherClient.DefaultRequestHeaders.Add("X-Test-Tenant", otherTenant.ToString(System.Globalization.CultureInfo.InvariantCulture));
                otherClient.DefaultRequestHeaders.Add("X-Test-User", otherAuthorization.ActorUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                otherClient.DefaultRequestHeaders.Add("X-Test-Role", "Admin");
                otherClient.DefaultRequestHeaders.Add("X-Test-Permission-Resource", "UserRoles");
                otherClient.DefaultRequestHeaders.Add("X-Test-Permissions", "Create,GetAll,GetBy,Update,Delete,BulkUpload");
                var otherAll = await otherClient.GetFromJsonAsync<UserRoleResponse[]>(root + "/");
                Assert.Contains(otherAll!, item => item.UserId == otherAuthorization.ActorUserId);
                Assert.DoesNotContain(otherAll!, item => item.UserId == userId);
                foreach (var listPath in new[] { $"{root}/user/{userId}", $"{root}/role/{roleId}" })
                    Assert.Empty((await otherClient.GetFromJsonAsync<UserRoleResponse[]>(listPath))!);
                using var hidden = await otherClient.GetAsync(path);
                Assert.Equal(HttpStatusCode.Gone, hidden.StatusCode);
                using var crossDelete = await otherClient.DeleteAsync(path);
                Assert.Equal(HttpStatusCode.Gone, crossDelete.StatusCode);
                using var crossUpdate = await otherClient.PutAsJsonAsync($"{root}/user/{userId}", new { roleId = replacementRoleId });
                Assert.Equal(HttpStatusCode.NotFound, crossUpdate.StatusCode);
                using var crossCreate = await otherClient.PostAsJsonAsync(root + "/", createRequest);
                Assert.Equal(HttpStatusCode.NotFound, crossCreate.StatusCode);
                using var crossBulk = await UploadAsync(otherClient, $"UserId;RoleId\n{userId};{roleId}\n");
                Assert.Equal(HttpStatusCode.NotFound, crossBulk.StatusCode);
                await AssertCrossTenantForeignKeysAsync(db, tenantId, otherTenant, userId, roleId);
            }
            finally
            {
                await tenants.DeleteAsync(otherTenant);
            }
            client.DefaultRequestHeaders.Remove("X-Test-Role");
            client.DefaultRequestHeaders.Add("X-Test-Role", "User");
            using var denied = await client.GetAsync($"{root}/role/{roleId}");
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            client.DefaultRequestHeaders.Remove("X-Test-Role");
            client.DefaultRequestHeaders.Add("X-Test-Role", "Admin");
            foreach (var (method, route, permission) in new[]
            {
                (HttpMethod.Get, root + "/", "GetAll"),
                (HttpMethod.Get, path, "GetBy"),
                (HttpMethod.Get, $"{root}/user/{userId}", "GetBy"),
                (HttpMethod.Get, $"{root}/role/{roleId}", "GetBy"),
                (HttpMethod.Post, root + "/", "Create"),
                (HttpMethod.Put, $"{root}/user/{userId}", "Update"),
                (HttpMethod.Delete, path, "Delete"),
                (HttpMethod.Post, root + "/bulk-upload", "BulkUpload")
            })
            {
                using var deniedClient = app.CreateClient();
                deniedClient.DefaultRequestHeaders.Add("X-Test-Tenant", tenantId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                deniedClient.DefaultRequestHeaders.Add("X-Test-Permission-Resource", "UserRoles");
                foreach (var (role, grant, expected) in new[]
                {
                    ("User", permission, HttpStatusCode.Forbidden),
                    ("BackOffice", "Unrelated", HttpStatusCode.Forbidden),
                    ("anonymous", permission, HttpStatusCode.Unauthorized)
                })
                {
                    using var request = new HttpRequestMessage(method, route);
                    request.Headers.Add("X-Test-Role", role);
                    request.Headers.Add("X-Test-Permissions", grant);
                    if (role == "anonymous")
                        request.Headers.Add("X-Test-Anonymous", "1");
                    if (permission == "Create")
                        request.Content = JsonContent.Create(createRequest);
                    if (permission == "Update")
                        request.Content = JsonContent.Create(new { roleId });
                    using var result = await deniedClient.SendAsync(request);
                    Assert.Equal(expected, result.StatusCode);
                }
            }
            using var deleted = await client.DeleteAsync(path);
            Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
            using var repeatedDelete = await client.DeleteAsync(path);
            Assert.Equal(HttpStatusCode.Gone, repeatedDelete.StatusCode);
            using var gone = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Gone, gone.StatusCode);
            command.Parameters.AddWithValue("@targetUser", userId);
            command.CommandText = "SELECT COUNT(*) FROM dbo.UserRoles WHERE TenantId=@tenant AND UserId=@targetUser";
            Assert.Equal(0, Assert.IsType<int>(await command.ExecuteScalarAsync()));

            var validRow = $"{userId};{roleId}\n";
            using var invalidBulk = await UploadAsync(client, "UserId;RoleId\n" + validRow + "invalid;row\n");
            Assert.Equal(HttpStatusCode.BadRequest, invalidBulk.StatusCode);
            using var invalidHeader = await UploadAsync(client, "RoleId;UserId\n" + validRow);
            Assert.Equal(HttpStatusCode.BadRequest, invalidHeader.StatusCode);
            using var missingBulkUser = await UploadAsync(client, $"UserId;RoleId\n{int.MaxValue};{roleId}\n");
            Assert.Equal(HttpStatusCode.NotFound, missingBulkUser.StatusCode);
            using var missingBulkRole = await UploadAsync(client, $"UserId;RoleId\n{userId};{int.MaxValue}\n");
            Assert.Equal(HttpStatusCode.NotFound, missingBulkRole.StatusCode);
            using var duplicateBulk = await UploadAsync(client, "UserId;RoleId\n" + validRow + validRow);
            Assert.Equal(HttpStatusCode.Conflict, duplicateBulk.StatusCode);
            Assert.Equal(0, Assert.IsType<int>(await command.ExecuteScalarAsync()));
            gate.Reset();
            var bulkResults = await Task.WhenAll(
                UploadAsync(client, "UserId;RoleId\n" + validRow),
                UploadAsync(client, "UserId;RoleId\n" + validRow));
            using var firstBulk = bulkResults[0];
            using var secondBulk = bulkResults[1];
            Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict },
                bulkResults.Select(result => result.StatusCode).Order());
            Assert.Equal(2, gate.Arrivals);
            Assert.Equal(1, gate.SqlConflicts);
            using var existingBulk = await UploadAsync(client, "UserId;RoleId\n" + validRow);
            Assert.Equal(HttpStatusCode.Conflict, existingBulk.StatusCode);
            Assert.Equal(1, Assert.IsType<int>(await command.ExecuteScalarAsync()));

            var secondRoleId = authorization.RoleIds["BackOffice"];
            await using var context = new GeritDbContext(
                new DbContextOptionsBuilder<GeritDbContext>().UseSqlServer(db).Options);
            var repository = new UserRoleDataRepository(context);
            await Assert.ThrowsAsync<UserRoleConflictException>(() => repository.CreateManyAsync(
                [new(tenantId, userId, secondRoleId), new(tenantId, userId, roleId)], authorization.ActorUserId, "BulkUpload", CancellationToken.None));
            Assert.Empty(context.ChangeTracker.Entries<UserRolesEntity>());
            command.CommandText = "SELECT COUNT(*) FROM dbo.UserRoles WHERE TenantId=@tenant AND UserId=@targetUser";
            Assert.Equal(1, Assert.IsType<int>(await command.ExecuteScalarAsync()));

            command.Parameters.AddWithValue("@secondAdminEmail", $"second-admin-{Guid.NewGuid():N}@example.invalid");
            command.CommandText = "INSERT dbo.Users (TenantId,Name,Email,NormalizedEmail,PasswordHash,CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant,N'TEST_SECOND_ADMIN',@secondAdminEmail,UPPER(@secondAdminEmail),N'fixture-only',1)";
            var secondAdminId = Assert.IsType<int>(await command.ExecuteScalarAsync());
            command.Parameters.AddWithValue("@secondAdminId", secondAdminId);
            command.Parameters.AddWithValue("@secondAdminRole", authorization.RoleIds["Admin"]);
            command.CommandText = "INSERT dbo.UserRoles (TenantId,UserId,RoleId) VALUES (@tenant,@secondAdminId,@secondAdminRole)";
            await command.ExecuteNonQueryAsync();

            using var firstAdminClient = app.CreateClient();
            using var secondAdminClient = app.CreateClient();
            foreach (var adminClient in new[] { firstAdminClient, secondAdminClient })
            {
                adminClient.DefaultRequestHeaders.Add("X-Test-Tenant", tenantId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                adminClient.DefaultRequestHeaders.Add("X-Test-Role", "Admin");
                adminClient.DefaultRequestHeaders.Add("X-Test-Permission-Resource", "UserRoles");
                adminClient.DefaultRequestHeaders.Add("X-Test-Permissions", "Update");
            }
            firstAdminClient.DefaultRequestHeaders.Add("X-Test-User", authorization.ActorUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            secondAdminClient.DefaultRequestHeaders.Add("X-Test-User", secondAdminId.ToString(System.Globalization.CultureInfo.InvariantCulture));

            var adminDemotions = await Task.WhenAll(
                firstAdminClient.PutAsJsonAsync($"/v1/user-roles/user/{secondAdminId}", new { roleId = authorization.RoleIds["Operator"] }),
                secondAdminClient.PutAsJsonAsync($"/v1/user-roles/user/{authorization.ActorUserId}", new { roleId = authorization.RoleIds["Operator"] }));
            Assert.Single(adminDemotions, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Single(adminDemotions, response => response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Conflict);
            foreach (var response in adminDemotions)
                response.Dispose();

            command.CommandText = "SELECT COUNT(*) FROM dbo.UserRoles association JOIN dbo.Users [user] ON [user].Id=association.UserId AND [user].TenantId=association.TenantId JOIN dbo.Roles role ON role.Id=association.RoleId AND role.TenantId=association.TenantId WHERE association.TenantId=@tenant AND [user].IsActive=1 AND [user].IsDeleted=0 AND role.Name=N'Admin' AND role.IsActive=1 AND role.IsDeleted=0";
            Assert.True(Assert.IsType<int>(await command.ExecuteScalarAsync()) >= 1);
        }
        finally
        {
            if (db.State == System.Data.ConnectionState.Open)
            {
                await using var cleanup = db.CreateCommand();
                cleanup.Parameters.AddWithValue("@tenant", tenantId);
                cleanup.CommandText = """
                    EXEC sys.sp_set_session_context @key=N'TenantId', @value=@tenant;
                    DELETE FROM dbo.UserRoles WHERE TenantId=@tenant;
                    DELETE FROM dbo.Users WHERE TenantId=@tenant;
                    """;
                await cleanup.ExecuteNonQueryAsync();
            }
            await tenants.DeleteAsync(tenantId);
        }
    }

    [SqlServerIntegrationFact]
    public async Task Mutations_RequireCurrentPersistedGrantsDespiteStaleClaims()
    {
        var tenants = new SqlTestTenantFixture();
        var (tenantId, _) = await tenants.CreateAsync();
        await using var db = new SqlConnection(Environment.GetEnvironmentVariable("GERIT_RLS_TEST_CONNECTIONSTRING"));
        try
        {
            await db.OpenAsync();
            var authorization = await UserRoleSqlTestAuthorization.SeedAdminAsync(db, tenantId);
            await using var command = db.CreateCommand();
            command.Parameters.AddWithValue("@tenant", tenantId);
            command.Parameters.AddWithValue("@email1", $"stale-grant-assigned-{Guid.NewGuid():N}@example.invalid");
            command.CommandText = "EXEC sys.sp_set_session_context @key=N'TenantId', @value=@tenant; INSERT dbo.Users (TenantId,Name,Email,NormalizedEmail,PasswordHash,CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant,N'TEST_STALE_GRANT_ASSIGNED',@email1,UPPER(@email1),N'fixture-only',1)";
            var assignedUserId = Assert.IsType<int>(await command.ExecuteScalarAsync());
            command.Parameters.AddWithValue("@email2", $"stale-grant-unassigned-{Guid.NewGuid():N}@example.invalid");
            command.CommandText = "INSERT dbo.Users (TenantId,Name,Email,NormalizedEmail,PasswordHash,CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant,N'TEST_STALE_GRANT_UNASSIGNED',@email2,UPPER(@email2),N'fixture-only',1)";
            var unassignedUserId = Assert.IsType<int>(await command.ExecuteScalarAsync());
            command.Parameters.AddWithValue("@operatorRole", authorization.RoleIds["Operator"]);
            command.CommandText = "INSERT dbo.UserRoles (TenantId,UserId,RoleId) VALUES (@tenant,@assignedUser,@operatorRole)";
            command.Parameters.AddWithValue("@assignedUser", assignedUserId);
            await command.ExecuteNonQueryAsync();
            command.Parameters.AddWithValue("@adminRole", authorization.RoleIds["Admin"]);
            command.CommandText = "DELETE dbo.RolePermissions WHERE TenantId=@tenant AND RoleId=@adminRole";
            await command.ExecuteNonQueryAsync();

            using var factory = new GeritSqlWebApplicationFactory();
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Test-Tenant", tenantId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            client.DefaultRequestHeaders.Add("X-Test-User", authorization.ActorUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            client.DefaultRequestHeaders.Add("X-Test-Role", "Admin");
            client.DefaultRequestHeaders.Add("X-Test-Permission-Resource", "UserRoles");
            client.DefaultRequestHeaders.Add("X-Test-Permissions", "Create,Update,Delete,BulkUpload,GetAll,GetBy");

            using var create = await client.PostAsJsonAsync("/v1/user-roles/", new { userId = unassignedUserId, roleId = authorization.RoleIds["Operator"] });
            using var update = await client.PutAsJsonAsync($"/v1/user-roles/user/{assignedUserId}", new { roleId = authorization.RoleIds["Manager"] });
            using var delete = await client.DeleteAsync($"/v1/user-roles/users/{assignedUserId}/roles/{authorization.RoleIds["Operator"]}");
            using var bulk = await UploadAsync(client, $"UserId;RoleId\n{unassignedUserId};{authorization.RoleIds["Operator"]}\n");

            Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, bulk.StatusCode);

            command.CommandText = "SELECT COUNT(*) FROM dbo.UserRoles WHERE TenantId=@tenant AND UserId=@assignedUser";
            Assert.Equal(1, Assert.IsType<int>(await command.ExecuteScalarAsync()));
            command.CommandText = "SELECT COUNT(*) FROM dbo.UserRoles WHERE TenantId=@tenant AND UserId=@unassignedUser";
            command.Parameters.AddWithValue("@unassignedUser", unassignedUserId);
            Assert.Equal(0, Assert.IsType<int>(await command.ExecuteScalarAsync()));
            command.CommandText = "SELECT RoleId FROM dbo.UserRoles WHERE TenantId=@tenant AND UserId=@assignedUser";
            Assert.Equal(authorization.RoleIds["Operator"], Assert.IsType<int>(await command.ExecuteScalarAsync()));
        }
        finally
        {
            if (db.State == System.Data.ConnectionState.Open)
            {
                await using var cleanup = db.CreateCommand();
                cleanup.Parameters.AddWithValue("@tenant", tenantId);
                cleanup.CommandText = "EXEC sys.sp_set_session_context @key=N'TenantId', @value=@tenant; DELETE dbo.UserRoles WHERE TenantId=@tenant; DELETE dbo.Users WHERE TenantId=@tenant;";
                await cleanup.ExecuteNonQueryAsync();
            }
            await tenants.DeleteAsync(tenantId);
        }
    }

    private static async Task AssertLocalizedErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<VianaHub.Global.Gerit.Application.Dtos.Base.ErrorResponse>();
        Assert.NotNull(error);
        var messages = error.Errors.Values.SelectMany(values => values).Append(error.Title ?? string.Empty).ToArray();
        Assert.Contains(messages, message => !string.IsNullOrWhiteSpace(message));
        Assert.DoesNotContain(messages, message =>
            System.Text.RegularExpressions.Regex.IsMatch(message, @"^(Api|Application|Domain)\.[A-Za-z0-9_.]+$"));
    }

    private static async Task AssertCrossTenantForeignKeysAsync(
        SqlConnection db, int tenantId, int otherTenant, int userId, int roleId)
    {
        await using var transaction = (SqlTransaction)await db.BeginTransactionAsync();
        await using var command = db.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.AddWithValue("@tenant", tenantId);
        command.Parameters.AddWithValue("@other", otherTenant);
        command.Parameters.AddWithValue("@user", userId);
        command.Parameters.AddWithValue("@role", roleId);
        command.Parameters.AddWithValue("@email", $"fk-{Guid.NewGuid():N}@example.invalid");
        try
        {
            command.CommandText = """
                EXEC sys.sp_set_session_context @key=N'TenantId', @value=@other;
                INSERT dbo.Users (TenantId, Name, Email, NormalizedEmail, PasswordHash, CreatedBy)
                OUTPUT INSERTED.Id VALUES (@other, N'TEST_FK_USER', @email, UPPER(@email), N'fixture-only', 1);
                """;
            command.Parameters.AddWithValue("@otherUser", Assert.IsType<int>(await command.ExecuteScalarAsync()));
            command.CommandText = """
                INSERT dbo.Roles (TenantId, Name, Description, CreatedBy)
                OUTPUT INSERTED.Id VALUES (@other, N'TEST_ROLE_FK', N'Test only', 1);
                """;
            command.Parameters.AddWithValue("@otherRole", Assert.IsType<int>(await command.ExecuteScalarAsync()));
            command.CommandText = "INSERT dbo.UserRoles (TenantId, UserId, RoleId) VALUES (@other, @user, @otherRole)";
            var wrongUser = await Assert.ThrowsAsync<SqlException>(() => command.ExecuteNonQueryAsync());
            Assert.Equal(547, wrongUser.Number);
            Assert.Contains("FK_UserRoles_User", wrongUser.Message, StringComparison.Ordinal);
            command.CommandText = "INSERT dbo.UserRoles (TenantId, UserId, RoleId) VALUES (@other, @otherUser, @role)";
            var wrongRole = await Assert.ThrowsAsync<SqlException>(() => command.ExecuteNonQueryAsync());
            Assert.Equal(547, wrongRole.Number);
            Assert.Contains("FK_UserRoles_Role", wrongRole.Message, StringComparison.Ordinal);
        }
        finally
        {
            await transaction.RollbackAsync();
            command.Transaction = null;
            command.CommandText = "EXEC sys.sp_set_session_context @key=N'TenantId', @value=@tenant";
            await command.ExecuteNonQueryAsync();
        }
    }

    private sealed class AssociationInsertGate(int tenantId) : SaveChangesInterceptor
    {
        private TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;
        private int _sqlConflicts;
        public int Arrivals => _arrivals;
        public int SqlConflicts => _sqlConflicts;

        public void Reset()
        {
            _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _arrivals = 0;
            _sqlConflicts = 0;
        }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<UserRolesEntity>()
                .Any(entry => entry.State == EntityState.Added && entry.Entity.TenantId == tenantId) == true)
            {
                if (Interlocked.Increment(ref _arrivals) == 2)
                    _release.TrySetResult();
                await _release.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }
            return result;
        }

        public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
        {
            for (Exception? current = eventData.Exception; current is not null; current = current.InnerException)
            {
                if (current is SqlException { Number: 1205 or 2601 or 2627 })
                {
                    Interlocked.Increment(ref _sqlConflicts);
                    break;
                }
            }
            return Task.CompletedTask;
        }
    }

    private sealed class AssociationReadBarrier : DbCommandInterceptor
    {
        private TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _enabled;
        private int _arrivals;
        public int Arrivals => Volatile.Read(ref _arrivals);

        public void Enable()
        {
            _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Volatile.Write(ref _arrivals, 0);
            Volatile.Write(ref _enabled, 1);
        }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, DbDataReader result,
            CancellationToken cancellationToken = default)
        {
            if (Volatile.Read(ref _enabled) == 0 ||
                !command.CommandText.Contains("[dbo].[UserRoles]", StringComparison.OrdinalIgnoreCase))
                return result;

            if (Interlocked.Increment(ref _arrivals) == 2)
            {
                Volatile.Write(ref _enabled, 0);
                _release.TrySetResult();
            }

            await _release.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            return result;
        }
    }

    [SqlServerIntegrationFact]
    public async Task ConcurrentPutAndDeleteKeepOneSerializedOutcome()
    {
        var tenants = new SqlTestTenantFixture();
        var (tenantId, _) = await tenants.CreateAsync();
        await using var db = new SqlConnection(Environment.GetEnvironmentVariable("GERIT_RLS_TEST_CONNECTIONSTRING"));
        try
        {
            await db.OpenAsync();
            var authorization = await UserRoleSqlTestAuthorization.SeedAdminAsync(db, tenantId);
            await using var command = db.CreateCommand();
            command.Parameters.AddWithValue("@tenant", tenantId);
            command.Parameters.AddWithValue("@email1", $"put-race-a-{Guid.NewGuid():N}@example.invalid");
            command.Parameters.AddWithValue("@email2", $"put-race-b-{Guid.NewGuid():N}@example.invalid");
            command.CommandText = "EXEC sys.sp_set_session_context @key=N'TenantId', @value=@tenant; INSERT dbo.Users (TenantId,Name,Email,NormalizedEmail,PasswordHash,CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant,N'TEST_PUT_RACE_A',@email1,UPPER(@email1),N'fixture-only',1);";
            var firstUserId = Assert.IsType<int>(await command.ExecuteScalarAsync());
            command.CommandText = "INSERT dbo.Users (TenantId,Name,Email,NormalizedEmail,PasswordHash,CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant,N'TEST_PUT_RACE_B',@email2,UPPER(@email2),N'fixture-only',1);";
            var secondUserId = Assert.IsType<int>(await command.ExecuteScalarAsync());
            var roleIds = new[]
            {
                authorization.RoleIds["Manager"],
                authorization.RoleIds["BackOffice"],
                authorization.RoleIds["Operator"]
            };
            command.Parameters.AddWithValue("@firstUser", firstUserId);
            command.Parameters.AddWithValue("@secondUser", secondUserId);
            command.Parameters.AddWithValue("@roleA", roleIds[0]);
            command.CommandText = "INSERT dbo.UserRoles (TenantId,UserId,RoleId) VALUES (@tenant,@firstUser,@roleA),(@tenant,@secondUser,@roleA);";
            Assert.Equal(2, await command.ExecuteNonQueryAsync());

            var gate = new AssociationInsertGate(tenantId);
            var readBarrier = new AssociationReadBarrier();
            using var factory = new GeritSqlWebApplicationFactory();
            using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                var original = services.Last(service => service.ServiceType == typeof(DbContextOptions<GeritDbContext>));
                services.AddScoped(provider =>
                {
                    var options = (DbContextOptions<GeritDbContext>)original.ImplementationFactory!(provider);
                    return new DbContextOptionsBuilder<GeritDbContext>(options).AddInterceptors(gate, readBarrier).Options;
                });
            }));
            using var client = app.CreateClient();
            client.DefaultRequestHeaders.Add("X-Test-Tenant", tenantId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            client.DefaultRequestHeaders.Add("X-Test-User", authorization.ActorUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            client.DefaultRequestHeaders.Add("X-Test-Role", "Admin");
            client.DefaultRequestHeaders.Add("X-Test-Permission-Resource", "UserRoles");
            client.DefaultRequestHeaders.Add("X-Test-Permissions", "Create,GetAll,GetBy,Update,Delete,BulkUpload");

            readBarrier.Enable();
            var putResults = await Task.WhenAll(
                client.PutAsJsonAsync($"/v1/user-roles/user/{firstUserId}", new { roleId = roleIds[1] }),
                client.PutAsJsonAsync($"/v1/user-roles/user/{firstUserId}", new { roleId = roleIds[2] }));
            Assert.Equal(2, readBarrier.Arrivals);
            Assert.All(putResults, response => Assert.Contains(response.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
            Assert.Contains(putResults, response => response.StatusCode == HttpStatusCode.OK);
            foreach (var response in putResults.Where(response => response.StatusCode == HttpStatusCode.OK))
            {
                var body = await response.Content.ReadFromJsonAsync<UserRoleResponse>();
                Assert.NotNull(body);
                Assert.Contains(body.RoleId, new[] { roleIds[1], roleIds[2] });
            }
            var firstPutReadback = await client.GetFromJsonAsync<UserRoleResponse[]>($"/v1/user-roles/user/{firstUserId}");
            Assert.NotNull(firstPutReadback);
            var firstAfterPuts = Assert.Single(firstPutReadback);
            Assert.Contains(firstAfterPuts.RoleId, new[] { roleIds[1], roleIds[2] });

            readBarrier.Enable();
            var putDelete = await Task.WhenAll(
                client.PutAsJsonAsync($"/v1/user-roles/user/{secondUserId}", new { roleId = roleIds[1] }),
                client.DeleteAsync($"/v1/user-roles/users/{secondUserId}/roles/{roleIds[0]}"));
            Assert.Equal(2, readBarrier.Arrivals);
            Assert.Contains(putDelete, response => response.StatusCode == HttpStatusCode.OK);
            Assert.Contains(putDelete, response => response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.Gone);
            Assert.Equal(1, putDelete.Count(response => response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.Gone));
            var secondAfterRace = await client.GetFromJsonAsync<UserRoleResponse[]>($"/v1/user-roles/user/{secondUserId}");
            Assert.NotNull(secondAfterRace);
            Assert.True(secondAfterRace.Length is 0 or 1);
            if (secondAfterRace.Length == 1)
                Assert.Equal(roleIds[1], secondAfterRace[0].RoleId);

            command.Parameters.AddWithValue("@email3", $"put-post-race-{Guid.NewGuid():N}@example.invalid");
            command.CommandText = "INSERT dbo.Users (TenantId,Name,Email,NormalizedEmail,PasswordHash,CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant,N'TEST_PUT_POST_RACE',@email3,UPPER(@email3),N'fixture-only',1)";
            var thirdUserId = Assert.IsType<int>(await command.ExecuteScalarAsync());
            command.Parameters.AddWithValue("@thirdUser", thirdUserId);
            command.CommandText = "INSERT dbo.UserRoles (TenantId,UserId,RoleId) VALUES (@tenant,@thirdUser,@roleA)";
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
            var putPostResults = await Task.WhenAll(
                client.PutAsJsonAsync($"/v1/user-roles/user/{thirdUserId}", new { roleId = roleIds[1] }),
                client.PostAsJsonAsync("/v1/user-roles/", new { userId = thirdUserId, roleId = roleIds[2] }));
            using var putPostUpdate = putPostResults[0];
            using var putPostCreate = putPostResults[1];
            Assert.Equal(HttpStatusCode.OK, putPostResults[0].StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, putPostResults[1].StatusCode);
            var thirdAfterRace = Assert.Single((await client.GetFromJsonAsync<UserRoleResponse[]>($"/v1/user-roles/user/{thirdUserId}"))!);
            Assert.Equal(roleIds[1], thirdAfterRace.RoleId);

            command.Parameters.AddWithValue("@email4", $"post-bulk-race-{Guid.NewGuid():N}@example.invalid");
            command.CommandText = "INSERT dbo.Users (TenantId,Name,Email,NormalizedEmail,PasswordHash,CreatedBy) OUTPUT INSERTED.Id VALUES (@tenant,N'TEST_POST_BULK_RACE',@email4,UPPER(@email4),N'fixture-only',1)";
            var fourthUserId = Assert.IsType<int>(await command.ExecuteScalarAsync());
            gate.Reset();
            var postBulkResults = await Task.WhenAll(
                client.PostAsJsonAsync("/v1/user-roles/", new { userId = fourthUserId, roleId = roleIds[0] }),
                UploadAsync(client, $"UserId;RoleId\n{fourthUserId};{roleIds[1]}\n"));
            using var concurrentPost = postBulkResults[0];
            using var concurrentBulk = postBulkResults[1];
            Assert.Equal(2, gate.Arrivals);
            Assert.Equal(1, gate.SqlConflicts);
            Assert.Contains(postBulkResults, response => response.StatusCode == HttpStatusCode.Conflict);
            Assert.Contains(postBulkResults, response => response.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK);
            Assert.Equal(1, postBulkResults.Count(response => response.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK));
            var fourthAfterRace = Assert.Single((await client.GetFromJsonAsync<UserRoleResponse[]>($"/v1/user-roles/user/{fourthUserId}"))!);
            Assert.Contains(fourthAfterRace.RoleId, new[] { roleIds[0], roleIds[1] });
        }
        finally
        {
            if (db.State == System.Data.ConnectionState.Open)
            {
                await using var cleanup = db.CreateCommand();
                cleanup.Parameters.AddWithValue("@tenant", tenantId);
                cleanup.CommandText = "EXEC sys.sp_set_session_context @key=N'TenantId', @value=@tenant; DELETE dbo.UserRoles WHERE TenantId=@tenant; DELETE dbo.Users WHERE TenantId=@tenant;";
                await cleanup.ExecuteNonQueryAsync();
            }
            await tenants.DeleteAsync(tenantId);
        }
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string csv)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(csv, System.Text.Encoding.UTF8, "text/csv"), "file", "user-roles.csv");
        return await client.PostAsync("/v1/user-roles/bulk-upload", form);
    }
}
