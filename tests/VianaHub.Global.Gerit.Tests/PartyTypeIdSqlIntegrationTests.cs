using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VianaHub.Global.Gerit.Application.Dtos.Request.Business.PartyType;
using VianaHub.Global.Gerit.Application.Services.Business;
using VianaHub.Global.Gerit.Domain.Entities.Business;
using VianaHub.Global.Gerit.Domain.Interfaces.Base;
using VianaHub.Global.Gerit.Domain.Services.Business;
using VianaHub.Global.Gerit.Domain.Tools.Notifications;
using VianaHub.Global.Gerit.Domain.Validators.Business.PartyType;
using VianaHub.Global.Gerit.Infra.Data.Context;
using VianaHub.Global.Gerit.Infra.Data.Mappings.Business;
using VianaHub.Global.Gerit.Infra.Data.Repository.Business;

namespace VianaHub.Global.Gerit.Tests;

[Trait("Category", "SqlServerIntegration")]
public class PartyTypeIdSqlIntegrationTests
{
    [SqlServerRlsFact]
    public async Task ApplicationReturnsDatabaseGeneratedIdsAndPersistsTranslationForeignKeys()
    {
        await using var fixture = new SqlFixture();
        await fixture.InitializeAsync();
        await using var context = fixture.CreateContext();
        var notify = new Notify();
        var app = CreateApplication(context, notify);

        var first = await app.CreateAsync(Request("Dynamic One"), CancellationToken.None);
        var second = await app.CreateAsync(Request("Dynamic Two"), CancellationToken.None);

        Assert.InRange(first, (byte)3, byte.MaxValue);
        Assert.True(second > first);
        Assert.False(notify.HasNotify());
        // O retorno deve ser o ID materializado pelo EF, não apenas um valor calculado.
        Assert.Equal(first, context.PartyTypes.Local.Single(p => p.Code == "DYNAMIC_ONE").Id);
        Assert.Equal(second, context.PartyTypes.Local.Single(p => p.Code == "DYNAMIC_TWO").Id);
        await using var verification = fixture.CreateContext();
        await AssertGraphAsync(verification, first, "DYNAMIC_ONE");
        await AssertGraphAsync(verification, second, "DYNAMIC_TWO");
        var seeds = await verification.PartyTypes.Where(p => p.Id <= 2).OrderBy(p => p.Id).ToListAsync();
        Assert.Equal(new[] { "INDIVIDUAL", "ORGANIZATION" }, seeds.Select(p => p.Code));
        Assert.Equal(new byte[] { 1, 2 }, seeds.Select(p => p.Id));
        var key = verification.Model.FindEntityType(typeof(PartyTypeEntity))!.FindPrimaryKey()!.Properties.Single();
        Assert.Equal(typeof(byte), key.ClrType);
        Assert.Equal(typeof(PartyTypeEntity), key.PropertyInfo!.DeclaringType);
        Assert.Equal(ValueGenerated.OnAdd, key.ValueGenerated);
        Assert.Equal(1, await verification.Database.SqlQuery<int>(
            $"SELECT COLUMNPROPERTY(OBJECT_ID(N'dbo.PartyTypes'), N'Id', 'IsIdentity') AS [Value]").SingleAsync());
    }

    [SqlServerRlsFact]
    public async Task ConcurrentCreatesPersistDistinctDatabaseGeneratedIdsAndBothGraphs()
    {
        await using var fixture = new SqlFixture();
        await fixture.InitializeAsync();
        await using var firstContext = fixture.CreateContext();
        await using var secondContext = fixture.CreateContext();
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = Entity("CONCURRENT_FIRST");
        var second = Entity("CONCURRENT_SECOND");
        async Task<bool> CreateAsync(GeritDbContext context, PartyTypeEntity entity)
        {
            await start.Task;
            return await new PartyTypeDataRepository(context).AddAsync(entity, CancellationToken.None);
        }
        var firstTask = CreateAsync(firstContext, first);
        var secondTask = CreateAsync(secondContext, second);
        start.SetResult();

        Assert.All(await Task.WhenAll(firstTask, secondTask), success => Assert.True(success));
        Assert.NotEqual(first.Id, second.Id);
        Assert.InRange(first.Id, (byte)3, byte.MaxValue);
        Assert.InRange(second.Id, (byte)3, byte.MaxValue);
        await using var verification = fixture.CreateContext();
        await AssertGraphAsync(verification, first.Id, first.Code!);
        await AssertGraphAsync(verification, second.Id, second.Code!);
    }

