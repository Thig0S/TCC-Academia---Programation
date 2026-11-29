# Tasks

Base: PRD/RF-031/CA-061 → TDD/DEC-043 → PR #42 → proposal → delta `api-local-vendas` → design.

## 1. Iniciador e regressões

- [x] 1.1 Implementar `backend/Run-LocalApi.ps1` com caminho absoluto explícito ou variável existente, validação do diretório pai sem criação, segredo efêmero se ausente e restauração do ambiente; adicionar testes PowerShell sem dependências externas para caminhos válidos/inválidos, segredo, ambiente e invocação do `dotnet` simulado; atualizar README com comando executável e executar esses testes.
  - Evidência: em `backend/`, `powershell -NoProfile -File tests/Run-LocalApi.Tests.ps1` passou com 25 verificações; cobre caminho explícito/ambiente, segredo efêmero e reutilizado, execução simulada em Release, restauração das variáveis e recusas sem chamar dotnet ou criar diretório. O ambiente possui Windows PowerShell 5.1 (não `pwsh`); o iniciador usa APIs compatíveis e o README documenta o comando disponível.
- [x] 1.2 Executar o iniciador com DLL/host real, SQLite e segredo sintéticos; comprovar `/health` 200/Healthy, listener apenas em `127.0.0.1`, arquivo apenas no destino pedido e nenhum segredo em logs; registrar evidência e limpeza em README e nesta tarefa.
  - Evidência 29/11/2026: smoke via `powershell.exe -NoProfile -File Run-LocalApi.ps1 -DatabasePath <SQLite temporário>`, com `Backend__Porta=54657` e `ASPNETCORE_URLS=http://0.0.0.0:54658`, passou: `/health` 200/Healthy, listener único `127.0.0.1:54657`, URL genérica sem listener, arquivo no destino solicitado e nenhum segredo/chave nos logs. Banco e segredo sintéticos; processo filho encerrado, ambiente do smoke restaurado, portas liberadas e diretório exclusivo removido. Detalhes em `backend/README.md`.

## 2. Regressão e rastreabilidade

- [x] 2.1 Executar restore bloqueado, build Release, todos os testes backend, testes do iniciador, format verify, OpenSpec estrito/specs e `git diff --check`; revisar que `Program.cs` mantém caminho/segredo obrigatórios, pai não é criado pelo host e listener permanece loopback.
  - Evidência 29/11/2026: em `backend/`, `dotnet restore VendasEmAberto.slnx --locked-mode` passou; `dotnet build VendasEmAberto.slnx -c Release --no-restore` passou com 0 avisos/erros; `dotnet test --solution VendasEmAberto.slnx -c Release --no-build` aprovou 396/396; `dotnet format VendasEmAberto.slnx --verify-no-changes --no-restore` passou; `powershell -NoProfile -File tests/Run-LocalApi.Tests.ps1` aprovou 25 verificações. Na raiz, `openspec validate iniciar-api-local-com-configuracao-explicita --strict` passou; `openspec validate --specs` passou 13/13 com três avisos preexistentes de requisitos longos; `git diff --check` passou. Inspeção confirmou que `Program.cs` ainda exige destino/segredo, não cria pai e fixa `IPAddress.Loopback`.

## Workflow follow-up

- Arquivar a Change somente após todas as tarefas/verificações; confirmar arquivo e spec sincronizada; atualizar o PR #42 existente, sem abrir PR separado ou mesclar.
