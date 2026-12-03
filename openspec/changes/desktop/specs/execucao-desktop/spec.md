# Spec Delta

## Purpose

Permitir executar o piloto local como aplicativo desktop, controlando seus processos
e preservando dados sintéticos sem depender do ambiente de desenvolvimento.

## ADDED Requirements

### Requirement: Prontidão vinculada ao backend próprio

O aplicativo SHALL habilitar operações comerciais somente após prontidão do processo
backend iniciado por ele e validação autenticada da sessão. SHALL apresentar estados
de inicialização/falha e recusar listener preexistente, timeout ou filho encerrado,
sem adotar outra API, trocar para demonstração ou encerrar processos alheios.

#### Scenario: Processo correto inicia
- **WHEN** o backend próprio concluir preparação e comprovar prontidão da sessão corrente
- **THEN** o aplicativo SHALL liberar consultas e confirmações pela ponte autorizada
- **AND** SHALL manter a API exclusivamente em loopback

#### Scenario: Porta ocupada responde Healthy
- **WHEN** outro processo ocupar a porta esperada e responder Healthy, ou o filho falhar antes da prontidão
- **THEN** o aplicativo SHALL mostrar falha segura e bloquear operações comerciais
- **AND** SHALL não fornecer credencial ao listener preexistente nem matar seu processo

#### Scenario: Inicialização não termina
- **WHEN** preparação ou handshake exceder o prazo de inicialização definido no desenho
- **THEN** o aplicativo SHALL indicar falha, encerrar somente seus processos iniciados e preservar a base

### Requirement: Banco exclusivo do piloto identificado

O piloto SHALL usar destino próprio distinto do banco padrão da API e de bases de
avaliação com planilha. SHALL começar vazio sem seed automático, não oferecer seleção
de banco/importação e mostrar aviso persistente de uso exclusivo de dados fictícios
com alterações persistentes neste computador.

#### Scenario: Primeiro uso
- **WHEN** abrir o piloto sem arquivo de dados anterior
- **THEN** SHALL preparar base vazia própria e exibir vazio somente após consulta válida
- **AND** SHALL não copiar registros demonstrativos nem acessar o destino padrão da API

#### Scenario: Reabrir após negócios sintéticos
- **WHEN** cadastrar e pagar uma venda sintética, recarregar e reiniciar o aplicativo
- **THEN** SHALL recuperar os mesmos IDs, valores e revisão pela API na mesma base
- **AND** SHALL manter o aviso de piloto e não repetir comandos ou apagar dados

### Requirement: Salvaguarda antes da preparação de banco existente

Antes de iniciar o host que prepara ou migra banco existente, o piloto SHALL exigir
backup consistente verificado em destino novo, conforme `recuperacao-banco-local`.
Falha, destino ocupado, schema incompatível ou backup inválido SHALL impedir startup
mutável, sem reset, sobrescrita ou restauração automática.

#### Scenario: Base existente válida
- **WHEN** iniciar novamente com banco próprio existente e backup verificado concluído
- **THEN** SHALL permitir preparação do host preservando salvaguarda reabrível com os dados anteriores
- **AND** SHALL não depender de cópia manual de arquivos WAL/SHM

#### Scenario: Falha de backup ou schema futuro
- **WHEN** falhar a salvaguarda ou a base tiver schema não suportado
- **THEN** SHALL impedir inicialização comercial sem migrar, substituir ou apagar a base
- **AND** SHALL apresentar orientação segura de recuperação offline

### Requirement: Instância única por usuário

O piloto SHALL manter uma única instância por usuário Windows. Nova abertura SHALL
focar a janela existente sem iniciar outro backend, executar novo backup ou alterar
o banco. Recursos de exclusão SHALL ser liberados no encerramento do processo.

#### Scenario: Duas aberturas concorrentes
- **WHEN** abrir o aplicativo duas vezes, inclusive durante inicialização
- **THEN** SHALL manter no máximo um supervisor/backend e focar a janela responsável
- **AND** SHALL não executar duas preparações do banco

### Requirement: Encerramento e falha sem processos órfãos

Ao fechar, o aplicativo SHALL parar novas operações, solicitar encerramento do
backend próprio e garantir término de seus filhos mesmo se o pai cair abruptamente.
Queda inesperada do backend SHALL bloquear operações sem restart, retry ou restauração
automáticos. Nenhum encerramento SHALL prometer rollback de comandos enviados.

#### Scenario: Saída normal ou prazo esgotado
- **WHEN** fechar normalmente ou o backend não concluir shutdown no prazo definido
- **THEN** SHALL aguardar ou terminar apenas a árvore própria, liberando listener e lease
- **AND** SHALL permitir reabrir o banco preservado na execução seguinte

#### Scenario: Pai termina abruptamente
- **WHEN** o processo desktop for terminado durante ou depois do lançamento do backend
- **THEN** SHALL não deixar filho próprio ativo atendendo API após a saída do pai
- **AND** a próxima abertura SHALL recuperar apenas dados efetivamente persistidos

#### Scenario: Filho cai durante uso
- **WHEN** o backend terminar após prontidão com a interface aberta
- **THEN** SHALL invalidar a sessão nativa e comunicar indisponibilidade sem simular sucesso
- **AND** SHALL orientar conferência de operações enviadas sem resposta, sem reenviá-las

### Requirement: Backend supervisionado sem janela de console

No Windows, o piloto SHALL iniciar o processo backend console sem exibir janela de
terminal, mantendo-o filho do supervisor com stdin/stdout/stderr privados, Job Object,
handshake de prontidão e encerramento existentes. A ausência da janela não SHALL
desconectar nem liberar o backend da supervisão.

#### Scenario: Iniciar backend oculto e manter sessão
- **WHEN** abrir o piloto Windows e o backend iniciar
- **THEN** SHALL não exibir janela de console e SHALL validar prontidão/sessão pelo canal privado
- **AND** SHALL permitir que a API continue conectada e supervisionada até o encerramento do piloto
- **AND** SHALL encerrar somente o backend próprio no shutdown ou queda do pai conforme as regras atuais

### Requirement: Saída consciente durante confirmação

Durante envio comercial pendente, fechar SHALL oferecer confirmação acessível de
saída com aviso de possível resultado incerto. Cancelar SHALL manter acompanhamento;
confirmar SHALL encerrar sem reenviar nem declarar rollback. Nova abertura SHALL
orientar conferir registros persistidos antes de repetir operação sem resposta.

#### Scenario: Cancelar a saída
- **WHEN** fechar durante pagamento em andamento e cancelar a saída
- **THEN** SHALL manter o aplicativo e o acompanhamento da única confirmação já enviada

#### Scenario: Sair após envio
- **WHEN** confirmar saída durante envio sem resposta definitiva
- **THEN** SHALL encerrar processos próprios sem nova tentativa comercial ou mensagem de pagamento desfeito
- **AND** SHALL não prometer recuperar rascunhos ou bloqueios mantidos somente em memória
