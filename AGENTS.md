# Gerit API — Backend

Aplicar integralmente a [governança comum](docs/governance/workspace/AGENTS.md) e o [Playbook Gerit](docs/governance/workspace/GERIT_PLAYBOOK.md), inclusive em checkouts isolados. No workspace unificado, conferir a cópia operacional e a fonte canônica no Web. Se uma instrução obrigatória estiver ausente, identificar a lacuna e impedir apenas a operação dependente. A portabilidade documental não autoriza execução Cloud. Este documento contém somente as particularidades do API. A baseline de stack/persistência abaixo descreve o código existente. Confirmar versões e dependências no código vigente. Uma migração de provider expressamente autorizada deve preservar contratos, segurança e invariantes, sem assumir que a baseline SQL Server já foi substituída.

API backend da Gerit, construída com **.NET 10**, seguindo **Arquitetura Hexagonal**, **DDD**, **SOLID** e **Clean Architecture**.

## Projeto

- **Solution**: `VianaHub.Global.Gerit.sln` — nove projetos, incluindo API, camadas da aplicação e infraestrutura, testes e ferramenta de auditoria; os projetos da solution usam `net10.0`.
- **Arquitetura**: DDD + Clean Architecture + Hexagonal, SaaS multi-tenant.
- **Tecnologias confirmadas nos projetos**: ASP.NET Core 10; EF Core e provider SQL Server **10.0.15**; Mapperly **4.3.1**; FluentValidation; Serilog; Hangfire; JWT RS256 com chaves por tenant; OpenTelemetry.
- **Testes**: xUnit, Moq, NBuilder e coverlet; EF Core InMemory é utilizado onde declarado pelo projeto de testes.

## Estrutura da solution

| Projeto | Responsabilidade |
|---|---|
| `src/*.Api` | Minimal API endpoints (`[EndpointMapper]` + `MapEndpointsFromAssembly()`), Swagger e middleware |
| `src/*.Application` | Orquestração de casos de uso, DTOs e mappers Mapperly |
| `src/*.Domain` | Entidades, serviços de domínio, validadores e interfaces; rich domain model |
| `src/*.Infra.Data` | EF Core DbContext, SQL Server, mappings, repositórios e interceptors de tenant |
| `src/*.Infra.IoC` | `DependencyInjection.cs`, registo central da infraestrutura |
| `src/*.Infra.Integration` | Integrações externas |
| `src/*.Infra.Job` | Jobs Hangfire e hosted services |
| `tests/*.Tests` | Testes xUnit |
| `tools/EmployeeDocumentsAudit` | Ferramenta auxiliar de auditoria |

## Integração e gates específicos

- Workflows versionados em `.github/workflows/`: CI, CodeQL, auditoria da base e publicação.
- GitHub Project multi-repositório: https://github.com/users/vianahub-pt/projects/4 (utilização conforme governança comum).
- Gates .NET aplicáveis ao impacto: build Release, xUnit, unitários, integração, contratos HTTP, testes relacionais, format/analyzers e análise de dependências/segurança. Verificar Build, Tests, Code Quality, CodeQL e checks obrigatórios aplicáveis ao SHA de PR.


## Comandos de validação

```powershell
dotnet build VianaHub.Global.Gerit.sln --configuration Release
dotnet test VianaHub.Global.Gerit.sln --configuration Release
git diff --check
```

Executar testes focados quando forem suficientes para o escopo. Antes de executar testes que possam usar SQL, inspecionar os casos e fixtures selecionados e confirmar o isolamento. Nunca usar QA ou uma base operacional inadvertidamente.

## Convenções de endpoints

- Ficheiro: `{Entidade}Endpoint.cs` (singular). Classe: `{Entidade}Endpoint` (singular).
- Método: `Map{Entidade}Endpoints` (plural), anotado com `[EndpointMapper]`.
- Auto-descoberta via `MapEndpointsFromAssembly()` em `Program.cs`.
- Endpoints agrupados em `Endpoints/{Billing,Identity,Business,Job}/`.
- Política de autorização: `BackOffice` para endpoints que exigem utilizador autenticado, sem substituir grants específicos.

