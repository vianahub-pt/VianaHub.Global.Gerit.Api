-- Migracao conservadora das acoes de autorizacao (nao executar sem preflight do destino).
-- Read so e atribuido quando o papel ja detem TODAS as leituras legadas
-- exigidas pelos endpoints desse recurso em develop. Permissoes parciais
-- permanecem para decisao funcional, sem ampliacao silenciosa.
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;

    -- A migração percorre todos os tenants; o contexto de manutenção precisa
    -- de visibilidade completa da RLS nesta ligação controlada.
    EXEC sys.sp_set_session_context @key = N'IsSuperAdmin', @value = 1;

    IF OBJECT_ID(N'dbo.AuthorizationActionMigrationGrants', N'U') IS NULL
        CREATE TABLE dbo.AuthorizationActionMigrationGrants
        (
            TenantId INT NOT NULL,
            RoleId INT NOT NULL,
            ResourceId INT NOT NULL,
            ActionId INT NOT NULL,
            CONSTRAINT PK_AuthorizationActionMigrationGrants
                PRIMARY KEY (TenantId, RoleId, ResourceId, ActionId)
        );
    IF OBJECT_ID(N'dbo.AuthorizationActionMigrationActions', N'U') IS NULL
        CREATE TABLE dbo.AuthorizationActionMigrationActions (Id INT NOT NULL PRIMARY KEY);
    IF OBJECT_ID(N'dbo.AuthorizationActionMigrationResources', N'U') IS NULL
        CREATE TABLE dbo.AuthorizationActionMigrationResources (Id INT NOT NULL PRIMARY KEY);

    DECLARE @LegacyReads TABLE (ResourceName NVARCHAR(100), ActionName NVARCHAR(50),
        PRIMARY KEY (ResourceName, ActionName));
    INSERT INTO @LegacyReads (ResourceName, ActionName) VALUES
    (N'AcquisitionSourceTypes', N'GetAll'),
    (N'AcquisitionSourceTypes', N'GetBy'),
    (N'AcquisitionSourceTypes', N'GetPaged'),
    (N'Actions', N'GetAll'),
    (N'Actions', N'GetBy'),
    (N'Actions', N'GetPaged'),
    (N'AddressTypes', N'GetAll'),
    (N'AddressTypes', N'GetBy'),
    (N'AddressTypes', N'GetPaged'),
    (N'ClientAddresses', N'GetAll'),
    (N'ClientAddresses', N'GetBy'),
    (N'ClientAddresses', N'GetPaged'),
    (N'ClientContactPersons', N'GetAll'),
    (N'ClientContactPersons', N'GetBy'),
    (N'ClientContactPersons', N'GetPaged'),
    (N'ClientDocuments', N'GetAll'),
    (N'ClientDocuments', N'GetBy'),
    (N'ClientDocuments', N'GetPaged'),
    (N'ClientFiscalData', N'GetAll'),
    (N'ClientFiscalData', N'GetBy'),
    (N'ClientFiscalData', N'GetPaged'),
    (N'Clients', N'GetAll'),
    (N'Clients', N'GetBy'),
    (N'Clients', N'GetPaged'),
    (N'DocumentTypes', N'GetAll'),
    (N'DocumentTypes', N'GetBy'),
    (N'DocumentTypes', N'GetPaged'),
    (N'EmployeeAddresses', N'GetAll'),
    (N'EmployeeAddresses', N'GetBy'),
    (N'EmployeeAddresses', N'GetPaged'),
    (N'EmployeeContactPersons', N'GetAll'),
    (N'EmployeeContactPersons', N'GetBy'),
    (N'EmployeeContactPersons', N'GetPaged'),
    (N'EmployeeFiscalData', N'GetAll'),
    (N'EmployeeFiscalData', N'GetBy'),
    (N'EmployeeFiscalData', N'GetPaged'),
    (N'Employees', N'GetAll'),
    (N'Employees', N'GetBy'),
    (N'Employees', N'GetPaged'),
    (N'EmployeeTeam', N'GetAll'),
    (N'EmployeeTeam', N'GetBy'),
    (N'EmployeeTeam', N'GetPaged'),
    (N'Equipments', N'GetAll'),
    (N'Equipments', N'GetBy'),
    (N'Equipments', N'GetPaged'),
    (N'EquipmentTypes', N'GetAll'),
    (N'EquipmentTypes', N'GetBy'),
    (N'EquipmentTypes', N'GetPaged'),
    (N'FileTypes', N'GetAll'),
    (N'FileTypes', N'GetBy'),
    (N'FileTypes', N'GetPaged'),
    (N'JobDefinitions', N'GetBy'),
    (N'JobDefinitions', N'GetPaged'),
    (N'JwtKeys', N'GetActive'),
    (N'JwtKeys', N'GetBy'),
    (N'PartyTypes', N'GetAll'),
    (N'PartyTypes', N'GetBy'),
    (N'PartyTypes', N'GetPaged'),
    (N'Plans', N'GetAll'),
    (N'Plans', N'GetBy'),
    (N'Plans', N'GetPaged'),
    (N'Resources', N'GetAll'),
    (N'Resources', N'GetBy'),
    (N'Resources', N'GetPaged'),
    (N'RolePermissions', N'GetAll'),
    (N'RolePermissions', N'GetBy'),
    (N'Roles', N'GetAll'),
    (N'Roles', N'GetBy'),
    (N'Roles', N'GetPaged'),
    (N'StatusDefinitions', N'GetAll'),
    (N'StatusDefinitions', N'GetBy'),
    (N'StatusDefinitions', N'GetPaged'),
    (N'StatusDomains', N'GetAll'),
    (N'StatusDomains', N'GetBy'),
    (N'StatusDomains', N'GetPaged'),
    (N'Subscriptions', N'GetActivate'),
    (N'Subscriptions', N'GetAll'),
    (N'Subscriptions', N'GetBy'),
    (N'Subscriptions', N'GetExpiring'),
    (N'Subscriptions', N'GetPaged'),
    (N'Teams', N'GetAll'),
    (N'Teams', N'GetBy'),
    (N'Teams', N'GetPaged'),
    (N'TenantAddress', N'GetAll'),
    (N'TenantAddress', N'GetBy'),
    (N'TenantAddress', N'GetPaged'),
    (N'TenantContactPersons', N'GetAll'),
    (N'TenantContactPersons', N'GetBy'),
    (N'TenantContactPersons', N'GetPaged'),
    (N'TenantFiscalData', N'GetAll'),
    (N'TenantFiscalData', N'GetBy'),
    (N'TenantFiscalData', N'GetPaged'),
    (N'Tenants', N'GetAll'),
    (N'Tenants', N'GetBy'),
    (N'Tenants', N'GetPaged'),
    (N'UserPreferences', N'GetAll'),
    (N'UserPreferences', N'GetBy'),
    (N'UserPreferences', N'GetPaged'),
    (N'UserRoles', N'GetAll'),
    (N'UserRoles', N'GetBy'),
    (N'Users', N'GetAll'),
    (N'Users', N'GetBy'),
    (N'Users', N'GetPaged'),
    (N'Vehicles', N'GetAll'),
    (N'Vehicles', N'GetBy'),
    (N'Vehicles', N'GetPaged'),
    (N'VisitAddresses', N'GetAll'),
    (N'VisitAddresses', N'GetBy'),
    (N'VisitAddresses', N'GetPaged'),
    (N'VisitAttachments', N'GetAll'),
    (N'VisitAttachments', N'GetBy'),
    (N'VisitAttachments', N'GetPaged'),
    (N'VisitContactPersons', N'GetAll'),
    (N'VisitContactPersons', N'GetBy'),
    (N'VisitContactPersons', N'GetPaged'),
    (N'Visits', N'GetAll'),
    (N'Visits', N'GetBy'),
    (N'Visits', N'GetPaged'),
    (N'VisitTeamEmployees', N'GetActive'),
    (N'VisitTeamEmployees', N'GetAll'),
    (N'VisitTeamEmployees', N'GetBy'),
    (N'VisitTeamEmployees', N'GetPaged'),
    (N'VisitTeamEquipments', N'GetAll'),
    (N'VisitTeamEquipments', N'GetBy'),
    (N'VisitTeamEquipments', N'GetPaged'),
    (N'VisitTeamFunctions', N'GetAll'),
    (N'VisitTeamFunctions', N'GetBy'),
    (N'VisitTeamFunctions', N'GetPaged'),
    (N'VisitTeams', N'GetAll'),
    (N'VisitTeams', N'GetBy'),
    (N'VisitTeams', N'GetPaged'),
    (N'VisitTeamVehicles', N'GetAll'),
    (N'VisitTeamVehicles', N'GetBy'),
    (N'VisitTeamVehicles', N'GetPaged');

    DECLARE @LegacyImports TABLE (ResourceName NVARCHAR(100) PRIMARY KEY);
    INSERT INTO @LegacyImports (ResourceName) VALUES
    (N'AcquisitionSourceTypes'),
    (N'Actions'),
    (N'AddressTypes'),
    (N'ClientAddresses'),
    (N'ClientContactPersons'),
    (N'ClientDocuments'),
    (N'ClientFiscalData'),
    (N'Clients'),
    (N'EmployeeAddresses'),
    (N'EmployeeContactPersons'),
    (N'EmployeeFiscalData'),
    (N'EmployeeTeam'),
    (N'Employees'),
    (N'EquipmentTypes'),
    (N'Equipments'),
    (N'FileTypes'),
    (N'Plans'),
    (N'Resources'),
    (N'RolePermissions'),
    (N'Roles'),
    (N'Subscriptions'),
    (N'Teams'),
    (N'Tenants'),
    (N'UserRoles'),
    (N'Users'),
    (N'Vehicles'),
    (N'VisitAddresses'),
    (N'VisitContactPersons'),
    (N'VisitTeamEmployees'),
    (N'VisitTeamEquipments'),
    (N'VisitTeamFunctions'),
    (N'VisitTeamVehicles'),
    (N'VisitTeams'),
    (N'Visits');

    IF NOT EXISTS (SELECT 1 FROM dbo.Actions WHERE Name = N'Read' AND IsActive = 1 AND IsDeleted = 0)
        INSERT INTO dbo.Actions (Name, Description, IsActive, IsDeleted, CreatedBy, CreatedAt)
        OUTPUT inserted.Id INTO dbo.AuthorizationActionMigrationActions (Id)
        VALUES (N'Read', N'Consultar dados', 1, 0, 1, SYSUTCDATETIME());
    IF NOT EXISTS (SELECT 1 FROM dbo.Actions WHERE Name = N'Import' AND IsActive = 1 AND IsDeleted = 0)
        INSERT INTO dbo.Actions (Name, Description, IsActive, IsDeleted, CreatedBy, CreatedAt)
        OUTPUT inserted.Id INTO dbo.AuthorizationActionMigrationActions (Id)
        VALUES (N'Import', N'Importar dados', 1, 0, 1, SYSUTCDATETIME());

    IF (SELECT COUNT(*) FROM dbo.Actions WHERE Name = N'Read' AND IsActive = 1 AND IsDeleted = 0) <> 1
        THROW 51001, 'Read action is missing or ambiguous.', 1;
    IF (SELECT COUNT(*) FROM dbo.Actions WHERE Name = N'Import' AND IsActive = 1 AND IsDeleted = 0) <> 1
        THROW 51002, 'Import action is missing or ambiguous.', 1;

    DECLARE @ReadId INT = (SELECT Id FROM dbo.Actions WHERE Name = N'Read' AND IsActive = 1 AND IsDeleted = 0);
    DECLARE @ImportId INT = (SELECT Id FROM dbo.Actions WHERE Name = N'Import' AND IsActive = 1 AND IsDeleted = 0);

    -- Recursos dedicados preservam a granularidade das permissoes legadas.
    DECLARE @ScopedResources TABLE (Name NVARCHAR(100) PRIMARY KEY, Description NVARCHAR(500));
    INSERT INTO @ScopedResources (Name, Description) VALUES
        (N'DocumentTypeTranslations', N'Traducoes dos tipos de documentos.'),
        (N'PartyTypeTranslations', N'Traducoes dos tipos de partes.'),
        (N'StatusDefinitionTranslations', N'Traducoes das definicoes de status.'),
        (N'StatusDomainTranslations', N'Traducoes dos dominios de status.'),
        (N'TenantContactPersonPrimary', N'Contacto principal do tenant.'),
        (N'VisitAttachmentPrimary', N'Anexo principal da visita.');

    INSERT INTO dbo.Resources (Name, Description, IsActive, IsDeleted, CreatedBy, CreatedAt)
    OUTPUT inserted.Id INTO dbo.AuthorizationActionMigrationResources (Id)
    SELECT s.Name, s.Description, 1, 0, 1, SYSUTCDATETIME()
    FROM @ScopedResources s
    WHERE NOT EXISTS
    (
        SELECT 1 FROM dbo.Resources r WHERE r.Name = s.Name AND r.IsDeleted = 0
    );

    IF EXISTS
    (
        SELECT 1 FROM @ScopedResources s
        WHERE (SELECT COUNT(*) FROM dbo.Resources r
               WHERE r.Name = s.Name AND r.IsActive = 1 AND r.IsDeleted = 0) <> 1
    )
        THROW 51004, 'Scoped authorization resource is missing or ambiguous.', 1;

    DECLARE @ScopedLegacy TABLE
    (
        OldResource NVARCHAR(100), OldAction NVARCHAR(50),
        NewResource NVARCHAR(100), NewAction NVARCHAR(50),
        PRIMARY KEY (OldResource, OldAction)
    );
    INSERT INTO @ScopedLegacy (OldResource, OldAction, NewResource, NewAction) VALUES
        (N'DocumentTypes', N'CreateTranslation', N'DocumentTypeTranslations', N'Create'),
        (N'DocumentTypes', N'UpdateTranslation', N'DocumentTypeTranslations', N'Update'),
        (N'DocumentTypes', N'DeleteTranslation', N'DocumentTypeTranslations', N'Delete'),
        (N'PartyTypes', N'CreateTranslation', N'PartyTypeTranslations', N'Create'),
        (N'PartyTypes', N'UpdateTranslation', N'PartyTypeTranslations', N'Update'),
        (N'PartyTypes', N'DeleteTranslation', N'PartyTypeTranslations', N'Delete'),
        (N'StatusDefinitions', N'CreateTranslation', N'StatusDefinitionTranslations', N'Create'),
        (N'StatusDefinitions', N'UpdateTranslation', N'StatusDefinitionTranslations', N'Update'),
        (N'StatusDefinitions', N'DeleteTranslation', N'StatusDefinitionTranslations', N'Delete'),
        (N'StatusDomains', N'CreateTranslation', N'StatusDomainTranslations', N'Create'),
        (N'StatusDomains', N'UpdateTranslation', N'StatusDomainTranslations', N'Update'),
        (N'StatusDomains', N'DeleteTranslation', N'StatusDomainTranslations', N'Delete'),
        (N'TenantContactPersons', N'GetPrimary', N'TenantContactPersonPrimary', N'Read'),
        (N'TenantContactPersons', N'SetAsPrimary', N'TenantContactPersonPrimary', N'Update'),
        (N'VisitAttachments', N'SetPrimary', N'VisitAttachmentPrimary', N'Update');

    INSERT INTO dbo.RolePermissions (TenantId, RoleId, ResourceId, ActionId)
    OUTPUT inserted.TenantId, inserted.RoleId, inserted.ResourceId, inserted.ActionId
        INTO dbo.AuthorizationActionMigrationGrants (TenantId, RoleId, ResourceId, ActionId)
    SELECT DISTINCT rp.TenantId, rp.RoleId, newR.Id, newA.Id
    FROM dbo.RolePermissions rp
    JOIN dbo.Resources oldR ON oldR.Id = rp.ResourceId AND oldR.IsActive = 1 AND oldR.IsDeleted = 0
    JOIN dbo.Actions oldA ON oldA.Id = rp.ActionId AND oldA.IsActive = 1 AND oldA.IsDeleted = 0
    JOIN @ScopedLegacy mapping ON mapping.OldResource = oldR.Name AND mapping.OldAction = oldA.Name
    JOIN dbo.Resources newR ON newR.Name = mapping.NewResource AND newR.IsActive = 1 AND newR.IsDeleted = 0
    JOIN dbo.Actions newA ON newA.Name = mapping.NewAction AND newA.IsActive = 1 AND newA.IsDeleted = 0
    WHERE NOT EXISTS
    (
        SELECT 1 FROM dbo.RolePermissions existing WITH (UPDLOCK, HOLDLOCK)
        WHERE existing.TenantId = rp.TenantId AND existing.RoleId = rp.RoleId
          AND existing.ResourceId = newR.Id AND existing.ActionId = newA.Id
    );

    ;WITH EligibleRead AS
    (
        SELECT DISTINCT rp.TenantId, rp.RoleId, rp.ResourceId
        FROM dbo.RolePermissions rp
        JOIN dbo.Resources r ON r.Id = rp.ResourceId AND r.IsActive = 1 AND r.IsDeleted = 0
        WHERE EXISTS (SELECT 1 FROM @LegacyReads lr WHERE lr.ResourceName = r.Name)
          AND NOT EXISTS
          (
              SELECT 1 FROM @LegacyReads lr
              WHERE lr.ResourceName = r.Name
                AND NOT EXISTS
                (
                    SELECT 1 FROM dbo.RolePermissions oldRp
                    JOIN dbo.Actions oldA ON oldA.Id = oldRp.ActionId
                    WHERE oldRp.TenantId = rp.TenantId
                      AND oldRp.RoleId = rp.RoleId
                      AND oldRp.ResourceId = rp.ResourceId
                      AND oldA.Name = lr.ActionName
                      AND oldA.IsActive = 1 AND oldA.IsDeleted = 0
                )
          )
    )
    INSERT INTO dbo.RolePermissions (TenantId, RoleId, ResourceId, ActionId)
    OUTPUT inserted.TenantId, inserted.RoleId, inserted.ResourceId, inserted.ActionId
        INTO dbo.AuthorizationActionMigrationGrants (TenantId, RoleId, ResourceId, ActionId)
    SELECT e.TenantId, e.RoleId, e.ResourceId, @ReadId
    FROM EligibleRead e
    WHERE NOT EXISTS
    (
        SELECT 1 FROM dbo.RolePermissions existing WITH (UPDLOCK, HOLDLOCK)
        WHERE existing.TenantId = e.TenantId AND existing.RoleId = e.RoleId
          AND existing.ResourceId = e.ResourceId AND existing.ActionId = @ReadId
    );

    INSERT INTO dbo.RolePermissions (TenantId, RoleId, ResourceId, ActionId)
    OUTPUT inserted.TenantId, inserted.RoleId, inserted.ResourceId, inserted.ActionId
        INTO dbo.AuthorizationActionMigrationGrants (TenantId, RoleId, ResourceId, ActionId)
    SELECT DISTINCT rp.TenantId, rp.RoleId, rp.ResourceId, @ImportId
    FROM dbo.RolePermissions rp
    JOIN dbo.Resources r ON r.Id = rp.ResourceId AND r.IsActive = 1 AND r.IsDeleted = 0
    JOIN @LegacyImports li ON li.ResourceName = r.Name
    JOIN dbo.Actions oldA ON oldA.Id = rp.ActionId AND oldA.Name = N'BulkUpload'
        AND oldA.IsActive = 1 AND oldA.IsDeleted = 0
    WHERE NOT EXISTS
    (
        SELECT 1 FROM dbo.RolePermissions existing WITH (UPDLOCK, HOLDLOCK)
        WHERE existing.TenantId = rp.TenantId AND existing.RoleId = rp.RoleId
          AND existing.ResourceId = rp.ResourceId AND existing.ActionId = @ImportId
    );

    -- Devolve os grants de leitura parciais que exigem decisao funcional.
    SELECT DISTINCT rp.TenantId, rp.RoleId, r.Name AS ResourceName
    FROM dbo.RolePermissions rp
    JOIN dbo.Resources r ON r.Id = rp.ResourceId
    WHERE EXISTS (SELECT 1 FROM @LegacyReads lr WHERE lr.ResourceName = r.Name)
      AND EXISTS
      (
          SELECT 1 FROM @LegacyReads lr
          JOIN dbo.Actions a ON a.Name = lr.ActionName AND a.IsActive = 1 AND a.IsDeleted = 0
          JOIN dbo.RolePermissions oldRp ON oldRp.ActionId = a.Id
              AND oldRp.TenantId = rp.TenantId AND oldRp.RoleId = rp.RoleId
              AND oldRp.ResourceId = rp.ResourceId
          WHERE lr.ResourceName = r.Name
      )
      AND NOT EXISTS
      (
          SELECT 1 FROM dbo.RolePermissions readRp
          WHERE readRp.TenantId = rp.TenantId AND readRp.RoleId = rp.RoleId
            AND readRp.ResourceId = rp.ResourceId AND readRp.ActionId = @ReadId
      )
    ORDER BY rp.TenantId, rp.RoleId, r.Name;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
