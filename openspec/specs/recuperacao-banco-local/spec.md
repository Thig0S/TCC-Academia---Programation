# recuperacao-banco-local Specification

## Purpose

Permitir preservar e recuperar o banco local de vendas antes de importações e mudanças
de schema, com verificação de integridade e sem sobrescritas silenciosas.

## Requirements

### Requirement: Backup consistente para destino novo

A ferramenta SHALL produzir backup local consistente para destino explicitamente
escolhido, diferente da fonte e ainda inexistente, sem sobrescrever arquivos. SHALL
incluir o estado confirmado mesmo com WAL e conservar schema, revisão, proveniência
e registros de lote. Diagnósticos padrão SHALL não expor caminhos pessoais ou dados.

#### Scenario: Preservar transações em WAL
- **WHEN** criar backup de banco sintético com dados confirmados ainda em WAL
- **THEN** SHALL permitir reabrir o backup com os mesmos registros/revisão sem depender de copiar arquivos auxiliares manualmente

#### Scenario: Destino colide com arquivo existente
- **WHEN** o destino for a própria fonte, um backup existente ou outro arquivo
- **THEN** SHALL recusar sem sobrescrever nenhum deles

### Requirement: Verificação obrigatória antes da carga

Antes de aplicar importação ou migração pela ferramenta em banco existente, SHALL
existir backup verificado por integridade, relações e reabertura. Falha de backup
ou verificação SHALL impedir mutação do destino. Procedimento de atualização do host
SHALL orientar salvaguarda anterior ao startup que aplica migrations.

#### Scenario: Backup não pode ser verificado
- **WHEN** houver arquivo corrompido, schema incompatível ou falha na leitura do backup
- **THEN** SHALL impedir a carga/migração e preservar o banco de origem sem anunciar recuperação disponível

### Requirement: Restauração offline com salvaguarda

Restaurar SHALL exigir confirmação explícita, ausência de conexões ativas e backup
compatível verificado. SHALL preservar o destino anterior antes de substituí-lo e
validar o candidato antes de publicá-lo. Falha ou interrupção SHALL não deixar banco
parcial como destino válido nem destruir o backup ou o estado anterior recuperável.

#### Scenario: Restaurar e reabrir
- **WHEN** confirmar restauração offline de backup sintético válido
- **THEN** SHALL reabrir o destino com mesmos IDs, revisão, vínculos e lote do backup
- **AND** SHALL preservar salvaguarda identificável do estado anterior do destino

#### Scenario: Há conexão ativa ou falha na publicação
- **WHEN** a API estiver usando o destino ou ocorrer falha na validação/substituição
- **THEN** SHALL recusar ou interromper com estado recuperável, sem apagar arbitrariamente WAL/SHM ou outros arquivos

### Requirement: Recuperação não substitui conferência de commit

O sistema SHALL não restaurar automaticamente após confirmação indeterminada de carga
ou comando. Restauração SHALL ser decisão própria e explícita, posterior à conferência
do lote e das possíveis escritas confirmadas.

#### Scenario: Resultado de importação desconhecido
- **WHEN** uma carga retornar estado indeterminado com backup disponível
- **THEN** SHALL orientar consulta ao lote e não restaurar ou reexecutar a carga automaticamente