## Regras de arquitetura

- Não usar `throw` para mensagens de negócio ao utilizador. Usar `INotify` para acumular mensagens e definir o status HTTP. Exceções são para falhas técnicas tratadas pelo `GlobalExceptionMiddleware`.
- Todas as strings apresentadas ao utilizador devem usar chaves de localização, não texto hardcoded. Os catálogos existentes estão em `src/VianaHub.Global.Gerit.Api/locales/` para `pt-PT`, `pt-BR`, `en-US` e `es-ES`; respeitar o header `Accept-Language` e o fallback configurado.
- Usar `410 Gone` para recursos removidos/desativados consultados por ID, `409 Conflict` para conflitos de criação e `422 Unprocessable Entity` para validação, conforme os contratos e tratamento Application existentes.
- Código em inglês; comentários em português. Comunicação com o utilizador em português.
- Manter separação de camadas e contratos públicos; evitar dependências ou abstrações genéricas sem necessidade demonstrada.

## Multi-tenancy e segurança

- Row-Level Security (RLS) usa `SESSION_CONTEXT` no SQL Server.
- Preservar os interceptors `TenantSessionConnectionInterceptor` e `TenantSessionCommandInterceptor`.
- Usar `IRequestTenantContext` nos fluxos não autenticados que dele necessitem, como login/registo.
- JWT RS256 e rotação de chaves são por tenant. A master key vem da variável de ambiente `JWT_MASTER_KEY`; nunca registar tokens, segredos ou dados sensíveis.
- Todas as leituras e escritas devem preservar isolamento por tenant, autorização e invariantes do domínio.

## DI e localização

- Ponto central de registo: `src/VianaHub.Global.Gerit.Infra.IoC/DependencyInjection.cs`, método `AddGeritInfrastructure()`.
- Política `BackOffice` configurada em `Program.cs`.
- Notificações: `INotify` / `Notify` (Scoped).
- Utilizador corrente: `ICurrentUserService` → `CurrentUserApiService`.
- Localização: `ILocalizationService` → `LocalizationService` (Singleton).
- Segredos: `ISecretProvider` → `SecretProviderEnvironment`, que lê `JWT_MASTER_KEY`.

## Documentação de referência

- `docs/ARCHITECTURE.md` — arquitetura.
- `docs/CONTEXTO_COMPLETO_APLICACAO.md` — contexto da aplicação.
- `_rules/handoff-templates.md` — modelos de handoff; não instala nem configura agentes.
- `src/VianaHub.Global.Gerit.Infra.IoC/DependencyInjection.cs` — fonte da verdade de DI.

## Autorrevisão específica da API

Verificar invariantes de domínio, autorização, isolamento tenant, persistência, dados, dependências e efeitos de cleanup. Para homologação de contratos usar os mecanismos API existentes; se afetar jornada Web, coordenar a homologação existente do Web identificada no documento comum.

## Testes relacionais SQL Server

- Configurações SQL locais e excluídas do Git:
  - `.e2e.tgerit` é a configuração específica usada nas certificações relacionais/E2E autorizadas contra `tgerit`.
  - `.env.sql-tests` é a configuração geral do opt-in local para testes SQL. O seu destino deve ser verificado em cada execução; o ficheiro já foi associado a `geritdb`, o que não autoriza por si só qualquer acesso ou mutação nessa base.
  - Ambas podem conter credenciais. Nunca copiar, imprimir, registar, anexar, commitar ou versionar os ficheiros ou os seus valores. A presença de um ficheiro não é autorização para usar o ambiente que ele configure.
