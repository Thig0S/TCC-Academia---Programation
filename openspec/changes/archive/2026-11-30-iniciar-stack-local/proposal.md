# Proposal

## Why

O iniciador atual consegue gerar credencial efêmera para a API, mas o proxy Angular
também precisa receber exatamente a mesma credencial no ambiente do processo. Exigir
configuração manual em cada terminal torna o modo local frágil e causa falha de startup
quando `dotnet run` é executado sem `Backend__SegredoLocal`.

## What Changes

- Estender o iniciador PowerShell local com opção explícita para subir API e frontend
  local usando um segredo aleatório novo, compartilhado apenas pelos ambientes dos
  processos filhos.
- Encerrar os processos locais iniciados e restaurar o ambiente do iniciador ao sair,
  sem gravar ou exibir a credencial.
- Documentar o comando de execução e verificar o fluxo API/proxy com testes sintéticos.
- Preservar a validação obrigatória do segredo no host, autenticação Bearer, loopback,
  configuração do SQLite e comportamento de produção/Tauri.

## Capabilities

### New Capabilities

<!-- Nenhuma capability nova. -->

### Modified Capabilities

- `api-local-vendas`: definir o modo opcional de inicialização conjunta da API e do
  frontend com uma credencial efêmera comum, sem expô-la ou persistí-la.

## Impact

Afeta `backend/Run-LocalApi.ps1`, seus testes e documentação, `frontend` e a capability
`api-local-vendas`. Não altera o contrato HTTP, dependências, esquema SQLite ou
autenticação; não executa carga nem usa dados operacionais.
