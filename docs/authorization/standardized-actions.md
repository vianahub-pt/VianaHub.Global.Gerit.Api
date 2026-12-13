# Modelo padronizado de autorizacao

Base: API branch `feature/001-padronizar-acoes-permissoes-autorizacao`, HEAD inicial `eaa4d2733184ccea30d9867c0d0c4579800ca578` mais alteracoes locais desta tarefa. A matriz representa as acoes exigidas por `CustomAuthorize` no codigo atual; uma celula vazia nao autoriza a acao.

## Resource x Action

| Resource | Read | Create | Update | Delete | Activate | Deactivate | Archive | Restore | Execute | Cancel | Renew | Approve | Reject | Revoke | Import | Export | |---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| AcquisitionSourceTypes | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| Actions | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| AddressTypes | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| ClientAddresses | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| ClientContactPersons | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| ClientDocuments | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| ClientFiscalData | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| Clients | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| DocumentTypes | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — |
| DocumentTypeTranslations | — | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — | — | — |
| EmployeeAddresses | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| EmployeeContactPersons | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| EmployeeFiscalData | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| Employees | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| EmployeeTeam | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| Equipments | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| EquipmentTypes | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| FileTypes | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| JobDefinitions | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | ✓ | — | — | — | — | — | — | — |
| JwtKeys | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — | — | ✓ | — | — |
| PartyTypes | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — |
| PartyTypeTranslations | — | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — | — | — |
| Plans | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| RefreshTokens | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Resources | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| RolePermissions | ✓ | ✓ | — | ✓ | — | — | — | — | — | — | — | — | — | — | ✓ | — |
| Roles | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| StatusDefinitions | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — |
| StatusDefinitionTranslations | — | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — | — | — |
| StatusDomains | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — |
| StatusDomainTranslations | — | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — | — | — |
| SubscriptionPlanFileRules | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| Subscriptions | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | ✓ | ✓ | — | — | — | ✓ | — |
| Teams | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| TenantAddress | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — |
| TenantContactPersonPrimary | ✓ | — | ✓ | — | — | — | — | — | — | — | — | — | — | — | — | — |
| TenantContactPersons | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — |
| TenantDocuments | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — | — |
| TenantFiscalData | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — |
| Tenants | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| UserPreferences | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — |
| UserRoles | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — | ✓ | — |
| Users | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| Vehicles | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| VisitAddresses | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| VisitAttachmentPrimary | — | — | ✓ | — | — | — | — | — | — | — | — | — | — | — | — | — |
| VisitAttachments | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — | — |
| VisitContactPersons | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| Visits | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| VisitTeamEmployees | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| VisitTeamEquipments | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| VisitTeamFunctions | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| VisitTeams | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |
| VisitTeamVehicles | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | ✓ | — |

Os recursos `SubscriptionPlanFileRules`, `TenantDocuments` e `RefreshTokens` constam do seed mas nao tem endpoint com `CustomAuthorize` nesta branch. `Plans`, `TenantAddress` e `VisitTeamEmployees` corrigem divergencias entre nomes do seed e nomes exigidos pelos endpoints. Recursos historicos com nomes divergentes exigem auditoria de grants; nao recebem migracao automatica.

## Correspondencia legada

| Anterior | Nova | Regra de migracao |
|---|---|---|
| GetAll, GetBy, GetPaged, GetActive, GetActivate, GetExpiring | Read | So quando o mesmo TenantId, RoleId e ResourceId ja detem todas as leituras anteriormente exigidas por esse recurso. Grants parciais exigem decisao funcional. |
| BulkUpload | Import | So para o mesmo TenantId, RoleId e ResourceId com BulkUpload anterior. |
| GetPrimary | Read | Grant anterior copiado somente para `TenantContactPersonPrimary`. |
| CreateTranslation | Create | Recurso de traducoes dedicado: o grant anterior e copiado apenas para Create nesse novo recurso. |
| UpdateTranslation, SetAsPrimary, SetPrimary | Update | Recursos de traducao ou principal dedicados: cada grant anterior e copiado apenas para Update no novo recurso. |
| DeleteTranslation | Delete | Recurso de traducoes dedicado: o grant anterior e copiado apenas para Delete nesse novo recurso. |

A migracao transacional esta em `docs/sql/Migrate-Authorization-Actions.sql`; o rollback dirigido pelo ledger esta em `docs/sql/Migrate-Authorization-Actions.rollback.sql`. Nenhum deles foi executado. O script mantem grants legados durante a janela de compatibilidade e nao atribui Read a papeis com leituras parciais.

Na emissao do JWT, `AuthAppService` agrega apenas UserRoles de papeis ativos do tenant e RolePermissions cujos Resources e Actions tambem estejam ativos e nao eliminados. O filtro dos endpoints exige papel e par exato Resource/Action no claim; nao interpreta grants legados como grants novos.

## Compatibilidade e publicacao QA/HML

