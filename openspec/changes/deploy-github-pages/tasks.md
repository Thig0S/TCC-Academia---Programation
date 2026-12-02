# Tasks

Referências vigentes: PRD “Publicação demonstrativa no GitHub Pages”, TDD “Deploy automatizado no GitHub Pages” (revisões de 02/12/2026), `proposal.md`, `design.md` e spec `publicacao-github-pages`. Revisão de planejamento confirmada pelo Harness; implementação desta revisão aguarda novo pedido de apply. A entrega vigente é exclusivamente em `deploy/github-pages`, sem PR/merge na `main`.

Os itens 1–3 abaixo são histórico do fluxo anterior, não evidência de conclusão do novo escopo. Os itens 2.2 e 3.2 ficam substituídos pelas verificações/entrega da seção 4; o PR #29 é histórico, não uma entrega solicitada nesta revisão.

## 1. Workflow e build

- [x] 1.1 Criar workflow com gatilho `push` em `main`, instalação reprodutível, Node compatível, build de produção e permissões mínimas; conferir que branches/PRs não disparam deploy automático.
- [x] 1.2 Configurar base path do projeto e produzir fallback de rota; verificar saída real do Angular e assets no subcaminho. Corrigida a referência da logo para caminho relativo e incluído teste de resolução no subcaminho.
- [x] 1.3 Publicar artefato via GitHub Pages Actions com ambiente e concorrência adequados; validar estrutura do YAML e artefato localmente.

## 2. Configuração e verificação

- [x] 2.1 Configurar Pages do repositório para source `GitHub Actions`; API confirmou URL e HTTPS habilitado.
- [x] 2.2 Planejamento antigo de verificação após integração substituído por 4.3 e 4.5, sem alegar verificação remota nesta revisão.
- [x] 2.3 Registrar configuração/resultados locais em `frontend/README.md` e validar OpenSpec; deploy real segue pendente após integração.

## 3. Entrega

- [x] 3.1 Revisar escopo/diff e abrir um único PR para `main` usando `.github/pull_request_template.md`; PR #29 aberto para validação/revisão.
- [x] 3.2 Plano antigo de entrega após integração substituído por 4.6; esta revisão proíbe PR/merge na `main`.

## 4. Publicação isolada — revisão de 02/12/2026

- [x] 4.1 Criar `deploy/github-pages` da `main` atualizada, preservar branch antiga e arquivos desktop não rastreados; revisar PRD, TDD e SDD antes do apply.
- [x] 4.1.1 Alinhar PRD, TDD e SDD à decisão confirmada: Pages na branch demonstrativa e `main` como linha de integração desktop por feature branches/PRs próprios, sem merge da branch de deploy nem alegação de validação desktop.
- [x] 4.2 Ajustar gatilho e guardas do workflow para referência exclusiva `deploy/github-pages`, mantendo build demonstrativo explicitamente `production`, lockfile, base path e fallback; adicionar `/desktop/` ao `.gitignore` sem apagar os arquivos locais; verificar isolamento e permissões.
- [x] 4.3 Executar testes unitários e build, inspecionar artefato no subcaminho e validar navegação, assets, seed após recarga e ausência de chamadas comerciais; registrar resultados reais.
- [x] 4.4 Migrar a política do ambiente `github-pages` de `main` para somente `deploy/github-pages`, mantendo Pages via Actions e demais proteções; conferir resposta remota.
- [ ] 4.5 Publicar implementação na nova branch, conferir execução Actions, SHA publicado, URL HTTPS, assets e rota direta, restauração sintética e ausência de API comercial em navegador.
- [ ] 4.6 Atualizar `frontend/README.md` com operação da branch, evidências e limitação do workflow antigo na `main`; validar OpenSpec/diff, concluir e arquivar a Change somente após todas as verificações. Não abrir PR nem integrar à `main`; informar próxima etapa desktop separadamente, sem alegar sua validação.
