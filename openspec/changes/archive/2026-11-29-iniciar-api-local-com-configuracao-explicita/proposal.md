# Proposal

## Why

O host recusa corretamente startup sem `Backend__CaminhoBanco` absoluto e com diretório pai existente, mas a execução de desenvolvimento documentada não oferece um iniciador que forneça essa configuração de forma reproduzível. O erro atual é de configuração ausente/relativa, não motivo para enfraquecer a validação ou adotar um destino silencioso.

## What Changes

- Adicionar um iniciador PowerShell de desenvolvimento que receba um caminho de banco explícito ou use a variável já configurada.
- Validar caminho absoluto e diretório pai existente antes de executar o backend; não criar diretórios nem alterar as regras do host.
- Fornecer segredo sintético efêmero no ambiente do processo somente quando ausente, sem imprimi-lo ou persistí-lo, e restaurar o ambiente ao terminar.
- Documentar o iniciador e distinguir seu uso de `dotnet run` direto, que continua exigindo as variáveis obrigatórias.

## Capabilities

### New Capabilities

<!-- Nenhuma capability nova. -->

### Modified Capabilities

- `api-local-vendas`: especificar o caminho suportado para iniciar a API local sem remover a validação fail-fast de armazenamento e segredo.

## Impact

Afeta `backend/Run-LocalApi.ps1`, `backend/README.md`, testes/verificações do iniciador, `docs/tdd/tdd.md`/DEC-043 e a spec `api-local-vendas`. PRD/RF-031/CA-061 já cobre caminho absoluto, pai existente e segredo válido; não será alterado. Não muda API HTTP, schema, dependências, comportamento direto do host ou limite de loopback. A entrega será acrescentada ao PR #42 existente.
