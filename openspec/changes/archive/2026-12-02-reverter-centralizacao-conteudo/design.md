# Design

## Context

A Change arquivada `centralizar-conteudo-e-cadastro-venda` introduziu wrappers `max-w-7xl mx-auto` em Visão Geral, Em aberto e Quitadas, e classes condicionais em Prejuízo. O mesmo trabalho acrescentou “Cadastrar Venda” à navegação e atualizou os specs.

## Goals / Non-Goals

**Goals:** restaurar o layout anterior das páginas centralizadas, removendo apenas a estrutura visual adicionada para centralização; manter a navegação e o cadastro lateral inalterados.

**Non-Goals:** alterar a página Inativas, o conteúdo das páginas, a lista de navegação, regras comerciais, temas, APIs ou build/deploy.

## Decisions

1. Remover o wrapper externo `data-testid="bloco-conteudo-centralizado"` e suas classes `mx-auto w-full max-w-7xl` de Visão Geral, Em aberto e Quitadas, preservando o conteúdo interno existente.
2. No template administrativo compartilhado, remover somente o wrapper com classes condicionadas por `status()`. Restaurar o cabeçalho e o painel como elementos raiz; Inativas não recebeu centralização, portanto não há mudança visual prevista nela.
3. Remover a exigência ADDED de centralização de `temas-visuais` por delta REMOVED com razão e migração. Manter intacto o requisito adicionado de navegação em `navegacao-aplicacao`.
4. Na suíte E2E antes nomeada `centralizar-conteudo.spec.ts`, remover os testes geométricos e de largura/Inativas; preservar o teste de teclado, rota, `aria-current`, destaque contextual de Vendas e ação “Nova venda”, renomeando o arquivo para `cadastrar-venda.spec.ts`.
5. Executar regressão Angular, E2E de navegação, build de produção com base path Pages, Prettier e validações OpenSpec. Não publicar remotamente nem fazer commits.

## Risks / Trade-offs

- A remoção precisa manter blocos e tabelas existentes exatamente no fluxo atual anterior à centralização; a regressão deve detectar alterações involuntárias.
- O teste E2E de navegação não pode ser removido junto dos testes geométricos, pois “Cadastrar Venda” permanece no escopo.

## Migration Plan

Remover wrappers/classes e testes exclusivamente de centralização; atualizar os registros e sincronizar a remoção do requisito na spec principal. Nenhuma migração de dados/rotas. Permanecer na branch `deploy/github-pages`, sem commits ou deploy.

## Open Questions

Nenhuma pendência bloqueante; a solicitação identifica explicitamente centralização a reverter e navegação a preservar.
