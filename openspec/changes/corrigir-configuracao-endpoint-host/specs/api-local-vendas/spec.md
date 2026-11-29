# Spec Delta

## MODIFIED Requirements

### Requirement: Inicialização explícita antes de servir

A API SHALL exigir destino absoluto com diretório pai existente e segredo técnico
válido, preparar explicitamente o armazenamento antes de aceitar tráfego e iniciar
somente em loopback. SHALL não criar diretórios, inserir dados de exemplo ou reparar
banco incompatível implicitamente.

#### Scenario: Primeiro uso e reinicialização
- **WHEN** iniciar com destino inexistente em pai existente e configuração válida
- **THEN** SHALL preparar banco vazio e revisão zero antes de disponibilizar requisições
- **AND** após cadastrar e reiniciar no mesmo destino SHALL conservar registros/revisão sem seed ou duplicação

#### Scenario: Configuração inválida antes de I/O
- **WHEN** faltar caminho/segredo, houver caminho relativo ou segredo de formato inválido
- **THEN** SHALL falhar antes de acessar o banco ou abrir listener
- **AND** diagnóstico SHALL não revelar segredo, caminho pessoal ou valor de configuração

#### Scenario: Destino indisponível ou incompatível
- **WHEN** pai não existir ou preparação encontrar banco alheio, schema futuro ou indisponibilidade
- **THEN** SHALL não disponibilizar a API nem sobrescrever dados incompatíveis
- **AND** SHALL não criar o pai ou corrigir conteúdo silenciosamente

#### Scenario: Conservar fronteira de rede
- **WHEN** iniciar host válido com porta padrão/configurada e URLs genéricas em args, configuração ou ambiente, inclusive apontando a `0.0.0.0`
- **THEN** SHALL iniciar sem erro causado por essas URLs e escutar exclusivamente em `127.0.0.1`, na porta padrão 5070 ou na porta `Backend__Porta` entre 1024 e 65535
- **AND** SHALL ignorar URLs genéricas em favor do bind explícito, enquanto configuração específica `Kestrel:Endpoints` conflitante continua recusada antes de abrir listener

#### Scenario: Rejeitar endpoints Kestrel adicionais
- **WHEN** houver endpoint nomeado em `Kestrel:Endpoints` por argumento, ambiente ou appsettings
- **THEN** SHALL falhar antes de preparar armazenamento ou abrir listener
- **AND** diagnóstico SHALL informar o uso de `Backend__Porta` sem ecoar valores configurados