- Os testes SQL consomem `GERIT_RLS_TEST_CONNECTIONSTRING` do processo e os atributos `SqlServerIntegrationFact`/`SqlServerIntegrationTheory` fazem skip quando o opt-in não está definido. Os testes não carregam automaticamente os ficheiros acima. Carregar a configuração apenas pelo mecanismo/launcher de opt-in existente e autorizado; não criar carregadores paralelos nem ativar SQL implicitamente.
- Antes de executar testes relacionais, enumerar exatamente os casos selecionados e rever os respetivos fixtures, collections, operações de escrita, RLS e cleanup. Sem revelar valores, validar o servidor e `InitialCatalog` da configuração antes de abrir a ligação; no preflight conectado, confirmar `DB_NAME()` e exigir correspondência com o servidor/catálogo explicitamente autorizados para a tarefa. Se qualquer valor divergir ou não puder ser comprovado, não executar a seleção SQL.
- Reutilizar os mecanismos e fixtures SQL Server existentes. Usar somente ambientes e catálogos autorizados para a tarefa, dados temporários controlados pela execução e cleanup determinístico. Não usar dados reais como fixtures nem escrever em catálogos operacionais por inferência.
- Cada fixture deve comprovar ownership antes de atualizar ou remover dados. Usar chaves/identificadores reservados ou valores únicos da execução e validar as colunas que identificam o registo antes do cleanup. Uma falha parcial de setup não pode impedir a reposição/remoção da fixture; executar cleanup em `finally`, antes de libertar locks, propagar falhas de cleanup e nunca alterar um registo cuja propriedade não esteja comprovada.
- Preferir transação e rollback quando o cenário e o provider os suportarem. Para cenários que exigem DDL, isolamento destrutivo ou dados compartilhados, usar somente fixtures/bases efémeras exclusivas já suportadas, com nome validado, ownership, verificação de destino e remoção determinística do recurso criado pela execução. Não eliminar a base configurada nem dados preexistentes.
- Preservar RLS, constraints, foreign keys, interceptors e políticas de tenant durante os testes; não os desativar para facilitar setup ou cleanup. Não fazer `RESEED` de tabelas partilhadas nem atualizar referências de catálogo preexistentes como se fossem fixtures.
- Não alterar schema nem executar migrations fora do escopo autorizado. Testes InMemory não substituem certificação relacional quando o impacto envolver persistência, integridade referencial, transações ou RLS; executar testes relacionais reais quando necessários e autorizados para comprovar esses comportamentos. Um teste SQL ignorado por falta de opt-in não é evidência relacional.
- A autorização funcional permanente para mutações de teste em QA não elimina preflight técnico, isolamento nem cleanup. A autorização e o uso de `tgerit` nas homologações anteriores são evidência histórica, não autorização indiscriminada para outros catálogos ou tarefas.

## Persistência de relacionamentos com Entity Framework Core

O padrão abaixo foi validado na correção dos 33 alvos de persistência (correção inicial de Equipment e batches subsequentes):

- Separar a consulta de leitura da leitura destinada a uma mutação. Consultas de detalhe/listagem sem escrita devem usar `AsNoTracking()` quando apropriado ao contrato e ao grafo retornado.
- Para atualizar uma entidade/agregado existente, preferir uma consulta rastreada específica para escrita (por exemplo, `GetByIdForUpdateAsync`) com os filtros de tenant e exclusão lógica aplicáveis e as navegações necessárias à operação. Não reutilizar uma leitura sem tracking e depois assumir que o grafo está rastreado.
- Aplicar a mudança à instância rastreada e às relações intencionalmente alteradas, preservando as entidades relacionadas que não fazem parte da alteração. Persistir pelo `SaveChangesAsync` já usado pelo repositório/Unit of Work.
- Evitar `DbSet.Update` sobre um agregado detached quando isso marcar indiscriminadamente o grafo como modificado e puder sobrescrever foreign keys, traduções ou estado de entidades relacionadas. Não é uma proibição geral de `Update`: só o usar quando o estado completo do grafo for deliberadamente a fonte da verdade e houver validação/testes de que campos e relações não enviados não são apagados ou atualizados.
- Preservar invariantes de domínio, auditoria, identidade, tenant, soft delete e integridade referencial. Quando a operação alterar várias entidades e o contrato exigir atomicidade, manter a transação e o caminho de persistência existentes; não introduzir persistência parcial nem atualizar entidades relacionadas só para anexá-las ao contexto.
- Escolher tracking, includes, attach ou update conforme o comportamento efetivo da operação e os call sites. Validar regressões relacionais com o provider real quando a mudança afetar tracking, foreign keys, transações ou RLS; InMemory isoladamente não comprova a semântica do SQL Server.
