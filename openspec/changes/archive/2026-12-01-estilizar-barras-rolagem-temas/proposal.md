# Proposal

## Why

A aplicação usa as barras nativas de rolagem sem distinção visual coordenada com os temas. A mudança busca tornar a rolagem mais identificável no claro e no escuro sem alterar seus controles ou limitar o acesso ao conteúdo.

## What Changes

- Definir o estilo visual da barra de rolagem da página e de regiões internas para os temas claro e escuro.
- Preservar dimensões e operação nativas, inclusive teclado, toque e modo de alto contraste.
- Aplicar a apresentação globalmente, sem novas dependências ou controles.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `temas-visuais`: estabelecer o estilo de barras de rolagem de acordo com o tema ativo e preservar a apresentação nativa em alto contraste.

## Impact

- CSS global em `frontend/src/styles.css` e verificação E2E em `frontend/e2e/refinamento-visual.spec.ts`.
- Sem alteração de APIs, contratos, dados, dependências ou fluxo de rolagem.
- Rastreabilidade: PRD `RF-056`/`CA-095`; TDD `DEC-047`; atualização do PR #45 existente após concluir a Change.
