# Spec Delta

## MODIFIED Requirements

### Requirement: Identificação validada e erros associados aos campos

Cadastro e edição nativa SHALL exigir nome, CPF e telefone segundo dominio-vendas,
sem unicidade de CPF. Na edição importada, campos desconhecidos SHALL poder permanecer
ausentes ou ser completados com valor válido, sem apagar identificação conhecida.
Envio inválido SHALL revelar mensagens junto aos campos, manter valores e orientar
foco ao primeiro erro. Dinheiro SHALL aceitar reais com vírgula decimal e rejeitar
conversões imprecisas.

#### Scenario: Validar identificação completa sem interferir na busca
- **WHEN** confirmar CPF válido com/sem pontuação e telefone de 10/11 dígitos com/sem formatação permitida
- **THEN** SHALL aceitar representações equivalentes e CPF repetido entre vendas, sem consulta externa
- **AND** a busca parcial nas listas SHALL continuar sem exigir CPF/telefone completos

#### Scenario: Corrigir campos inválidos
- **WHEN** tentar enviar obrigatórios nativos vazios, CPF inválido/repetido em seus dígitos, telefone com letras/+55, dinheiro inválido ou data futura/inexistente
- **THEN** SHALL revelar erros associados aos campos e foco de correção, preservando valores e todo o estado anterior
- **AND** descrição vazia SHALL não bloquear; nenhum dado bancário ou de cartão SHALL ser solicitado

#### Scenario: Editar nome mantendo contato legado desconhecido
- **WHEN** abrir edição de importada sem CPF/telefone e confirmar nome válido mantendo esses campos ausentes
- **THEN** SHALL permitir preservar os desconhecidos, explicando a exceção legada sem criar valores fictícios
- **AND** SHALL não apresentar ou enviar campo para mudar proveniência ou dados financeiros

#### Scenario: Completar e proteger identificação conhecida
- **WHEN** completar campo legado desconhecido com dado válido e depois tentar removê-lo
- **THEN** SHALL aceitar o preenchimento e rejeitar a remoção posterior com mensagem/foco pertinentes e sem alterar finanças
- **AND** valor informado inválido SHALL continuar bloqueando mesmo em venda importada
