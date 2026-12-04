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

## Política de autorização UserRoles

A matriz aprovada é aplicada por `UserRoleAuthorizationPolicy` usando o nome persistido da role; IDs numéricos não representam hierarquia. `Admin` pode atribuir as quatro roles conhecidas. `BackOffice` pode atribuir `Manager` e `Operator`; `Manager` pode atribuir `Operator`; `Operator` não pode gerir associações. Em todos os casos continuam obrigatórios o filtro de rota e o grant específico de recurso/ação. Não foram alteradas seeds de permissões.

Nenhum operador pode alterar ou remover a sua própria associação, incluindo `Admin`. Operadores não Admin não podem gerir alvos com role igual ou superior à sua. A role atual do alvo e a role de destino são avaliadas em conjunto. Roles personalizadas ou desconhecidas não recebem posição ou privilégios por inferência e a operação é recusada.

Antes de cada mutação, o repositório confirma no banco o utilizador ativo do operador, a sua única associação ativa a uma role conhecida e o grant atual para `UserRoles` e a ação exata (`Create`, `Update`, `Delete` ou `BulkUpload`). Assim, claims antigas do JWT não concedem capacidade de mutação que já não exista no estado persistido. O JWT continua stateless: claims já emitidas podem permanecer válidas até expirarem para outros filtros; este controlo é específico das mutações UserRoles.

As verificações de operador, alvos, roles, grants, cardinalidade e proteção administrativa ocorrem na transação serializável que contém a escrita. Um tenant não pode ficar sem um administrador efetivo por uma mutação UserRoles: é contado como efetivo um utilizador ativo e não eliminado, associado a uma role `Admin` ativa e não eliminada no mesmo tenant. BulkUpload valida todas as linhas dentro de uma única operação e não persiste parcialmente. Rejeições da política devolvem `403` com a mensagem localizada genérica existente.

Esta garantia está limitada às rotas de mutação UserRoles. Os fluxos existentes de lifecycle de `Users` e `Roles` podem desativar/eliminar um utilizador ou a role `Admin` fora deste módulo; não foram alterados neste PR. Portanto, a proteção global do último administrador através de todas as capabilities não é afirmada. A criação/bootstrap inicial de tenants por scripts internos permanece fora das rotas públicas UserRoles.

## Tokens

Os JWT são stateless e roles/permissões incorporadas no token não são revogadas retroativamente. O `AccessTokenExpirationMinutes` configurado nos appsettings Development e Production é 60 minutos. O refresh volta a emitir claims com as associações atuais. As operações de escrita UserRoles consultam o estado persistido atual e, por isso, não confiam em grants de mutação obsoletos do token.
