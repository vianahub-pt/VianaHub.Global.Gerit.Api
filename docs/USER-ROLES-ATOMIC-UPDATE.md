# UserRoles: substituição atómica de perfil

## Contrato

`PUT /v1/user-roles/user/{userId}` substitui a role de um utilizador no tenant autenticado. O corpo contém apenas `roleId`:

```json
{ "roleId": 3 }
```

Uma substituição bem-sucedida devolve `200 OK` com o `UserRoleResponse` atualizado. Um `PUT` repetido com a role atual é idempotente. Se não existir associação, a resposta é `410 Gone`; dados inválidos usam `400`, pai/role indisponível `404` e inconsistência de múltiplas associações `409`. O endpoint exige `UserRoles:Update`, além de um dos roles de rota já usados pelo módulo.

O tenant vem exclusivamente do contexto autenticado. A associação mantém `Id`, `TenantId` e `UserId`; só `RoleId` é alterado. O `POST` continua a criar a primeira associação e `DELETE` continua a removê-la. A rota e o CSV de BulkUpload agora rejeitam uma segunda role para o mesmo utilizador.

## Persistência e concorrência

O repositório substitui a role numa transação serializável. A restrição única `UQ_UserRoles(TenantId, UserId)` é a garantia final contra POST/BulkUpload concorrentes. Atualizações concorrentes serializam; uma operação de escrita concorrente pode receber conflito e ser repetida pelo cliente. Um DELETE com a role antiga não remove a role substituta.

`docs/sql/20261204_UserRoles_SingleRoleCardinality.sql` deve ser aplicado pelo processo aprovado de alterações de schema, com visibilidade RLS completa. O script bloqueia escritas durante o preflight e a troca da constraint, falha sem alterar dados se encontrar mais de uma role por utilizador e não tenta escolher nem apagar associações. O rollback restaura a constraint anterior, sem editar dados. Esta alteração não foi aplicada a qualquer ambiente por esta implementação.

## Autorização e tokens

O endpoint usa a ação existente `UserRoles:Update`. A seed de Manager não inclui o recurso UserRoles; BackOffice recebe o conjunto existente de permissões e já pode criar/eliminar associações. Não foi criada uma hierarquia de roles nem alterada a seed de grants.

**Decisão de segurança pendente antes do merge:** a rota aceita `Admin,BackOffice,Manager` e a autorização verifica apenas o role e a claim `UserRoles:Update`. Se um utilizador Manager receber essa permissão, o serviço permite alterar qualquer associação do mesmo tenant, inclusive a própria, para qualquer role ativa desse tenant; não compara o privilégio de origem e destino. A seed atual de Manager não concede UserRoles, mas não há uma regra de domínio que impeça concessões personalizadas nem uma restrição de autoalteração. A emissão/refresh do JWT incorpora a associação atual, pelo que a role/permissões novas passam a valer no próximo token emitido. É necessária uma decisão explícita sobre a política de atribuição de roles antes de declarar URP-28 aprovado; não foi inventada uma hierarquia nesta alteração.

Os JWT são stateless e as roles/permissões são capturadas na emissão. Uma alteração não revoga tokens já emitidos; estes mantêm as claims até expirarem. O `AccessTokenExpirationMinutes` configurado nos appsettings Development e Production é 60 minutos. O refresh volta a emitir claims com as associações atuais. A validade efetiva de outros ambientes depende da configuração desse ambiente.