1. Inventariar grants por tenant, papel e recurso no destino validado. Resolver explicitamente leituras parciais e nomes de recursos divergentes. Validar o resultado com token novo e expiracao dos tokens anteriores.
2. Executar a migracao sob preflight e transacao; confirmar ledger, contagens e grants, mantendo as acoes legadas. Nao executar o seed de demonstracao nem o antigo script de permissao global.
3. Publicar a Web com guards, menus e jornadas ajustados a Read/Import e aos recursos dedicados, apos os gates independentes e smoke canonico. Durante a janela de compatibilidade, a API antiga continua a verificar os grants legados que a migracao preserva. Certificar respostas 200 e 403 por recurso/role nos fluxos afetados.
4. Publicar a API que exige as novas acoes e recursos. Confirmar tokens emitidos apos a migracao e repetir os fluxos Web afetados sobre a versao servida.
5. Retirar acoes/grants legados apenas numa etapa posterior, apos migracao Web, expirar tokens antigos e aprovar os casos parciais. O rollback da migracao exige verificar que os grants do ledger nao foram reatribuidos intencionalmente.

## Impacto Web identificado

Inventario de 52 ficheiros do checkout Web atual: literais legados em componentes, guards, contratos, testes e jornadas Playwright, mais a infraestrutura de claims e o menu a rever. Este levantamento nao modifica o checkout Web nem substitui os quality gates desse repositorio.

- `domains/operations/actions/action-form-page.tsx`
- `domains/operations/actions/actions-page.tsx`
- `domains/operations/clients/clients-create.tsx`
- `domains/operations/clients/clients-details.tsx`
- `domains/operations/clients/clients-page.tsx`
- `domains/operations/clients/clients-v1-addresses.tsx`
- `domains/operations/clients/clients-v1-contacts.tsx`
- `domains/operations/clients/clients-v1.tsx`
- `domains/operations/equipment-types/equipment-type-form-page.tsx`
- `domains/operations/equipment-types/equipment-types-page.tsx`
- `domains/operations/equipments/equipment-form-page.tsx`
- `domains/operations/equipments/equipments-page.tsx`
- `domains/operations/parameterization/parameterization-page.tsx`
- `domains/operations/permissions/permissions-page.tsx`
- `domains/operations/resources/resource-form-page.tsx`
- `domains/operations/resources/resources-page.tsx`
- `domains/operations/roles/roles-contract.ts`
- `domains/operations/roles/roles-page.tsx`
- `domains/operations/teams/team-form-page.tsx`
- `domains/operations/teams/teams-page.tsx`
- `domains/operations/users/user-form-page.tsx`
- `domains/operations/users/users-page.tsx`
- `domains/operations/vehicles/vehicles-page.tsx`
- `domains/workspace/workspace-menu-config.ts`
- `platform/access-control/use-access-control.ts`
- `platform/auth/auth-context.tsx`
- `platform/auth/permission-claims.ts`
- `scripts/e2e/preflight.mjs`
- `scripts/e2e/resources-cleanup.d.mts`
- `scripts/e2e/resources-cleanup.mjs`
- `tests/actions/action-contract.test.mjs`
- `tests/actions/roles-contract.test.mjs`
- `tests/clients/client-address-classification.test.mjs`
- `tests/clients/client-contact-person-classification.test.mjs`
- `tests/clients/client-permissions.test.mjs`
- `tests/clients/client-ui-contract.test.mjs`
- `tests/e2e/client-address-crud-journey.spec.ts`
- `tests/e2e/client-contact-person-journey.spec.ts`
- `tests/e2e/clients-journey.spec.ts`
- `tests/e2e/equipment-types-journey.spec.ts`
- `tests/e2e/equipments-journey.spec.ts`
- `tests/e2e/helpers/permission-claims.ts`
- `tests/e2e/hub-image-journey.spec.ts`
- `tests/e2e/resources-journey.spec.ts`
- `tests/e2e/teams-form-mocked-journey.spec.ts`
- `tests/equipments/equipments-contract.test.mjs`
- `tests/resources/resource-contract.test.mjs`
- `tests/resources/resource-ui-contract.test.mjs`
- `tests/resources/resources-cleanup.test.mjs`
- `tests/shared/parameterization.test.mjs`
- `tests/teams/teams-ui-contract.test.mjs`
- `tests/users/user-permissions-contract.test.mjs`

## Testes API e SQL

`dotnet test VianaHub.Global.Gerit.sln --configuration Release --no-build` com `GERIT_RLS_TEST_CONNECTIONSTRING` removida do processo: 1842 aprovados, 0 falhas, 79 ignorados (TRX `tests/VianaHub.Global.Gerit.Tests/TestResults/authorization-246-final.trx`). Motivos de skip no TRX: 62 integracoes SQL genericas, 7 SQL/RLS, 4 Client root SQL, 4 SQL Server e 2 EmployeeDocuments SQL; todas exigem o opt-in `GERIT_RLS_TEST_CONNECTIONSTRING`. Os skips nao sao evidencia relacional. A primeira tentativa da tarefa anterior recebeu uma variavel SQL herdada. A inspecao local da configuracao, sem revelar o valor nem abrir ligacao, confirmou InitialCatalog `geritdb`, diferente de `tgerit`; a execucao foi interrompida apos um fixture rejeitar o catalogo. Outros testes SQL podem ter iniciado em paralelo: nao existe prova suficiente para afirmar ausencia de efeitos na base. A verificacao de eventuais efeitos exige auditoria no ambiente autorizado pelo responsavel pelo catalogo; esta tarefa nao voltou a ligar a essa base. Antes de qualquer execucao relacional, validar o servidor, InitialCatalog, DB_NAME(), fixtures e ownership segundo AGENTS.md.
