# Proposal

## Why

A demonstração pública precisa permanecer separada da versão desktop em validação. Publicar o build sintético da `main` atualizada em uma branch permanente exclusiva evita depender de integração dos ajustes de hospedagem à linha principal.

## What Changes

- Revisar o workflow existente para build demonstrativo de produção e deploy acionado por `push` somente em `deploy/github-pages`, com guarda também para execução manual.
- Ajustar o artefato para URL de projeto e navegação direta nas rotas.
- Manter Pages via GitHub Actions e restringir o ambiente à nova branch.
- Preservar dados sintéticos e estado em memória, sem backend ou dados reais.
- Publicar a branch sem PR/merge na `main`, por determinação explícita do solicitante; preservar `feature/github-pages-deploy` e retomar desktop separadamente após a publicação.
- Registrar `main` como linha de integração da versão final desktop para validação, evoluída por feature branches e PRs próprios, sem receber merge da branch demonstrativa. Essa definição não comprova integração nem validação desktop e não amplia o escopo de implementação desta Change.

Fora do escopo: deploy de outras branches/PRs, merge na `main`, implementação desktop, backend, domínio próprio, secrets adicionais e alterações de produto não necessárias à publicação.

## Capabilities

### New Capabilities

- `publicacao-github-pages`: build estático e publicação automatizada da SPA.

### Modified Capabilities

Nenhuma.

## Impact

- Referências: PRD, seção “Publicação demonstrativa no GitHub Pages”; TDD, seção “Deploy automatizado no GitHub Pages”, ambos revisados em 02/12/2026.
- Arquivos previstos: `.github/workflows/deploy-pages.yml` e configuração de build/artefato em `frontend/`, conforme validação local.
- Configuração remota de Pages já usa `GitHub Actions`; política do ambiente ainda permite somente `main` e deve ser migrada no apply. O workflow antigo na `main` continuará podendo disparar, mas não poderá publicar após a restrição remota.
- A proposta ainda não autoriza execução; revisar os artefatos antes do apply.
