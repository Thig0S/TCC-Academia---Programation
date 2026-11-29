# Spec Delta

## ADDED Requirements

### Requirement: Iniciador local explícito

O repositório SHALL fornecer um iniciador de desenvolvimento que configure o processo
da API sem alterar os requisitos obrigatórios do host. O caminho do banco SHALL ser
absoluto, ter diretório pai existente e não ser criado pelo iniciador. Segredo gerado
para desenvolvimento SHALL permanecer efêmero e não ser exibido ou persistido.

#### Scenario: Iniciar com destino explícito
- **WHEN** executar o iniciador com arquivo absoluto em diretório existente e sem segredo configurado
- **THEN** SHALL fornecer `Backend__CaminhoBanco` e segredo Base64 aleatório de 32 bytes somente ao processo da API
- **AND** SHALL executar o host em loopback e restaurar as variáveis anteriores ao encerrar, sem imprimir ou gravar o segredo

#### Scenario: Recusar configuração inválida antes da execução
- **WHEN** não houver destino em argumento nem ambiente, o caminho for relativo ou o diretório pai não existir
- **THEN** SHALL falhar antes de iniciar `dotnet run`
- **AND** SHALL não criar diretório/arquivo e não ecoar o caminho recebido

#### Scenario: Preservar segredo fornecido pelo operador
- **WHEN** executar o iniciador com `Backend__SegredoLocal` já definido no processo
- **THEN** SHALL reutilizar o valor fornecido sem imprimi-lo ou persistí-lo
- **AND** após encerrar SHALL restaurar o valor anterior do ambiente do processo
