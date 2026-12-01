# Spec Delta

## ADDED Requirements

### Requirement: Supervisão desktop explícita e privada

A API SHALL oferecer modo de supervisão desktop opt-in com canal privado do processo
pai, prontidão vinculada à execução e encerramento solicitado pelo supervisor.
Ativação SHALL não dispensar segredo, preparação prévia ou loopback; SHALL não
adicionar endpoint público de controle nem alterar a execução API-only padrão.

#### Scenario: Comunicar prontidão depois de iniciar
- **WHEN** iniciar em modo desktop com parâmetros de supervisão válidos e concluir preparação do banco e abertura do listener
- **THEN** SHALL comunicar prontidão versionada vinculada à sessão somente ao pai pelo canal privado
- **AND** SHALL não emitir prontidão comercial antes dessas condições

#### Scenario: Falhar antes de servir
- **WHEN** segredo, supervisão, banco ou listener forem inválidos ou indisponíveis
- **THEN** SHALL falhar sem prontidão válida e sem disponibilizar serviço comercial parcialmente inicializado
- **AND** diagnóstico SHALL não expor segredo, nonce privado, caminho pessoal ou dados comerciais

#### Scenario: Preservar execução API-only
- **WHEN** iniciar sem modo de supervisão desktop
- **THEN** SHALL manter os requisitos atuais de configuração, inicialização, autenticação, loopback e endpoints
- **AND** SHALL não exigir canal desktop ou encerrar por ausência de stdin de supervisor

### Requirement: Encerramento supervisionado libera recursos

Em modo desktop, a API SHALL aceitar solicitação de término e detectar fechamento do
canal privado do pai, iniciando shutdown com liberação de listener, conexões e lease.
SHALL não expor controle de término por rota HTTP comercial/pública. Encerramento
SHALL não restaurar banco, repetir comandos ou prometer rollback de escrita já enviada.

#### Scenario: Supervisor solicita término
- **WHEN** receber solicitação válida pelo canal privado ou detectar seu fechamento no modo desktop
- **THEN** SHALL solicitar encerramento do host e liberar os recursos próprios ao terminar
- **AND** SHALL conservar dados confirmados e a semântica de resultado incerto de comandos sem resposta

#### Scenario: Controle não autorizado pela rede
- **WHEN** um consumidor HTTP tentar comandar término por rota de controle não existente
- **THEN** SHALL não encerrar a API nem criar canal de administração HTTP
