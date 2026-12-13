-- Auditoria de migracao das permissoes de leitura e importacao.
-- Este ficheiro e apenas de leitura. A atribuicao de Read e Import exige
-- revisao por recurso, papel e tenant: GetAll/GetBy/GetPaged nao sao
-- equivalentes entre si e a sua uniao alarga o acesso anterior.
-- Nao executar uma carga global de RolePermissions.

SELECT
    rp.TenantId,
    rp.RoleId,
    r.Name AS ResourceName,
    a.Name AS LegacyAction,
    CASE
        WHEN a.Name IN (N'GetAll', N'GetBy', N'GetPaged', N'GetActive', N'GetActivate', N'GetExpiring', N'GetPrimary') THEN N'Read'
        WHEN a.Name = N'BulkUpload' THEN N'Import'
    END AS ProposedAction
FROM dbo.RolePermissions AS rp
JOIN dbo.Resources AS r ON r.Id = rp.ResourceId
JOIN dbo.Actions AS a ON a.Id = rp.ActionId
WHERE a.Name IN (N'GetAll', N'GetBy', N'GetPaged', N'GetActive', N'GetActivate', N'GetExpiring', N'GetPrimary', N'BulkUpload')
ORDER BY rp.TenantId, rp.RoleId, r.Name, a.Name;
