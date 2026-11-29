# Proposal

## Why

Ao iniciar a API por `dotnet run`, o backend pode encerrar antes do bind por herdar variáveis genéricas de URL/porta do ambiente, embora o código fixe `Listen(IPAddress.Loopback, Backend__Porta)`. Isso confunde configuração cross-server, que o endpoint explícito sobrepõe, com endpoints Kestrel capazes de ampliar a escuta.

## What Changes

- Tolerar configurações genéricas de URL/porta em argumentos, configuração e ambiente sem deixá-las alterar o endpoint explícito.
- Continuar recusando `Kestrel:Endpoints` conflitante antes de preparar banco ou abrir listener.
- Acrescentar regressão unitária e smoke de Kestrel real demonstrando que URLs genéricas externas não mudam o bind exclusivo em loopback nem a porta `Backend__Porta`.

## Capabilities

### New Capabilities

<!-- Nenhuma capability nova. -->

### Modified Capabilities

- `api-local-vendas`: definir precedência segura entre configuração genérica de URL e bind explícito, mantendo bloqueio de endpoints Kestrel adicionais.

## Impact

Afeta `ConfiguracaoBackend`, seus testes, o startup da API e `backend/README.md`; atualiza PRD/RF-031/CA-061 e TDD/DEC-041. Não altera API HTTP, schema, dependências ou listener autorizado (`127.0.0.1`). Implementação e evidências serão adicionadas ao PR #42 existente, sem abrir PR separado.
