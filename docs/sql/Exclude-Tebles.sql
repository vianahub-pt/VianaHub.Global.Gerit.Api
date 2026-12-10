/* =========================================================
   EXCLUDE / DROP SCRIPT
   Atualizado com base no Create-Tables.sql atual.

   Ordem:
   1. Remove a Security Policy de Row-Level Security.
   2. Remove a função usada pela RLS.
   3. Remove as tabelas em ordem inversa de dependência.

   Observação:
   - Os índices, constraints, defaults e FKs são removidos
     automaticamente com suas respectivas tabelas.
   - O script foi estruturado para SQL Server 2016+.
   ========================================================= */

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRY
    BEGIN TRANSACTION;

	IF EXISTS (
	    SELECT 1
	    FROM sys.security_policies
	    WHERE name = 'TenantSecurityPolicy'
	)
	    DROP SECURITY POLICY dbo.TenantSecurityPolicy;
	
	IF OBJECT_ID('dbo.fn_TenantAccessPredicate', 'IF') IS NOT NULL
	    DROP FUNCTION dbo.fn_TenantAccessPredicate;

	IF OBJECT_ID('dbo.VisitAttachments', 'U') IS NOT NULL DROP TABLE dbo.VisitAttachments;
	IF OBJECT_ID('dbo.VisitTeamEquipment', 'U') IS NOT NULL DROP TABLE dbo.VisitTeamEquipment;
	IF OBJECT_ID('dbo.VisitTeamVehicle', 'U') IS NOT NULL DROP TABLE dbo.VisitTeamVehicle;
	IF OBJECT_ID('dbo.VisitTeamEmployee', 'U') IS NOT NULL DROP TABLE dbo.VisitTeamEmployee;
	IF OBJECT_ID('dbo.VisitTeam', 'U') IS NOT NULL DROP TABLE dbo.VisitTeam;
	IF OBJECT_ID('dbo.VisitTeamFunctions', 'U') IS NOT NULL DROP TABLE dbo.VisitTeamFunctions;
	IF OBJECT_ID('dbo.VisitAddresses', 'U') IS NOT NULL DROP TABLE dbo.VisitAddresses;
	IF OBJECT_ID('dbo.VisitContactPersons', 'U') IS NOT NULL DROP TABLE dbo.VisitContactPersons;
	IF OBJECT_ID('dbo.Visits', 'U') IS NOT NULL DROP TABLE dbo.Visits;
	
	IF OBJECT_ID('dbo.EmployeeTeam', 'U') IS NOT NULL DROP TABLE dbo.EmployeeTeam;
	IF OBJECT_ID('dbo.EmployeeFiscalData', 'U') IS NOT NULL DROP TABLE dbo.EmployeeFiscalData;
	IF OBJECT_ID('dbo.EmployeeDocuments', 'U') IS NOT NULL DROP TABLE dbo.EmployeeDocuments;
	IF OBJECT_ID('dbo.EmployeeAddresses', 'U') IS NOT NULL DROP TABLE dbo.EmployeeAddresses;
	IF OBJECT_ID('dbo.EmployeeContactPersons', 'U') IS NOT NULL DROP TABLE dbo.EmployeeContactPersons;
	IF OBJECT_ID('dbo.Employees', 'U') IS NOT NULL DROP TABLE dbo.Employees;
	
	IF OBJECT_ID('dbo.ClientFiscalData', 'U') IS NOT NULL DROP TABLE dbo.ClientFiscalData;
	IF OBJECT_ID('dbo.ClientDocuments', 'U') IS NOT NULL DROP TABLE dbo.ClientDocuments;
	IF OBJECT_ID('dbo.ClientAddresses', 'U') IS NOT NULL DROP TABLE dbo.ClientAddresses;
	IF OBJECT_ID('dbo.ClientContactPersons', 'U') IS NOT NULL DROP TABLE dbo.ClientContactPersons;
	IF OBJECT_ID('dbo.Clients', 'U') IS NOT NULL DROP TABLE dbo.Clients;
	
	IF OBJECT_ID('dbo.RefreshTokens', 'U') IS NOT NULL DROP TABLE dbo.RefreshTokens;
	IF OBJECT_ID('dbo.JwtKeys', 'U') IS NOT NULL DROP TABLE dbo.JwtKeys;
	
	IF OBJECT_ID('dbo.RolePermissions', 'U') IS NOT NULL DROP TABLE dbo.RolePermissions;
	IF OBJECT_ID('dbo.UserRoles', 'U') IS NOT NULL DROP TABLE dbo.UserRoles;
	IF OBJECT_ID('dbo.UserPreferences', 'U') IS NOT NULL DROP TABLE dbo.UserPreferences;
	IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL DROP TABLE dbo.Users;
	IF OBJECT_ID('dbo.Roles', 'U') IS NOT NULL DROP TABLE dbo.Roles;
	
	IF OBJECT_ID('dbo.Equipments', 'U') IS NOT NULL DROP TABLE dbo.Equipments;
	IF OBJECT_ID('dbo.EquipmentTypes', 'U') IS NOT NULL DROP TABLE dbo.EquipmentTypes;
	
	IF OBJECT_ID('dbo.Vehicles', 'U') IS NOT NULL DROP TABLE dbo.Vehicles;
	IF OBJECT_ID('dbo.Teams', 'U') IS NOT NULL DROP TABLE dbo.Teams;
	
	IF OBJECT_ID('dbo.Subscriptions', 'U') IS NOT NULL DROP TABLE dbo.Subscriptions;
	IF OBJECT_ID('dbo.SubscriptionPlanFileRules', 'U') IS NOT NULL DROP TABLE dbo.SubscriptionPlanFileRules;
	IF OBJECT_ID('dbo.SubscriptionPlanTranslations', 'U') IS NOT NULL DROP TABLE dbo.SubscriptionPlanTranslations;
	IF OBJECT_ID('dbo.SubscriptionPlans', 'U') IS NOT NULL DROP TABLE dbo.SubscriptionPlans;
	
	IF OBJECT_ID('dbo.StatusDefinitionTranslations', 'U') IS NOT NULL DROP TABLE dbo.StatusDefinitionTranslations;
	IF OBJECT_ID('dbo.StatusDefinitions', 'U') IS NOT NULL DROP TABLE dbo.StatusDefinitions;
	
	IF OBJECT_ID('dbo.TenantFiscalData', 'U') IS NOT NULL DROP TABLE dbo.TenantFiscalData;
	IF OBJECT_ID('dbo.TenantDocuments', 'U') IS NOT NULL DROP TABLE dbo.TenantDocuments;
	IF OBJECT_ID('dbo.TenantAddresses', 'U') IS NOT NULL DROP TABLE dbo.TenantAddresses;
	IF OBJECT_ID('dbo.TenantContactPersons', 'U') IS NOT NULL DROP TABLE dbo.TenantContactPersons;
	IF OBJECT_ID('dbo.Tenants', 'U') IS NOT NULL DROP TABLE dbo.Tenants;
	
	IF OBJECT_ID('dbo.JobDefinitions', 'U') IS NOT NULL DROP TABLE dbo.JobDefinitions;
	
	IF OBJECT_ID('dbo.StatusDomainTranslations', 'U') IS NOT NULL DROP TABLE dbo.StatusDomainTranslations;
	IF OBJECT_ID('dbo.StatusDomains', 'U') IS NOT NULL DROP TABLE dbo.StatusDomains;
	
	IF OBJECT_ID('dbo.FileTypeTranslations', 'U') IS NOT NULL DROP TABLE dbo.FileTypeTranslations;
	IF OBJECT_ID('dbo.FileTypes', 'U') IS NOT NULL DROP TABLE dbo.FileTypes;
	
	IF OBJECT_ID('dbo.DocumentTypeTranslations', 'U') IS NOT NULL DROP TABLE dbo.DocumentTypeTranslations;
	IF OBJECT_ID('dbo.DocumentTypes', 'U') IS NOT NULL DROP TABLE dbo.DocumentTypes;
	
	IF OBJECT_ID('dbo.AddressTypeTranslations', 'U') IS NOT NULL DROP TABLE dbo.AddressTypeTranslations;
	IF OBJECT_ID('dbo.AddressTypes', 'U') IS NOT NULL DROP TABLE dbo.AddressTypes;
	
	IF OBJECT_ID('dbo.AcquisitionSourceTypeTranslations', 'U') IS NOT NULL DROP TABLE dbo.AcquisitionSourceTypeTranslations;
	IF OBJECT_ID('dbo.AcquisitionSourceTypes', 'U') IS NOT NULL DROP TABLE dbo.AcquisitionSourceTypes;
	
	IF OBJECT_ID('dbo.PartyTypeTranslations', 'U') IS NOT NULL DROP TABLE dbo.PartyTypeTranslations;
	IF OBJECT_ID('dbo.PartyTypes', 'U') IS NOT NULL DROP TABLE dbo.PartyTypes;

	IF OBJECT_ID('dbo.Actions', 'U') IS NOT NULL DROP TABLE dbo.Actions;
	IF OBJECT_ID('dbo.Resources', 'U') IS NOT NULL DROP TABLE dbo.Resources;

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;
GO