    [SqlServerRlsFact]
    public async Task FailedGraphInsertRollsBackParentAndTranslationsWithoutAssumingGaplessIdentity()
    {
        await using var fixture = new SqlFixture();
        await fixture.InitializeAsync();
        await using var context = fixture.CreateContext();
        var invalid = Entity("ROLLBACK");
        invalid.Translations.Add(new PartyTypeTranslationsEntity(0, "en-US", "Duplicate language", null));

        await Assert.ThrowsAsync<DbUpdateException>(() => new PartyTypeDataRepository(context).AddAsync(invalid, CancellationToken.None));

        Assert.Null(context.Database.CurrentTransaction);
        await using var verification = fixture.CreateContext();
        Assert.False(await verification.PartyTypes.AnyAsync(p => p.Code == "ROLLBACK"));
        Assert.False(await verification.Set<PartyTypeTranslationsEntity>().AnyAsync());
        var valid = Entity("AFTER_ROLLBACK");
        Assert.True(await new PartyTypeDataRepository(verification).AddAsync(valid, CancellationToken.None));
        Assert.InRange(valid.Id, (byte)3, byte.MaxValue);
        await AssertGraphAsync(verification, valid.Id, valid.Code!);
    }

    private static PartyTypeEntity Entity(string code)
    {
        var entity = new PartyTypeEntity(code, 1);
        entity.Translations.Add(new PartyTypeTranslationsEntity(0, "en-US", code, null));
        entity.Translations.Add(new PartyTypeTranslationsEntity(0, "pt-PT", $"PT {code}", null));
        return entity;
    }

    private static CreatePartyTypeRequest Request(string name) => new()
    {
        Translations = [new() { LanguageCode = "en-US", Name = name }, new() { LanguageCode = "pt-PT", Name = $"PT {name}" }]
    };

    private static PartyTypeAppService CreateApplication(GeritDbContext context, Notify notify)
    {
        var localization = new Mock<ILocalizationService>();
        localization.Setup(l => l.GetMessage(It.IsAny<string>())).Returns((string key) => key);
        localization.Setup(l => l.GetMessage(It.IsAny<string>(), It.IsAny<object?[]>()))
            .Returns((string key, object?[] _) => key);
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(u => u.GetUserId()).Returns(1);
        var repository = new PartyTypeDataRepository(context);
        var domain = new PartyTypeDomainService(repository, new PartyTypeValidator(localization.Object), notify);
        return new PartyTypeAppService(repository, domain, notify, localization.Object, currentUser.Object,
            NullLogger<PartyTypeAppService>.Instance);
    }

    private static async Task AssertGraphAsync(GeritDbContext context, byte id, string code)
    {
        var entity = await context.PartyTypes.Include(p => p.Translations).SingleAsync(p => p.Id == id);
        Assert.Equal(id, entity.Id);
        Assert.Equal(code, entity.Code);
        Assert.Equal(2, entity.Translations.Count);
        Assert.All(entity.Translations, t => Assert.Equal(id, t.PartyTypeId));
        Assert.Equal(new[] { "en-US", "pt-PT" }, entity.Translations.Select(t => t.LanguageCode).OrderBy(l => l));
        Assert.DoesNotContain(entity.Translations, t => t.PartyTypeId == 0);
    }

