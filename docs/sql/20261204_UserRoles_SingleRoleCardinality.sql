/*
    Reduces UserRoles cardinality to one role per user and tenant.

    Operational preconditions:
    - Run only through the approved schema-change process.
    - The executing SQL session must already have the approved RLS visibility
      context (SESSION_CONTEXT('IsSuperAdmin') = 1). This script does not alter
      the RLS policy or set privileged context itself.
    - Do not resolve duplicate assignments automatically. Resolve them through
      an explicitly reviewed data decision, then rerun this script.
*/
SET XACT_ABORT ON;

IF ISNULL(TRY_CONVERT(INT, SESSION_CONTEXT(N'IsSuperAdmin')), 0) <> 1
BEGIN
    ;THROW 51000, 'UserRoles migration requires the approved full-visibility RLS context.', 1;
END;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.UserRoles', N'U') IS NULL
        THROW 51000, 'dbo.UserRoles does not exist.', 1;

    IF EXISTS
    (
        SELECT 1
        FROM dbo.UserRoles WITH (TABLOCKX, HOLDLOCK)
        GROUP BY TenantId, UserId
        HAVING COUNT(*) > 1
    )
        THROW 51000, 'UserRoles contains users with multiple roles; no data was changed.', 1;

    IF EXISTS
    (
        SELECT 1 FROM sys.key_constraints
        WHERE parent_object_id = OBJECT_ID(N'dbo.UserRoles')
          AND name = N'UQ_UserRoles'
          AND type = 'UQ'
    )
        ALTER TABLE dbo.UserRoles DROP CONSTRAINT UQ_UserRoles;

    ALTER TABLE dbo.UserRoles
        ADD CONSTRAINT UQ_UserRoles UNIQUE (TenantId, UserId);

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO

/* Post-migration validation (run in the same approved full-visibility context):
SELECT TenantId, UserId, COUNT(*) AS RoleCount
FROM dbo.UserRoles
GROUP BY TenantId, UserId
HAVING COUNT(*) > 1;

SELECT c.name, ic.key_ordinal
FROM sys.key_constraints k
JOIN sys.index_columns ic ON ic.object_id = k.parent_object_id AND ic.index_id = k.unique_index_id
JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
WHERE k.parent_object_id = OBJECT_ID(N'dbo.UserRoles') AND k.name = N'UQ_UserRoles'
ORDER BY ic.key_ordinal;
*/
