# Gerit API — Backend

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

## Codex e governança operacional

- **Codex é a ferramenta oficial de desenvolvimento da Gerit API.** Este `AGENTS.md` contém as instruções de repositório aplicáveis ao Codex.
- O repositório não contém configuração local de agentes Codex, supervisor PowerShell, wrapper `codex exec` nem orquestrador Codex. A execução e quaisquer capacidades de delegação dependem das ferramentas efetivamente disponibilizadas pelo ambiente Codex; não presumir agentes, papéis ou processos locais que não estejam configurados.
- Os workflows versionados em `.github/workflows/` são os mecanismos de CI, CodeQL, auditoria da base e publicação. Não os contornar nem enfraquecer.
- O GitHub Project `https://github.com/users/vianahub-pt/projects/4` é um board multi-repositório. Este repositório não configura um agente para o gerir automaticamente; só interagir com o board quando a tarefa o solicitar e houver ferramenta/autorização apropriada.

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

## Processo operacional Gerit

As nove fases abaixo aplicam-se também às capabilities da Gerit API. A execução deve adaptar os mecanismos à arquitetura .NET deste repositório, sem omitir fases necessárias ao impacto da alteração:

1. **Análise técnica e funcional** — analisar a capability existente na API, contratos REST, modelo de dados, regras de negócio, autorização, dependências e implementação Web relacionada, quando existir.
2. **Definição da implementação** — identificar requisitos, componentes oficiais do Design System quando houver trabalho Web, padrões reutilizáveis, impacto e critérios de aceitação; esclarecer ambiguidades antes de implementar.
3. **Desenvolvimento** — implementar numa branch isolada, respeitando este ficheiro, o Playbook Gerit aplicável, a Regra Zero expressamente definida para a tarefa e a arquitetura existente. Não transpor automaticamente para a API restrições operacionais exclusivas do Gerit Web.
4. **Quality Gates** — executar testes automatizados, análise estática, build, verificações de segurança e validações aplicáveis ao impacto real.
5. **Homologação funcional e visual** — homologar os contratos e fluxos afetados com os mecanismos existentes. Para smoke visual Web, usar o Playwright Test canónico do Gerit Web, Chromium headed no Windows Host autorizado, login real pela interface, fluxos funcionais e cleanup em QA/HML, conforme a governança Web. A API não deve instalar ou duplicar Playwright, runners ou infraestrutura Web.
6. **Integração em develop** — rever o diff, criar commit, publicar a branch, abrir PR, acompanhar CI/CodeQL e disponibilizar para merge humano.
7. **Release em main** — validar o estado pós-merge, preparar PR `develop → main`, acompanhar os checks, aguardar merge humano e confirmar publicação oficial e validação em QA/HML.
8. **Encerramento** — sincronizar `main → develop` pelo processo protegido, verificar integridade e estado final, encerrar a capability e atualizar o roadmap apenas no mecanismo/documento existente.
9. **Cleanup** — a fase é obrigatória e não depende de autorização humana adicional. Confirmar que não existem alterações locais, trabalho por integrar, branches necessárias a PRs abertos ou worktrees dependentes; remover com segurança as branches locais elegíveis e manter apenas `main` e `develop`. Preservar e reportar qualquer branch ou worktree que não possa ser removido sem risco de perda de trabalho.

Na Gerit API, os gates próprios são os do ecossistema .NET: build Release, xUnit, testes unitários, testes de integração, contratos HTTP, testes relacionais, format/analyzers e análise de dependências/segurança conforme o impacto. Usar os mecanismos de homologação da API já existentes. Se uma alteração da API impactar uma jornada Web, coordenar o smoke canónico no Gerit Web; não presumir Playbooks, configurações ou mecanismos locais que não tenham sido identificados. Requisitos do Design System aplicam-se quando a tarefa inclui implementação Web.

## Diretriz de resolução autónoma de impedimentos técnicos

