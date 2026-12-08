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
- Preservar alterações e branches existentes. Não usar operações Git destrutivas para limpar trabalho alheio. Não fazer merge ou deploy automaticamente; a revisão e o merge do PR são humanos, salvo instrução específica em contrário.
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
