-- Reverte apenas os grants criados por Migrate-Authorization-Actions.sql.
-- Exige janela controlada: verificar que nenhum grant do ledger foi reatribuido
-- intencionalmente apos a migracao. Preserva Actions e Resources preexistentes.
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;

    -- O rollback precisa localizar os grants do ledger em todos os tenants.
    EXEC sys.sp_set_session_context @key = N'IsSuperAdmin', @value = 1;

    IF OBJECT_ID(N'dbo.AuthorizationActionMigrationGrants', N'U') IS NULL
        THROW 51003, 'Migration ledger is missing.', 1;
    IF OBJECT_ID(N'dbo.AuthorizationActionMigrationActions', N'U') IS NULL
        THROW 51005, 'Action migration ledger is missing.', 1;
    IF OBJECT_ID(N'dbo.AuthorizationActionMigrationResources', N'U') IS NULL
        THROW 51006, 'Resource migration ledger is missing.', 1;

    DELETE rp
    FROM dbo.RolePermissions rp
    JOIN dbo.AuthorizationActionMigrationGrants ledger
      ON ledger.TenantId = rp.TenantId
     AND ledger.RoleId = rp.RoleId
     AND ledger.ResourceId = rp.ResourceId
     AND ledger.ActionId = rp.ActionId;

    IF EXISTS
    (
        SELECT 1 FROM dbo.RolePermissions rp
        WHERE rp.ActionId IN (SELECT Id FROM dbo.AuthorizationActionMigrationActions)
           OR rp.ResourceId IN (SELECT Id FROM dbo.AuthorizationActionMigrationResources)
    )
        THROW 51007, 'Migration-created catalog rows are still referenced by grants outside the ledger.', 1;

    DELETE r FROM dbo.Resources r
    JOIN dbo.AuthorizationActionMigrationResources ledger ON ledger.Id = r.Id;
    DELETE a FROM dbo.Actions a
    JOIN dbo.AuthorizationActionMigrationActions ledger ON ledger.Id = a.Id;

    DELETE FROM dbo.AuthorizationActionMigrationGrants;
    DELETE FROM dbo.AuthorizationActionMigrationResources;
    DELETE FROM dbo.AuthorizationActionMigrationActions;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
