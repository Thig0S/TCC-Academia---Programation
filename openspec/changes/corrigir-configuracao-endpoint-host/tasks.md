# Tasks

Base: PRD/RF-031/CA-061 → TDD/DEC-041 → PR #42 → proposal → delta `api-local-vendas` → design.

## 1. Corrigir a precedência segura de hosting

- [x] 1.1 Alterar a guarda para tolerar argumentos, chaves e variáveis cross-server genéricos (`urls`, `*_HTTP_PORTS`, `*_HTTPS_PORTS`), mantendo recusa de `Kestrel:Endpoints`; atualizar testes unitários para ambos os lados da regra, executar `dotnet test` focado e `dotnet format` nos arquivos tocados.
  - Evidência: em `backend/`, `dotnet test --project tests/VendasEmAberto.UnitTests/VendasEmAberto.UnitTests.csproj -c Release --no-restore --filter FullyQualifiedName~ConfiguracaoBackendTests` passou 34/34; `dotnet format VendasEmAberto.slnx --verify-no-changes --no-restore --include src/VendasEmAberto.Api/Configuracao/ConfiguracaoBackend.cs tests/VendasEmAberto.UnitTests/ConfiguracaoBackendTests.cs` passou.
- [x] 1.2 Executar a DLL Release com `ASPNETCORE_URLS=http://0.0.0.0:<porta-diferente>` e `Backend__Porta=<porta-configurada>`, banco e segredo sintéticos temporários; comprovar `/health` em loopback e socket somente `127.0.0.1:<Backend__Porta>`, ausência do listener externo, recusa de `Kestrel:Endpoints`, encerramento/liberação de portas e limpeza apenas dos recursos próprios; registrar comando e evidência em `backend/README.md` e nesta tarefa.
  - Evidência 29/11/2026: DLL Release iniciada por `dotnet <DLL>` em processo próprio no Windows. Com `ASPNETCORE_URLS=http://0.0.0.0:50135` e `Backend__Porta=50134`, `/health` respondeu 200/Healthy; a única conexão em LISTEN do PID foi `127.0.0.1:50134`, e `127.0.0.1:50135` não respondeu. Segunda inicialização com `Kestrel__Endpoints__Http__Url` em `0.0.0.0` foi recusada antes de listener e incluiu `Kestrel:Endpoints` no diagnóstico. Segredo de 32 bytes e banco SQLite foram temporários; processos encerrados, variáveis restauradas, portas liberadas e diretório exclusivo removido. Evidência sem dados reais; registro detalhado em `backend/README.md`.

## 2. Regressão e rastreabilidade

- [x] 2.1 Executar restore bloqueado, build Release, testes backend e `dotnet format --verify-no-changes`; validar Change OpenSpec em modo estrito, specs consolidadas e `git diff --check`; registrar contagens reais, revisar diff para manter loopback e confirmar ausência de dados reais/segredos.
  - Evidência 29/11/2026: em `backend/`, `dotnet restore VendasEmAberto.slnx --locked-mode` passou; `dotnet build VendasEmAberto.slnx -c Release --no-restore` passou com 0 avisos/erros; `dotnet test --solution VendasEmAberto.slnx -c Release --no-build` aprovou 396/396 (0 falhas/ignorados); `dotnet format VendasEmAberto.slnx --verify-no-changes --no-restore` passou. Na raiz, `openspec validate corrigir-configuracao-endpoint-host --strict` passou; `openspec validate --specs` passou 13/13 com três avisos preexistentes de requisitos longos em `api-local-vendas`; `git diff --check` passou. Inspeção confirmou bind explícito IPv4 loopback, sem arquivos de banco/segredos ou dados reais no diff.

## Workflow follow-up

- Arquivar a Change após todas as verificações concluídas, confirmar o caminho/estado arquivado, sincronizar a spec principal `api-local-vendas` e atualizar o PR #42 existente; não abrir PR adicional nem mesclar sem autorização explícita.
