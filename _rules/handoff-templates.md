# Modelos de requisitos e revisão

Este ficheiro contém modelos documentais reutilizáveis. Não configura agentes, executores, orquestração, acesso ao GitHub Projects ou automação. A disponibilidade e utilização das ferramentas dependem do ambiente Codex e do pedido concreto.

## Modelo de requisito

```markdown
## Descrição
Como [persona], quero [ação], para que [benefício].

## Classificação
- Tipo: story | bug | fix | task | spike | refactor | improvement
- Prioridade: crítica | alta | média | baixa
- Complexidade: baixa | média | alta
- Motivo: [justificação]

## Contexto
[Contexto técnico e de negócio, com caminhos de ficheiros como referências]

## Critérios de aceitação (BDD)
- [ ] Dado [contexto], quando [ação], então [resultado]
- [ ] Dado [contexto], quando [ação], então [resultado]

## Impacto
- Camadas, contratos, entidades, serviços, validações, testes e localização afetados.
- Riscos, compatibilidade e dependências externas.
```

## Modelo de implementação

```markdown
## Escopo
[Alteração solicitada e limites explícitos]

## Critérios de aceitação
- [ ] [Critério verificável]

## Restrições técnicas
- Preservar arquitetura, contratos, segurança e isolamento multi-tenant.
- Identificar os testes e quality gates aplicáveis.
- Não descartar alterações preexistentes.
```

## Modelo de revisão

```markdown
## Alterações revistas
[Resumo por área e ficheiros principais]

## Critérios verificados
- [ ] Comportamento e contratos
- [ ] Segurança e isolamento tenant
- [ ] Build e testes aplicáveis
- [ ] Localização, quando aplicável
- [ ] Diff sem whitespace inválido

## Resultado
[Aprovado / alterações necessárias / validação pendente, com evidências]
```

## Princípios

- Manter os handoffs concisos e referenciar ficheiros em vez de copiar conteúdo integral ou segredos.
- Usar critérios de aceitação verificáveis e preservar os testes existentes.
- Descrever falhas com evidência, sem enfraquecer gates para obter aprovação.
- Pull requests permanecem sujeitos a revisão e merge humano.
