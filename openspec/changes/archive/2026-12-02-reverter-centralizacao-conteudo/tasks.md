# Tasks

Rastreabilidade: PRD FON-060/RF-070/CA-111 e TDD DEC-052. Executar na branch `deploy/github-pages`; manter o link Cadastrar Venda e não criar commits.

## 1. Restaurar layout

- [x] 1.1 Remover wrappers/estilos de centralização de Visão Geral, Em aberto e Quitadas sem alterar conteúdo interno.
- [x] 1.2 Remover wrapper/classes condicionais de centralização do template Prejuízo/Inativas; preservar a apresentação anterior de ambas as rotas.
- [x] 1.3 Excluir testes E2E exclusivos de centralização e preservar/renomear o teste de navegação para Cadastrar Venda.

## 2. Rastreabilidade e regressão

- [x] 2.1 Validar o comportamento do link lateral por testes Angular e E2E; confirmar ordem, rota, foco, página atual e contexto Vendas.
- [x] 2.2 Executar testes Angular, E2E aplicável, Prettier, build Pages e `git diff --check`; registrar resultados reais no README/TDD.
- [x] 2.3 Validar a Change com `openspec validate reverter-centralizacao-conteudo --strict` e verificar branch/estado sem commits.
