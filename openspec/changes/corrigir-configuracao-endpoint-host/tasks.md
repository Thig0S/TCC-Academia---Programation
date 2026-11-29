# Tasks

Base: PRD/RF-031/CA-061 → TDD/DEC-041 → PR #42 → proposal → delta `api-local-vendas` → design.

## 1. Corrigir a precedência segura de hosting

- [ ] 1.1 Alterar a guarda para tolerar argumentos, chaves e variáveis cross-server genéricos (`urls`, `*_HTTP_PORTS`, `*_HTTPS_PORTS`), mantendo recusa de `Kestrel:Endpoints`; atualizar testes unitários para ambos os lados da regra, executar `dotnet test` focado e `dotnet format` nos arquivos tocados.
- [ ] 1.2 Executar a DLL Release com `ASPNETCORE_URLS=http://0.0.0.0:<porta-diferente>` e `Backend__Porta=<porta-configurada>`, banco e segredo sintéticos temporários; comprovar `/health` em loopback e socket somente `127.0.0.1:<Backend__Porta>`, ausência do listener externo, recusa de `Kestrel:Endpoints`, encerramento/liberação de portas e limpeza apenas dos recursos próprios; registrar comando e evidência em `backend/README.md` e nesta tarefa.

## 2. Regressão e rastreabilidade

- [ ] 2.1 Executar restore bloqueado, build Release, testes backend e `dotnet format --verify-no-changes`; validar Change OpenSpec em modo estrito, specs consolidadas e `git diff --check`; registrar contagens reais, revisar diff para manter loopback e confirmar ausência de dados reais/segredos.

## Workflow follow-up

- Arquivar a Change após todas as verificações concluídas, confirmar o caminho/estado arquivado, sincronizar a spec principal `api-local-vendas` e atualizar o PR #42 existente; não abrir PR adicional nem mesclar sem autorização explícita.
