# Tasks

Base: PRD/RF-031/CA-061 → TDD/DEC-043 → PR #42 → proposal → delta `api-local-vendas` → design.

## 1. Iniciador e regressões

- [ ] 1.1 Implementar `backend/Run-LocalApi.ps1` com caminho absoluto explícito ou variável existente, validação do diretório pai sem criação, segredo efêmero se ausente e restauração do ambiente; adicionar testes PowerShell sem dependências externas para caminhos válidos/inválidos, segredo, ambiente e invocação do `dotnet` simulado; atualizar README com comando executável e executar esses testes.
- [ ] 1.2 Executar o iniciador com DLL/host real, SQLite e segredo sintéticos; comprovar `/health` 200/Healthy, listener apenas em `127.0.0.1`, arquivo apenas no destino pedido e nenhum segredo em logs; registrar evidência e limpeza em README e nesta tarefa.

## 2. Regressão e rastreabilidade

- [ ] 2.1 Executar restore bloqueado, build Release, todos os testes backend, testes do iniciador, format verify, OpenSpec estrito/specs e `git diff --check`; revisar que `Program.cs` mantém caminho/segredo obrigatórios, pai não é criado pelo host e listener permanece loopback.

## Workflow follow-up

- Arquivar a Change somente após todas as tarefas/verificações; confirmar arquivo e spec sincronizada; atualizar o PR #42 existente, sem abrir PR separado ou mesclar.
