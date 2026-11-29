# Tasks

Rastreabilidade: PRD/RF-031/CA-061 → TDD/DEC-044 → proposta/spec/detalhamento desta Change.

## 1. Resolução e bootstrap SQLite

- [x] 1.1 Atualizar a resolução de `Backend:CaminhoBanco`: ausente/vazio retorna o destino em `LocalApplicationData/VendasEmAberto/vendas.sqlite`; valor explícito mantém exigência de caminho absoluto, pai existente e arquivo como destino. Adicionar testes unitários para ambos os casos, inclusive garantir que a resolução não cria diretórios/arquivo; executar `dotnet test` filtrado para `ConfiguracaoBackendTests`.
  - Evidência: `dotnet test tests/VendasEmAberto.UnitTests/VendasEmAberto.UnitTests.csproj -c Release --filter "FullyQualifiedName~ConfiguracaoBackendTests"` passou (35/35). Testes cobrem caminho padrão para null/vazio/espaços, ausência de efeitos durante resolução e preservação das validações do caminho explícito.
- [x] 1.2 Reordenar o bootstrap para validar endpoints, porta e segredo antes de qualquer criação de pasta/arquivo; criar somente a pasta `VendasEmAberto` quando a origem for o fallback. Estender testes de host para banco vazio/revisão zero, reinicialização persistente, caminho explícito com pai ausente sem criação, segredo inválido sem efeitos e banco incompatível preservado; executar `dotnet test` filtrado para `ConfiguracaoHostApiTests` e as regressões de health.
  - Evidência: `dotnet test tests/VendasEmAberto.IntegrationTests/VendasEmAberto.IntegrationTests.csproj -c Release --filter "FullyQualifiedName~ConfiguracaoHostApiTests|FullyQualifiedName~HealthEndpointTests|FullyQualifiedName~RotasNaoImplementadasTests|FullyQualifiedName~FalhasTecnicasTests"` passou (23/23). A nova regressão confirma que segredo ausente e caminho ausente falham sem criar a pasta padrão; os testes existentes cobrem banco vazio, reinicialização, pai explícito ausente e banco incompatível.

## 2. Iniciador e operação local

- [x] 2.1 Ajustar `Run-LocalApi.ps1` para aceitar caminho omitido e deixar `Backend__CaminhoBanco` ausente no processo quando não houver override; manter validação de caminho explícito e geração efêmera/restauração do segredo. Atualizar testes PowerShell para os fluxos padrão/explicito e README com o comando sem parâmetros; executar `powershell -NoProfile -File tests/Run-LocalApi.Tests.ps1`.
  - Evidência: em `backend/`, `powershell -NoProfile -File tests/Run-LocalApi.Tests.ps1` passou (30 verificações). Cobriu caminho explícito/ambiente, delegação do fallback sem definir `Backend__CaminhoBanco`, segredo efêmero/reutilizado, restauração do ambiente e recusas de caminhos relativos/pais ausentes. README atualizado com o comando sem parâmetros e o destino padrão.
- [x] 2.2 Iniciar a API real sem `Backend__CaminhoBanco`, usando segredo sintético, e verificar `/health` 200/Healthy em loopback, criação de `%LOCALAPPDATA%\VendasEmAberto\vendas.sqlite`, schema vazio/revisão zero e ausência de seed. Se o arquivo já existir, não apagá-lo: comprovar preservação/compatibilidade ou interromper e reportar sem modificá-lo. Verificar logs sem segredo/caminho pessoal e registrar evidência no README/tasks.
  - Evidência 29/11/2026: destino não existia antes do smoke. `Run-LocalApi.ps1` foi iniciado sem caminho, com `Backend__CaminhoBanco` removida e segredo aleatório efêmero. `/health` respondeu 200/Healthy; listener único `127.0.0.1:64687`; URL genérica `0.0.0.0` não abriu listener. O arquivo padrão foi criado; leitor SQLite read-only confirmou `integrity=ok`, revisão `0`, zero vendas. Logs sem segredo Base64/caminho do banco. Processo/porta encerrados, ambiente restaurado, temporários removidos; banco padrão foi preservado no destino e README registra o smoke.

## 3. Regressão e rastreabilidade

- [x] 3.1 Executar restore locked, build Release, todos os testes backend, testes PowerShell, `dotnet format --verify-no-changes`, OpenSpec estrito/specs e `git diff --check`; revisar que segredo obrigatório, loopback, caminhos explícitos sem mkdir e recusa de bancos incompatíveis permanecem.
  - Evidência 29/11/2026: `dotnet restore VendasEmAberto.slnx --locked-mode` passou; `dotnet build VendasEmAberto.slnx -c Release --no-restore` passou com 0 avisos/erros; `dotnet test --solution VendasEmAberto.slnx -c Release --no-build` aprovou 398/398; os testes PowerShell aprovaram 30 verificações; `dotnet format VendasEmAberto.slnx --verify-no-changes --no-restore` passou. `openspec validate banco-padrao-local-appdata --strict` passou; `openspec validate --specs` passou 13/13 com três avisos existentes de requisitos longos; `git diff --check` passou. Inspeção e testes confirmam segredo obrigatório, listener loopback, nenhum mkdir para caminho explícito e recusa de bancos incompatíveis sem sobrescrita.

## Workflow follow-up

- Arquivar a Change somente após todas as tarefas e verificações concluídas; conferir spec sincronizada e resultado do archive.
- Criar commits por funcionalidade na feature branch e atualizar o PR #42 existente; não abrir PR separado nem mesclar.
