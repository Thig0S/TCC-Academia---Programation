# Design

## Context

A aplicação é Angular SPA em `frontend/`, com build de produção pelo Angular CLI. O Pages precisa servir a saída compilada sob o subcaminho do repositório. A revisão PRD/TDD de 02/12/2026 estabelece publicação exclusiva pela branch permanente `deploy/github-pages`, sem PR/merge na `main`, preservando a antiga `feature/github-pages-deploy`.

## Goals / Non-Goals

**Goals:** build reproduzível por lockfile; workflow de menor privilégio; publicação oficial via GitHub Pages Actions; suporte ao subcaminho e fallback de rota direta; configurar Pages para Actions.

**Non-Goals:** preview por PR/branch, alterar regra de negócio ou persistência, backend, infraestrutura externa e domínio customizado.

## Decisions

1. Workflow existente em `.github/workflows/`, evento `push` filtrado para `deploy/github-pages`, com guarda `github.ref == 'refs/heads/deploy/github-pages'` nos jobs, inclusive para `workflow_dispatch`. Checkout e Node.js 24; rodar `npm ci` e build explicitamente `production` no diretório `frontend/`, preservando npm fixado e lockfile.
2. Determinar e validar o `base-href` do projeto usando o nome real do repositório (`TCC-Academia---Programation`). Examinar a saída do Angular antes de selecionar o diretório a publicar.
3. Publicar pelo par oficial `actions/upload-pages-artifact` / `actions/deploy-pages`, com permissões `contents: read`, `pages: write` e `id-token: write`, ambiente `github-pages` e concorrência para evitar deploy concorrente obsoleto.
4. Preservar as rotas da SPA no Pages. Se necessário, gerar `404.html` a partir do index no artefato; comprovar que acesso direto a rota retorna a aplicação e que assets usam o subcaminho correto. Recursos locais copiados de `public/`, inclusive a logo, devem usar URL relativa ao `<base href>`; caminhos absolutos a partir da raiz do domínio falham em Pages de projeto.
5. Pages já usa source `GitHub Actions`, confirmado via API em 02/12. A política do ambiente permite somente `main`: no apply, migrar para permitir somente `deploy/github-pages`. Preservar outras proteções. O workflow histórico da `main` ainda poderá disparar, mas será impedido de publicar; não editar a `main` nem desabilitar globalmente o workflow, o que afetaria a nova branch.
6. A composição padrão observada em `src/configuracoes/provedores-fonte-vendas.ts` usa `FonteVendasDemonstracao`; manter dados sintéticos e estado em memória. Não usar configuração `local`, arquivos desktop, SQLite ou dados reais. Preservar interações e copy atuais; “estático” refere-se à hospedagem e à ausência de backend, não a bloquear a interface.
7. `main` é a linha de integração da versão final desktop para validação. Retomar seu desenvolvimento em feature branches próprias, seguindo PRD → TDD → SDD → PR, com verificações e autorização explícita de merge. Não desenvolver diretamente na `main` nem mesclar `deploy/github-pages` nela. Este planejamento não comprova integração, conclusão ou validação desktop e não autoriza sua implementação nesta Change.

## Risks / Trade-offs

- `base-href` incorreto quebra assets sob URL de projeto → verificar build/artefato no subcaminho e URL real após deploy.
- Rotas Angular podem retornar 404 ao acesso direto → fallback compatível e teste de rota publicada.
- Mudanças no repositório remoto podem estar bloqueadas → reportar bloqueio sem alegar configuração/deploy concluído.
- A política remota precisa ser migrada antes do deploy da nova branch; registrar falhas sem contornar proteções. A `main` pode exibir execuções bloqueadas do workflow antigo, limitação deliberada de não editá-la.

## Verification

- Validar sintaxe/estrutura do workflow e conferir gatilho/permissões.
- Build de produção com o base path real; conferir index, assets e fallback dentro do artefato.
- Após publicar a branch, verificar execução Actions, política exclusiva do ambiente, URL publicada, assets e acesso direto a rota. Verificar restauração do seed após recarga e ausência de chamadas à API comercial.
- Registrar resultados reais e verificações não executadas em `frontend/README.md`.

## Migration Plan

1. Implementar workflow/configuração de build e fallback necessários na feature branch.
2. Executar verificações locais; corrigir e documentar resultados.
3. Configurar Pages para Actions e validar acesso/autorização.
4. Publicar `deploy/github-pages` diretamente, sem PR/merge para `main`, e verificar deploy real. Registrar resultados e arquivar somente após concluir todas as tarefas/verificações; retomar desktop em escopo/branch separados.
