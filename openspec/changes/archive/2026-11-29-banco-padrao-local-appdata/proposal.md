# Proposal

## Why

O startup falha quando `Backend:CaminhoBanco` não está configurado, impedindo o primeiro uso apesar de o inicializador SQLite já saber criar um banco vazio em um destino válido. O usuário escolheu persistência local por usuário em `%LOCALAPPDATA%\VendasEmAberto\vendas.sqlite`, sem relaxar a validação de caminhos explícitos.

## What Changes

- Usar `Environment.SpecialFolder.LocalApplicationData/VendasEmAberto/vendas.sqlite` somente quando `Backend:CaminhoBanco` estiver ausente ou vazio.
- Criar exclusivamente a pasta padrão da aplicação após validar segredo, porta e restrições de endpoint; deixar o inicializador existente preparar arquivo e schema vazios, sem seed.
- Continuar exigindo caminho absoluto e diretório pai existente para caminhos explicitamente configurados; preservar segredo obrigatório, loopback e recusa de bancos incompatíveis.
- Permitir que `Run-LocalApi.ps1` seja executado sem caminho e delegue ao fallback do host; atualizar testes e documentação.

## Capabilities

### New Capabilities

<!-- Nenhuma capability nova. -->

### Modified Capabilities

- `api-local-vendas`: distinguir o fallback de persistência padrão dos caminhos explícitos e ajustar o contrato do iniciador local.

## Impact

Afeta `ConfiguracaoBackend`, `Program.cs`, testes unitários e de integração do backend, `backend/Run-LocalApi.ps1`, `backend/README.md`, `openspec/specs/api-local-vendas/spec.md` e documentação PRD/TDD. Não altera API HTTP, schema, dependências, seed, regras comerciais ou endereço de bind. A implementação será publicada na feature branch e no PR #42 existente, sem merge.