    private sealed class SchemaContext(DbContextOptions<SchemaContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new PartyTypeMapping());
            modelBuilder.ApplyConfiguration(new PartyTypeTranslationsMapping());
            modelBuilder.Entity<PartyTypeEntity>().HasQueryFilter(p => !p.IsDeleted);
        }
    }

    internal sealed class SqlFixture : IAsyncDisposable
    {
        private readonly string _database = $"Gerit_PartyTypeIdTest_{Guid.NewGuid():N}";
        private readonly string _sourceConnectionString;
        private readonly string _administrativeConnectionString;
        private readonly SchemaContext _schema;
        private int? _databaseId;
        private DateTime? _databaseCreatedAt;
        private bool _preflightCompleted;
        private bool _disposed;

        public string DatabaseName => _database;
        public string ConnectionString { get; }

        public SqlFixture(string? sourceConnectionString = null)
        {
            sourceConnectionString ??= Environment.GetEnvironmentVariable("GERIT_RLS_TEST_CONNECTIONSTRING")
                ?? throw new InvalidOperationException("GERIT_RLS_TEST_CONNECTIONSTRING is required.");
            var source = new SqlConnectionStringBuilder(sourceConnectionString);
            if (!string.Equals(source.InitialCatalog, "tgerit", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("PartyType SQL fixture source must be the authorized tgerit catalog.");
            _sourceConnectionString = source.ConnectionString;
            if (string.Equals(_database, "master", StringComparison.OrdinalIgnoreCase)
                || string.Equals(_database, "tgerit", StringComparison.OrdinalIgnoreCase)
                || string.Equals(_database, "geritdb", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Generated PartyType SQL fixture name is reserved.");

            // A base efémera é criada no servidor autorizado, sem alterar o catálogo de origem.
            var builder = new SqlConnectionStringBuilder(source.ConnectionString)
            {
                Encrypt = true,
                InitialCatalog = _database,
                Pooling = false
            };
            ConnectionString = builder.ConnectionString;
            source.InitialCatalog = "master";
            source.Pooling = false;
            source.Encrypt = true;
            _administrativeConnectionString = source.ConnectionString;
            _schema = new SchemaContext(new DbContextOptionsBuilder<SchemaContext>().UseSqlServer(ConnectionString).Options);
        }

        public async Task InitializeAsync()
        {
            await ValidateSourceCatalogAsync();
            await PreflightTargetDatabaseAsync();
            Exception? creationError = null;
            try
            {
                await _schema.Database.EnsureCreatedAsync();
            }
            catch (Exception exception)
            {
                creationError = exception;
            }

            try
            {
                await CaptureDatabaseIdentityAsync();
            }
            catch (Exception identityError)
            {
                if (creationError is not null)
                    throw new InvalidOperationException("PartyType test database creation failed and its ownership identity could not be verified.", new AggregateException(creationError, identityError));
                throw;
            }

            if (creationError is not null)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(creationError).Throw();

            await ValidateCreatedDatabaseAsync();
            // Seeds somente na base isolada; a criação positiva usa o repository real.
            await _schema.Database.ExecuteSqlRawAsync("""
                SET IDENTITY_INSERT dbo.PartyTypes ON;
                INSERT INTO dbo.PartyTypes (Id, Code, CreatedBy)
                VALUES (1, N'INDIVIDUAL', 1), (2, N'ORGANIZATION', 1);
                SET IDENTITY_INSERT dbo.PartyTypes OFF;
                """);
        }

        public GeritDbContext CreateContext() => new(
            new DbContextOptionsBuilder<GeritDbContext>()
                .UseSqlServer(ConnectionString, sql => sql.CommandTimeout(10))
                .UseModel(_schema.Model).Options);

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
                return;
            _disposed = true;
            await _schema.DisposeAsync();
            if (!_preflightCompleted)
                return;

            await using var connection = new SqlConnection(_administrativeConnectionString);
            await connection.OpenAsync();
            await using var identityCommand = connection.CreateCommand();
            identityCommand.CommandText = "SELECT database_id, create_date FROM sys.databases WHERE name = @database;";
            identityCommand.Parameters.Add("@database", System.Data.SqlDbType.NVarChar, 128).Value = _database;
            await using var reader = await identityCommand.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                return;

            if (_databaseId is null || _databaseCreatedAt is null
                || reader.GetInt32(0) != _databaseId.Value
                || reader.GetDateTime(1) != _databaseCreatedAt.Value)
                throw new InvalidOperationException("PartyType test database ownership/identity could not be proven; refusing to drop it.");
            await reader.CloseAsync();

            await using var dropCommand = connection.CreateCommand();
            dropCommand.CommandText = """
                IF DB_ID(@database) IS NULL
                    RETURN;
                IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = @database AND database_id = @databaseId AND create_date = @createdAt)
                    THROW 51000, 'PartyType test database identity changed; refusing to drop it.', 1;
                DECLARE @sql nvarchar(max) = N'DROP DATABASE ' + QUOTENAME(@database);
                EXEC sys.sp_executesql @sql;
                IF DB_ID(@database) IS NOT NULL
                    THROW 51001, 'PartyType test database cleanup did not complete.', 1;
                """;
            dropCommand.Parameters.Add("@database", System.Data.SqlDbType.NVarChar, 128).Value = _database;
            dropCommand.Parameters.Add("@databaseId", System.Data.SqlDbType.Int).Value = _databaseId.Value;
            dropCommand.Parameters.Add("@createdAt", System.Data.SqlDbType.DateTime).Value = _databaseCreatedAt.Value;
            await dropCommand.ExecuteNonQueryAsync();
        }

        private async Task PreflightTargetDatabaseAsync()
        {
            Assert.StartsWith("Gerit_PartyTypeIdTest_", _database, StringComparison.Ordinal);
            Assert.Equal(_database, new SqlConnectionStringBuilder(ConnectionString).InitialCatalog);
            Assert.False(new SqlConnectionStringBuilder(ConnectionString).Pooling);

            await using var connection = new SqlConnection(_administrativeConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT DB_NAME(), DB_ID(@database), IS_SRVROLEMEMBER(N'dbcreator'),
                       HAS_PERMS_BY_NAME(NULL, N'SERVER', N'CREATE ANY DATABASE'),
                       HAS_PERMS_BY_NAME(NULL, N'SERVER', N'ALTER ANY DATABASE'),
                       HAS_PERMS_BY_NAME(NULL, N'SERVER', N'CONTROL SERVER');
                """;
            command.Parameters.Add("@database", System.Data.SqlDbType.NVarChar, 128).Value = _database;
            await using var reader = await command.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("master", reader.GetString(0));
            Assert.True(reader.IsDBNull(1), "Generated PartyType test database already exists; it will not be reused or deleted.");
            var dbCreator = reader.IsDBNull(2) ? 0 : reader.GetInt32(2);
            var canCreate = dbCreator == 1 || HasPermission(reader, 3) || HasPermission(reader, 4) || HasPermission(reader, 5);
            var canDrop = dbCreator == 1 || HasPermission(reader, 4) || HasPermission(reader, 5);
            Assert.True(canCreate && canDrop, "SQL login lacks the existing permission required to create and drop its uniquely named test database.");
            await reader.CloseAsync();
            _preflightCompleted = true;
        }

        private async Task ValidateSourceCatalogAsync()
        {
            await using var connection = new SqlConnection(_sourceConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT DB_NAME();";
            if (!string.Equals(Convert.ToString(await command.ExecuteScalarAsync()), "tgerit", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("PartyType SQL fixture connection did not resolve to the authorized tgerit catalog.");
        }

        private async Task CaptureDatabaseIdentityAsync()
        {
            await using var connection = new SqlConnection(_administrativeConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT database_id, create_date FROM sys.databases WHERE name = @database;";
            command.Parameters.Add("@database", System.Data.SqlDbType.NVarChar, 128).Value = _database;
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                throw new InvalidOperationException("Generated PartyType test database was not found after EnsureCreated.");
            _databaseId = reader.GetInt32(0);
            _databaseCreatedAt = reader.GetDateTime(1);
            if (await reader.ReadAsync())
                throw new InvalidOperationException("Generated PartyType test database name is not unique.");
        }

        private async Task ValidateCreatedDatabaseAsync()
        {
            await using var connection = new SqlConnection(ConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT DB_NAME(), DB_ID(),
                       (SELECT COUNT(*) FROM sys.tables WHERE schema_id = SCHEMA_ID(N'dbo')),
                       OBJECT_ID(N'dbo.PartyTypes'), OBJECT_ID(N'dbo.PartyTypeTranslations');
                """;
            await using var reader = await command.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal(_database, reader.GetString(0));
            Assert.Equal(_databaseId, Convert.ToInt32(reader.GetValue(1)));
            Assert.Equal(2, reader.GetInt32(2));
            Assert.False(reader.IsDBNull(3));
            Assert.False(reader.IsDBNull(4));
        }

        private static bool HasPermission(System.Data.Common.DbDataReader reader, int ordinal) =>
            !reader.IsDBNull(ordinal) && Convert.ToInt32(reader.GetValue(ordinal)) == 1;

        public static async Task AssertDatabaseDoesNotExistAsync(string sourceConnectionString, string databaseName)
        {
            Assert.StartsWith("Gerit_PartyTypeIdTest_", databaseName, StringComparison.Ordinal);
            var builder = new SqlConnectionStringBuilder(sourceConnectionString)
            {
                InitialCatalog = "master",
                Pooling = false,
                Encrypt = true
            };
            await using var connection = new SqlConnection(builder.ConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT DB_ID(@database);";
            command.Parameters.Add("@database", System.Data.SqlDbType.NVarChar, 128).Value = databaseName;
            Assert.Equal(DBNull.Value, await command.ExecuteScalarAsync());
        }
    }
}