- Não interromper implementação ou homologação por um impedimento cuja causa esteja identificada e cuja resolução pertença ao escopo e às permissões autorizadas.
- Investigar a causa raiz antes de corrigir; sustentar o diagnóstico em logs, código, dados de teste ou comportamento reproduzível. Distinguir factos verificados de hipóteses e não ampliar o escopo por suposição.
- Sempre que os opt-ins, runners, preflights, testes ou mecanismos existentes forem insuficientes, analisar, corrigir, complementar ou recriar os mecanismos necessários dentro da infraestrutura existente. Não criar infraestrutura paralela nem contornar gates.
- Implementar soluções fundamentadas em evidências técnicas, sem tentativa e erro.
- Preservar os objetivos de segurança dos gates; corrigir limitações sem remover os controlos necessários.
- Fazer autorrevisão técnica e de segurança do diff, incluindo invariantes, autorização, tenant, dados, dependências e efeitos de cleanup. Após qualquer correção, repetir os gates afetados e confirmar o estado final, sem substituir evidência do head atual por resultados antigos.
- As mutações funcionais necessárias em QA estão autorizadas pelo processo Gerit e não exigem nova autorização funcional por capability. Essa autorização não dispensa preflight, ambiente/catálogo autorizado, isolamento, dados temporários, proteção de RLS/constraints/interceptors e cleanup determinístico. Não executar mutações em produção.
- Executar autonomamente análise, implementação, testes, smoke autorizado, correções, commits, push, criação de PR e acompanhamento dos checks CI, dentro das permissões efetivas do executor.
- A intervenção humana normal é a análise, aprovação e merge do PR. Não fazer merge automaticamente nem executar deploy manual sem autorização aplicável.
- Declarar bloqueio definitivo apenas quando não houver solução tecnicamente viável dentro do escopo e das permissões autorizadas; apresentar evidências concretas e a intervenção mínima necessária.
- Nunca contornar restrições obrigatórias da plataforma, da tarefa ou da Regra Zero aplicável.

## Regras de governança Gerit

- Respeitar integralmente este `AGENTS.md` e o Playbook Gerit aplicável.
- Preservar alterações, branches, worktrees e histórico existentes; não usar operações Git destrutivas para limpar trabalho alheio.
- Não enfraquecer gates de CI, segurança ou qualidade.
- Selecionar testes E2E conforme o impacto real do diff; não executar regressão visual de toda a aplicação sem impacto transversal comprovado.
- O merge de PR é humano; não fazer merge automaticamente. Não executar deploy manual sem autorização específica.
- Apresentar evidências verificáveis antes de declarar uma capability concluída.

## GitHub CLI e operações GitHub

- É expressamente proibido utilizar ou solicitar Computer Control ou Computer Use.
- É proibido recorrer à automação do browser para operações GitHub.
- `git`, GitHub CLI (`gh`) e mecanismos autorizados de API são mecanismos autorizados.
- Utilizar `gh` através da sessão autenticada e autorizada disponível. Falha de um conector GitHub não é, por si só, bloqueio enquanto existir alternativa autorizada por `gh`.
- Antes de declarar falha de autenticação, comparar identidade e contexto do executor, caminho/executável do `gh`, diretório de configuração e variáveis de ambiente sem expor valores de credenciais. Investigar diferenças entre ambientes de execução.
- Não renovar, copiar, extrair ou substituir credenciais funcionais sem necessidade e autorização; nunca imprimir tokens.
- Está documentada a ocorrência do PR #530: `LOCALAPPDATA` do ambiente isolado apontava para o contêiner Codex e o `gh` desse contexto recebeu HTTP 401; no perfil Windows autorizado, `gh` reutilizou a autenticação válida do Keyring. Esta evidência orienta o diagnóstico e não autoriza contornar restrições da plataforma.
- Não fazer merge automaticamente, mesmo quando `gh` reporte mergeabilidade.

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

## Certificação de Pull Requests

Antes de declarar um PR pronto para merge humano:

- Confirmar o repositório, branch base, branch head, SHA exato do head e working tree. Rever o diff efetivo `base...head`, a lista de ficheiros e o escopo autorizado; não inferir escopo apenas pelo título ou pela descrição.
- Confirmar que Build, Tests, Code Quality, CodeQL e todos os checks obrigatórios aplicáveis concluíram com sucesso no SHA atual do PR. Checks pendentes, falhas ou pertencentes a um SHA anterior não são PASS. Identificar os workflows que não são acionados pelas regras de evento/branch sem os contornar.
- Rever findings/alertas de segurança pertinentes ao diff, comentários de revisão e todas as review threads, incluindo estado resolvido/obsoleto. Confirmar que não há pendências acionáveis; não resolver threads artificialmente, ocultar findings ou tratar um comentário como aprovação formal.
- Verificar `reviewDecision`, aprovação requerida e regras de proteção da branch, além do estado REST/GraphQL efetivo do PR. `mergeable`/`MERGEABLE` por si só não basta: exigir também `mergeStateStatus`/`mergeable_state` limpo (`CLEAN`/`clean`) e ausência de checks/reviews bloqueantes.
- Reportar separadamente checks, findings, threads, decisão de revisão e mergeability. Disponibilizar para revisão humana; nunca fazer merge automaticamente.
