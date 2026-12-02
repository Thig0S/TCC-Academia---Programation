# Proposal

## Why

A centralização visual aplicada recentemente às páginas selecionadas não deve permanecer. É necessário restaurar o layout original de Visão Geral e das listas, sem desfazer o acesso direto a Cadastrar Venda, que continua desejado.

## What Changes

- Remover o limite máximo e as margens de centralização introduzidos em Visão Geral, Em aberto, Quitadas e Prejuízo.
- Remover os testes e seletores exclusivos da centralização, mantendo os testes do item “Cadastrar Venda”.
- Retirar o requisito de centralização das specs e registrar que a navegação para `/vendas/nova` permanece.
- Não alterar Inativas, conteúdos, dados, regras de negócio ou comportamento do cadastro.

## Capabilities

### New Capabilities

### Modified Capabilities

- `temas-visuais`: remover a exigência de centralizar os quatro blocos; preservar o layout anterior.

## Impact

- PRD: FON-060, RF-070 e CA-111; RF-069/CA-110 permanecem vigentes.
- TDD: DEC-052.
- Templates de Visão Geral e três listas; E2E de layout e navegação.
- Nenhuma rota, API, dependência ou regra comercial alterada.
- Avaliação na branch `deploy/github-pages`; sem commits nem deploy remoto.
