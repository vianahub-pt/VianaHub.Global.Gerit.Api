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
- Sempre que os opt-ins, runners, preflights, testes ou mecanismos existentes forem insuficientes, analisar, corrigir, complementar ou recriar os mecanismos necessários dentro da infraestrutura existente. Não criar infraestrutura paralela nem contornar gates.
- Implementar soluções fundamentadas em evidências técnicas, sem tentativa e erro.
- Preservar os objetivos de segurança dos gates; corrigir limitações sem remover os controlos necessários.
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

- O repositório dispõe de configuração para testes relacionais através de `.env.sql-tests` na raiz; o ficheiro contém configuração sensível, permanece excluído pelo Git e nunca deve ser copiado, impresso, registado ou versionado.
- Reutilizar os mecanismos e fixtures de teste SQL Server existentes. Antes de qualquer escrita, confirmar o destino efetivo da ligação e o isolamento, sem revelar connection strings ou segredos.
- Usar somente ambientes e catálogos autorizados para testes, fixtures temporárias e cleanup determinístico; preservar dados preexistentes, RLS, constraints e interceptors. Não usar dados reais como fixtures.
- Não alterar schema nem executar migrations fora do escopo autorizado.
- Testes InMemory não substituem certificação relacional quando o impacto envolver persistência, integridade referencial, transações ou RLS. Executar testes relacionais reais quando necessários e autorizados para comprovar esses comportamentos.
- A autorização funcional permanente para mutações de teste em QA não elimina preflight técnico, isolamento nem cleanup. A autorização e o uso de `tgerit` na homologação de Equipments são evidência histórica, não autorização indiscriminada para outros catálogos ou tarefas.
