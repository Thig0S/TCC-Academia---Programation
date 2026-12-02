# Tasks

Rastreabilidade: PRD FON-059/RF-068/069/CA-109/110; TDD DEC-051. Executar somente após revisão/autorização do apply. Permanecer na branch `deploy/github-pages` e não criar commits sem autorização posterior.

## 1. Blocos de conteúdo responsivos

- [x] 1.1 Centralizar o bloco raiz de Visão Geral, Vendas Em aberto e Quitadas, limitado a 80rem, mantendo alinhamento interno e largura útil em telas menores.
- [x] 1.2 Aplicar a mesma centralização apenas à rota Prejuízo no template administrativo compartilhado; confirmar que Inativas permanece inalterada.
- [x] 1.3 Adicionar/ajustar testes E2E geométricos nos viewports 1920×1080, 1366×768 e 390×844, nos temas claro/escuro, verificando centro relativo à área principal, limite máximo, alinhamento de leitura e overflow.

## 2. Acesso lateral ao cadastro

- [x] 2.1 Inserir “Cadastrar Venda” entre Visão Geral e Vendas com ícone decorativo e rota `/vendas/nova`; preservar contexto ativo, foco, rótulos acessíveis e ação “Nova venda” existente.
- [x] 2.2 Atualizar testes Angular para verificar ordem, destino, título do formulário, `aria-current`, contexto de Vendas e ação existente.

## 3. Verificações e evidências

- [x] 3.1 Executar testes afetados e E2E; registrar resultados reais por viewport/tema.
- [x] 3.2 Executar formatação, testes pertinentes, build de produção/base path Pages e `git diff --check`; registrar verificações não executadas e limitações sem alegar deploy.
- [x] 3.3 Validar a Change com `openspec validate centralizar-conteudo-e-cadastro-venda --strict` e confirmar branch/estado sem commits.
