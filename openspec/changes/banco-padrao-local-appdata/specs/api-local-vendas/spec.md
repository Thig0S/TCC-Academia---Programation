# Spec Delta

## MODIFIED Requirements

### Requirement: Inicialização explícita antes de servir

A API SHALL exigir segredo técnico válido e preparar explicitamente o armazenamento
antes de aceitar tráfego, iniciando somente em loopback. Quando `Backend:CaminhoBanco`
estiver ausente/vazio, SHALL usar `LocalApplicationData/VendasEmAberto/vendas.sqlite`
e criar somente a pasta padrão da aplicação. Quando configurado, o destino SHALL ser
absoluto e ter diretório pai existente. SHALL não inserir dados de exemplo nem reparar
banco incompatível implicitamente.

#### Scenario: Primeiro uso e reinicialização
- **WHEN** iniciar com destino explícito inexistente em pai existente e configurações válidas
- **THEN** SHALL preparar banco vazio e revisão zero antes de disponibilizar requisições
- **AND** após cadastrar e reiniciar no mesmo destino SHALL conservar registros/revisão sem seed ou duplicação

#### Scenario: Primeiro uso e reinicialização com caminho padrão
- **WHEN** iniciar sem `Backend:CaminhoBanco` e com segredo/porta/endpoints válidos
- **THEN** SHALL resolver `Environment.SpecialFolder.LocalApplicationData/VendasEmAberto/vendas.sqlite`, criar somente a pasta `VendasEmAberto` e preparar banco/schema vazio na revisão zero antes de servir
- **AND** após cadastrar e reiniciar SHALL conservar registros/revisão sem seed ou duplicação

#### Scenario: Configuração inválida antes de I/O
- **WHEN** faltar ou for inválido o segredo, houver caminho explicitamente relativo ou seu diretório pai não existir
- **THEN** SHALL falhar antes de preparar o banco ou abrir listener
- **AND** diagnóstico SHALL não revelar segredo, caminho pessoal ou valor de configuração
- **AND** ausência/vazio do caminho SHALL ser tratada como seleção do destino padrão, não como erro

#### Scenario: Destino indisponível ou incompatível
- **WHEN** o destino padrão não puder ser preparado, o pai de caminho explícito não existir ou a preparação encontrar banco alheio/schema futuro
- **THEN** SHALL não disponibilizar a API nem sobrescrever dados incompatíveis
- **AND** SHALL não criar diretório para caminho explicitamente configurado nem corrigir conteúdo silenciosamente

#### Scenario: Conservar fronteira de rede
- **WHEN** iniciar host válido com porta padrão/configurada e URLs genéricas em args, configuração ou ambiente, inclusive apontando a `0.0.0.0`
- **THEN** SHALL iniciar sem erro causado por essas URLs e escutar exclusivamente em `127.0.0.1`, na porta padrão 5070 ou na porta `Backend__Porta` entre 1024 e 65535
- **AND** SHALL ignorar URLs genéricas em favor do bind explícito, enquanto configuração específica `Kestrel:Endpoints` conflitante continua recusada antes de abrir listener

#### Scenario: Rejeitar endpoints Kestrel adicionais
- **WHEN** houver endpoint nomeado em `Kestrel:Endpoints` por argumento, ambiente ou appsettings
- **THEN** SHALL falhar antes de preparar armazenamento ou abrir listener
- **AND** diagnóstico SHALL informar o uso de `Backend__Porta` sem ecoar valores configurados

### Requirement: Iniciador local explícito

O repositório SHALL fornecer um iniciador de desenvolvimento que configure o processo
da API sem alterar os requisitos obrigatórios do host. Caminho explícito SHALL ser
absoluto e ter diretório pai existente; quando ausente, o iniciador SHALL deixar o host
selecionar o destino padrão. Segredo gerado para desenvolvimento SHALL permanecer
efêmero e não ser exibido ou persistido.

#### Scenario: Iniciar com destino explícito
- **WHEN** executar o iniciador com arquivo absoluto em diretório existente e sem segredo configurado
- **THEN** SHALL fornecer `Backend__CaminhoBanco` e segredo Base64 aleatório de 32 bytes somente à execução da API
- **AND** SHALL executar o host em loopback e restaurar as variáveis anteriores ao encerrar, sem imprimir ou gravar o segredo

#### Scenario: Iniciar sem caminho explícito
- **WHEN** executar sem `-DatabasePath` e sem `Backend__CaminhoBanco`
- **THEN** SHALL iniciar o host sem definir essa variável para que ele use o destino padrão
- **AND** SHALL continuar fornecendo segredo efêmero quando ausente e restaurar as variáveis anteriores ao encerrar

#### Scenario: Recusar configuração inválida antes da execução
- **WHEN** o caminho explícito for relativo ou seu diretório pai não existir
- **THEN** SHALL falhar antes de iniciar o host
- **AND** SHALL não criar diretório/arquivo e não ecoar o caminho recebido

#### Scenario: Preservar segredo fornecido pelo operador
- **WHEN** executar o iniciador com `Backend__SegredoLocal` já definido no processo
- **THEN** SHALL reutilizar o valor fornecido sem imprimi-lo ou persistí-lo
- **AND** após encerrar SHALL restaurar o valor anterior do ambiente do processo
