/*
    Rollback for 20261204_UserRoles_SingleRoleCardinality.sql.
    Run only through the approved schema-change process with full RLS visibility.
    This restores the former, less restrictive key; it does not change data.
*/
SET XACT_ABORT ON;

IF ISNULL(TRY_CONVERT(INT, SESSION_CONTEXT(N'IsSuperAdmin')), 0) <> 1
BEGIN
    ;THROW 51000, 'UserRoles rollback requires the approved full-visibility RLS context.', 1;
END;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.UserRoles', N'U') IS NULL
        THROW 51000, 'dbo.UserRoles does not exist.', 1;

    DECLARE @rowCount BIGINT;
    SELECT @rowCount = COUNT_BIG(*) FROM dbo.UserRoles WITH (TABLOCKX, HOLDLOCK);

    IF EXISTS
    (
        SELECT 1 FROM sys.key_constraints
        WHERE parent_object_id = OBJECT_ID(N'dbo.UserRoles')
          AND name = N'UQ_UserRoles'
          AND type = 'UQ'
    )
        ALTER TABLE dbo.UserRoles DROP CONSTRAINT UQ_UserRoles;

    ALTER TABLE dbo.UserRoles
        ADD CONSTRAINT UQ_UserRoles UNIQUE (TenantId, UserId, RoleId);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
