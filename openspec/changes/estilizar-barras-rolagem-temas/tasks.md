# Tasks

## 1. Estilização e regressão por tema

- [ ] 1.1 Aplicar as cores de scrollbar na folha global para viewport e áreas internas, respeitando alto contraste e mantendo dimensões nativas; verificar que o tema ativo determina os valores calculados.
- [ ] 1.2 Adicionar teste E2E que confira scrollbar no claro/escuro, propagação para conteúdo interno e retorno à aparência nativa em `forced-colors`; executar o teste direcionado em `frontend/`.

## 2. Verificação integrada

- [ ] 2.1 Executar `npm run format:check` e `npm run build` em `frontend/`, `openspec validate estilizar-barras-rolagem-temas --strict` e `git diff --check`; registrar os resultados nesta Change e atualizar o estado real do PRD/TDD.

## Workflow follow-up

- Arquivar a Change somente após todas as tarefas e verificações aplicáveis estarem concluídas; conferir a spec sincronizada.
- Atualizar o PR #45 existente com rastreabilidade e resultados; não abrir PR separado nem mesclar sem autorização explícita.
