# Spec Delta

## MODIFIED Requirements

### Requirement: Iniciador local explícito

O repositório SHALL fornecer um iniciador de desenvolvimento que configure o processo
da API sem alterar os requisitos obrigatórios do host. Caminho explícito SHALL ser
absoluto e ter diretório pai existente; quando ausente, o iniciador SHALL deixar o host
selecionar o destino padrão. Segredo gerado para desenvolvimento SHALL permanecer
efêmero e não ser exibido ou persistido. O modo API-only SHALL manter o comportamento
atual. Uma opção explícita SHALL poder iniciar também o frontend local, compartilhando
uma credencial nova somente pelo ambiente dos processos da API e do proxy.

#### Scenario: Iniciar com destino explícito
- **WHEN** executar o iniciador em modo API-only com arquivo absoluto em diretório existente e sem segredo configurado
- **THEN** SHALL fornecer `Backend__CaminhoBanco` e segredo Base64 aleatório de 32 bytes somente à execução da API
- **AND** SHALL executar o host em loopback e restaurar as variáveis anteriores ao encerrar, sem imprimir ou gravar o segredo

#### Scenario: Iniciar API e frontend com o mesmo segredo efêmero
- **WHEN** executar a opção de stack local com frontend e dependências instaladas
- **THEN** SHALL gerar uma credencial Base64 canônica nova de 32 bytes e fornecer o mesmo valor somente aos ambientes dos processos da API e do proxy/frontend local
- **AND** SHALL manter a API em loopback, não passar o segredo em argumentos ou ao browser, não imprimir/gravar o valor e restaurar o ambiente do processo pai

#### Scenario: Manter porta configurada da interface e do gate
- **WHEN** executar a stack com `VendasLocal__PortaInterface` válida ou sem configuração
- **THEN** SHALL iniciar o Angular e validar Host/Origin na porta selecionada, usando 4200 como padrão
- **AND** SHALL manter a API no endereço/porta `Backend__Porta` independente e o listener exclusivamente em loopback

#### Scenario: Encerrar ou falhar um processo da stack
- **WHEN** a API terminar, o usuário interromper o iniciador ou a inicialização de um processo falhar
- **THEN** SHALL encerrar os processos iniciados pelo launcher, incluindo descendentes do frontend, e restaurar as variáveis anteriores
- **AND** SHALL não deixar processo local órfão nem ecoar a credencial em diagnóstico

#### Scenario: Recusar configuração inválida antes da execução
- **WHEN** o caminho explícito for relativo ou seu diretório pai não existir
- **THEN** SHALL falhar antes de iniciar o host
- **AND** SHALL não criar diretório/arquivo e não ecoar o caminho recebido

#### Scenario: Iniciar sem caminho explícito
- **WHEN** executar sem `-DatabasePath` e sem `Backend__CaminhoBanco`
- **THEN** SHALL iniciar o host sem definir essa variável para que ele use o destino padrão
- **AND** SHALL fornecer a credencial efêmera segundo o modo escolhido e restaurar as variáveis anteriores ao encerrar

#### Scenario: Preservar segredo fornecido pelo operador
- **WHEN** executar o iniciador API-only com `Backend__SegredoLocal` já definido no processo
- **THEN** SHALL reutilizar o valor fornecido sem imprimi-lo ou persistí-lo
- **AND** após encerrar SHALL restaurar o valor anterior do ambiente do processo
