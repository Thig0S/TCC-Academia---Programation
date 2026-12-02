# Proposal

## Why

Nas telas largas, Visão Geral e as listas de vendas ficam visualmente presas à margem esquerda do espaço principal. Além disso, o cadastro existente depende da ação dentro de Vendas, sem destino próprio na navegação lateral.

## What Changes

- Centralizar horizontalmente o bloco de conteúdo de Visão Geral, Vendas Em aberto, Quitadas e Prejuízo, com largura máxima responsiva e alinhamento interno voltado à leitura.
- Incluir “Cadastrar Venda” entre “Visão Geral” e “Vendas”, usando a rota existente `/vendas/nova` e ícone decorativo de cadastro.
- Preservar a indicação de rota ativa, acessibilidade, a ação “Nova venda” já existente e as regras/dados atuais.
- Manter Inativas fora do escopo.

## Capabilities

### New Capabilities

### Modified Capabilities

- `temas-visuais`: especificar o bloco centralizado nas quatro páginas selecionadas, sem centralizar seu conteúdo interno.
- `navegacao-aplicacao`: incluir o destino Cadastrar Venda e definir seu comportamento acessível.

## Impact

- PRD: `docs/prd/vendas-em-aberto.md` (FON-059, RF-068/069, CA-109/110).
- TDD: `docs/tdd/tdd.md` (DEC-051).
- Interface Angular: shell e navegação lateral; templates de Visão Geral, Em aberto, Quitadas e Prejuízo; testes de shell/rotas e E2E responsivo.
- Nenhuma rota nova, dependência, alteração de API ou regra de negócio.
- Trabalho de avaliação na branch `deploy/github-pages`; não fazer commits sem autorização posterior.
