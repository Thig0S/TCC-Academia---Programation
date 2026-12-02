# Tasks

## 1. Estilização e regressão por tema

- [x] 1.1 Aplicar as cores de scrollbar na folha global para viewport e áreas internas, respeitando alto contraste e mantendo dimensões nativas; confirmar valores calculados distintos por tema no teste E2E.
- [x] 1.2 Adicionar teste E2E que confira scrollbar no claro/escuro, propagação para conteúdo interno, rolagem PageDown com posição preservada na troca de tema e retorno à aparência nativa em `forced-colors`; `npm.cmd run test:e2e -- e2e/refinamento-visual.spec.ts --grep "estiliza as barras de rolagem"` em `frontend/` passou 2/2 em 1366×768 e 390×844.

## 2. Verificação integrada

- [x] 2.1 Executar `npm.cmd run format:check` e `npm.cmd run build` em `frontend/`, `openspec validate estilizar-barras-rolagem-temas --strict` e `git diff --check`; todos passaram. `openspec validate --archived --strict` passou em 24 Changes e `openspec validate temas-visuais --type spec` passou com aviso preexistente; a validação estrita da spec principal alerta que `requirements[3]` anterior excede 500 caracteres. Resultados e limite registrados no PRD/TDD.

## Workflow follow-up

- Arquivar a Change somente após todas as tarefas e verificações aplicáveis estarem concluídas; conferir a spec sincronizada.
- Atualizar o PR #45 existente com rastreabilidade e resultados; não abrir PR separado nem mesclar sem autorização explícita.
